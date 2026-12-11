using Android.App;
using Android.Content;
using Android.Provider;
using Android.Text;
using Android.Views;
using Android.Widget;
using Documentos;
using File = System.IO.File;
using Uri = Android.Net.Uri;

namespace Dinter.Mobile;

public sealed partial class MainActivity
{
    private const int EditorPickerRequest = 19;
    private AuthoringEditorSession? _editor;
    private AuthoringProviderSession? _editorConnection;
    private ReaderTab? _editorReader;
    private ReaderTab? _editorPreview;
    private TaskCompletionSource<Uri[]>? _editorPick;
    private int _editorRow;
    private CancellationTokenSource? _editorJob;
    private bool _showEditorProviderAfterRequest;
    private LinearLayout? _providerPanel;
    private TextView? _providerNotice;
    private Action? _editorCommit;
    private TextView? _editorNotice;
    private readonly List<View> _editorControls = [];
    private string _editorMode = "assistant";
    private string? _editorPage;
    private int _editorBlock;
    private string _editorPrompt = "";
    private bool _editorImages;
    private EditorBack? _editorBack;

    private void ShowEditor()
    {
        StopVideos();
        _editorReader = _active;
        _editor = new AuthoringEditorSession();
        if (_publication is { } publication) _editor.Open(publication);
        _editorConnection ??= new AuthoringProviderSession(new AndroidAuthoringKeys(ApplicationContext!));
        _editorPrompt = "";
        _editorPage = null;
        _editorBlock = 0;
        _editorImages = false;
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            _editorBack = new EditorBack(HandleEditorBack);
            OnBackInvokedDispatcher?.RegisterOnBackInvokedCallback(0, _editorBack);
        }
        RenderEditor(_publication is null ? "assistant" : "content");
    }

    public override void OnBackPressed()
    {
        if (_editor is not null) { HandleEditorBack(); return; }
#pragma warning disable CA1422 // Preserve Android's default action when this legacy callback is dispatched.
        base.OnBackPressed();
#pragma warning restore CA1422
    }

    private void HandleEditorBack()
    {
        if (_editorPreview is not null)
        {
            if (_history.Count > 0) Return();
            else SwitchEditor("content");
        }
        else _ = RunEditorAsync(CloseEditorAsync);
    }

    private void UnregisterEditorBack()
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(33) && _editorBack is { } callback)
        {
            OnBackInvokedDispatcher?.UnregisterOnBackInvokedCallback(callback);
            callback.Dispose();
            _editorBack = null;
        }
    }

    [System.Runtime.Versioning.SupportedOSPlatform("android33.0")]
    private sealed class EditorBack(Action callback) : Java.Lang.Object, global::Android.Window.IOnBackInvokedCallback
    {
        public void OnBackInvoked() => callback();
    }

    private void RenderEditor(string mode)
    {
        _editorMode = mode;
        _editorCommit = null;
        _editorControls.Clear();
        var root = Column();
        root.SetFitsSystemWindows(true);
        root.SetBackgroundColor(Color(Canvas));
        root.FocusableInTouchMode = true;
        root.AddView(BuildEditorChrome(mode));

        _editorNotice = Label("", 13, color: Muted);
        _editorNotice.SetPadding(Dp(16), Dp(6), Dp(16), Dp(6));
        _editorNotice.AccessibilityLiveRegion = AccessibilityLiveRegion.Polite;
        _editorNotice.Visibility = ViewStates.Gone;
        var panel = Column();
        root.AddView(panel, new LinearLayout.LayoutParams(-1, 0, 1));
        root.AddView(_editorNotice);
        _editorControls.Add(panel);
        switch (mode)
        {
            case "assistant": BuildAssistant(panel); break;
            case "manifest": BuildManifest(panel); break;
            case "preview":
                BuildReaderSurface(panel);
                RenderActive();
                break;
            default:
                var scroll = new ScrollView(this) { FillViewport = true };
                var body = Column();
                body.SetPadding(Dp(16), Dp(16), Dp(16), Dp(24));
                scroll.AddView(body);
                panel.AddView(scroll, -1, -1);
                BuildContent(body);
                break;
        }
        SetContentView(root);
        root.RequestFocus();
    }

    private void SwitchEditor(string mode)
    {
        if (mode == _editorMode) return;
        _editorCommit?.Invoke();
        if (mode == "preview")
        {
            var publication = _editor!.Preview();
            _active = _editorPreview = new ReaderTab
            {
                Document = publication, Session = new ReaderSession(publication.Definition), Page = _editorPage
            };
        }
        else LeaveEditorPreview();
        HideEditorKeyboard();
        RenderEditor(mode);
    }

    private void ShowEditorProviders()
    {
        if (_providerPanel is not null || _destroyed) return;
        if (_editorJob is not null)
        {
            _showEditorProviderAfterRequest = true;
            EditorStatus(UiText.Get("AuthoringProviderQueued"));
            return;
        }

        _editorConnection ??= new AuthoringProviderSession(new AndroidAuthoringKeys(ApplicationContext!));
        var container = Column();
        container.SetPadding(Dp(16), Dp(8), Dp(16), Dp(8));
        var status = _providerNotice = Label("", 14, color: Muted);
        status.AccessibilityLiveRegion = AccessibilityLiveRegion.Polite;
        var panel = _providerPanel = Column();
        container.AddView(status);
        container.AddView(panel);
        var scroll = new ScrollView(this);
        scroll.AddView(container);
        var dialog = new AlertDialog.Builder(this).SetTitle(UiText.Get("AuthoringProviderAccess"))!
            .SetView(scroll)!.SetNegativeButton(UiText.Get("Close"), (_, _) => { })!.Create()!;
        bool connectionChanged = false;
        BuildProviders(panel, () => { connectionChanged = true; dialog.Dismiss(); }, () => connectionChanged = true);
        dialog.DismissEvent += (_, _) =>
        {
            _providerPanel = null;
            _providerNotice = null;
            _editorJob?.Cancel();
            if (_editorConnection?.Provider?.SupportsImageInput != true) _editorImages = false;
            if (!_destroyed && connectionChanged && _editorMode == "assistant" && _editor is not null) RenderEditor("assistant");
        };
        dialog.Show();
    }

    private void BuildContent(LinearLayout panel)
    {
        var draft = _editor!;
        var document = draft.Document;
        var page = document.Pages.FirstOrDefault(item => item.Id == _editorPage) ?? document.Pages[0];
        _editorPage = page.Id;
        var editable = AuthoringEditorSession.BlocksForEditing(page).ToArray();
        int blockIndex = _editorBlock = Math.Clamp(_editorBlock, 0, Math.Max(0, editable.Length - 1));
        var navigation = Row();
        var pagePicker = Action(page.Title + "  ▾", () =>
            ChooseEditorItem("AuthoringSelectedPage", document.Pages.Select(item => item.Title).ToArray(), index =>
            {
                _editorPage = document.Pages[index].Id;
                _editorBlock = _editorRow = 0;
            }));
        pagePicker.ContentDescription = $"{UiText.Get("AuthoringSelectedPage")} · {page.Title}";
        pagePicker.SetSingleLine();
        pagePicker.Ellipsize = TextUtils.TruncateAt.End;
        navigation.AddView(pagePicker, new LinearLayout.LayoutParams(0, -2, 1));
        var add = EditorMenu(UiText.Get("AuthoringMobileAdd"), "AuthoringMobileAdd", ["AuthoringAddPage", "AuthoringAddText", "AuthoringMobileInsertImage"], AddContentAsync);
        navigation.AddView(add, new LinearLayout.LayoutParams(-2, -2) { MarginStart = Dp(8) });
        var options = new List<string> { "AuthoringMobileTitles" };
        var block = editable.ElementAtOrDefault(blockIndex);
        if (block?.Type == "table") options.Add("AuthoringTableAvailableWidth");
        if (block is not null) options.Add("AuthoringDeleteBlock");
        var pageLabel = Label(UiText.Format("AuthoringMobilePageNumber", Array.IndexOf(document.Pages, page) + 1, document.Pages.Length), 13, true, Muted);
        panel.AddView(pageLabel);
        panel.AddView(navigation, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(5), BottomMargin = Dp(16) });
        if (block is not null && (editable.Length > 1 || block.Type is not ("text" or "table" or "link")))
        {
            var blockPicker = Action(EditorBlockCaption(block) + "  ▾", () =>
                ChooseEditorItem("AuthoringSelectedBlock", editable.Select((item, index) =>
                    $"{index + 1}. {EditorBlockCaption(item)}").ToArray(), index => { _editorBlock = index; _editorRow = 0; }));
            blockPicker.ContentDescription = $"{UiText.Get("AuthoringSelectedBlock")} · {EditorBlockCaption(block)}";
            blockPicker.SetSingleLine();
            blockPicker.Ellipsize = TextUtils.TruncateAt.End;
            panel.AddView(blockPicker, new LinearLayout.LayoutParams(-1, -2) { BottomMargin = Dp(12) });
        }
        var text = block?.Type == "text" ? EditField(panel, "AuthoringTextLabel", AuthoringEditorSession.BlockText(block), multiline: true) : null;
        var blockTitle = block?.Type is "table" or "link" ? EditField(panel, "AuthoringTitleLabel", block.Title ?? "") : null;
        var target = block?.Type == "link" ? EditField(panel, "AuthoringTargetLabel", block.Page ?? block.Url ?? "") : null;
        EditText[]? cells = null;
        int row = -1;
        if (block?.Type == "table" && document.Datasets[block.Dataset!] is { Rows.Length: > 0 } data)
        {
            row = _editorRow = Math.Clamp(_editorRow, 0, data.Rows.Length - 1);
            panel.AddView(Action(UiText.Get("AuthoringSelectTableRow") + " · " + AuthoringTable.RowLabel(row, data), () =>
                ChooseEditorItem("AuthoringSelectTableRow", Enumerable.Range(0, data.Rows.Length)
                    .Select(index => AuthoringTable.RowLabel(index, data)).ToArray(), index => _editorRow = index)));
            cells = data.Fields.Select((field, index) =>
            {
                var cell = new EditText(this) { Text = AuthoringTable.Value(data, row, index), ContentDescription = field.Label };
                panel.AddView(Label(field.Label));
                AddEditorField(panel, cell);
                return cell;
            }).ToArray();
        }
        _editorCommit = () => UpdateContent(document.Title, page.Title);
        var more = EditorMenu("⋮", "AuthoringMobileContentOptions", options.ToArray(), ContentOptionAsync);
        more.TextSize = 22;
        navigation.AddView(more, Dp(48), -2);

        void UpdateContent(string title, string pageTitle) => draft.UpdateContent(title, page.Id, pageTitle, block is null ? -1 : blockIndex,
            text?.Text ?? "", blockTitle?.Text?.Trim(), target?.Text?.Trim(), row, cells?.Select(cell => cell.Text ?? "").ToArray());

        async Task AddContentAsync(int item)
        {
            _editorCommit?.Invoke();
            switch (item)
            {
                case 0:
                    _editorPage = draft.AddPage();
                    _editorBlock = 0;
                    break;
                case 1:
                    _editorBlock = draft.AddText(page.Id);
                    break;
                case 2:
                    if (await PickEditorFilesAsync("image/*", types: AuthoringAttachment.ImageMimeTypes) is not [var uri]) return;
                    var image = await ReadEditorAttachmentAsync(uri, imagesOnly: true);
                    draft.Attach(image);
                    _editorBlock = draft.InsertImage(page.Id, image);
                    break;
            }
            _editorRow = 0;
            RenderEditor("content");
        }

        Task ContentOptionAsync(int item)
        {
            _editorCommit?.Invoke();
            if (item == 0)
            {
                var fields = Column();
                fields.SetPadding(Dp(16), Dp(12), Dp(16), 0);
                var title = EditField(fields, "AuthoringDocumentTitle", document.Title);
                var pageTitle = EditField(fields, "AuthoringPageTitle", page.Title);
                var scroll = new ScrollView(this);
                scroll.AddView(fields);
                new AlertDialog.Builder(this).SetTitle(UiText.Get("AuthoringMobileTitles"))!.SetView(scroll)!
                    .SetNegativeButton(UiText.Get("Cancel"), (_, _) => { })!
                    .SetPositiveButton(UiText.Get("AuthoringMobileSave"), (_, _) => _ = RunEditorAsync(() =>
                    {
                        UpdateContent(title.Text ?? "", pageTitle.Text ?? "");
                        RenderEditor("content");
                        return Task.CompletedTask;
                    }))!.Show();
                return Task.CompletedTask;
            }
            if (options[item] == "AuthoringTableAvailableWidth") draft.ResetTableWidth(page.Id, blockIndex);
            else draft.RemoveBlock(page.Id, blockIndex);
            RenderEditor("content");
            return Task.CompletedTask;
        }
    }

    private void ChooseEditorItem(string title, string[] items, Action<int> select)
    {
        _ = RunEditorAsync(() =>
        {
            _editorCommit?.Invoke();
            new AlertDialog.Builder(this).SetTitle(UiText.Get(title))!.SetItems(items, (_, args) =>
            {
                select(args.Which);
                RenderEditor("content");
            })!.SetNegativeButton(UiText.Get("Cancel"), (_, _) => { })!.Show();
            return Task.CompletedTask;
        });
    }

    private void BuildManifest(LinearLayout panel)
    {
        var manifest = EditField(panel, "AuthoringManifest", AuthoringDraft.Manifest(_editor!.Document), multiline: true);
        panel.SetPadding(Dp(16), Dp(16), Dp(16), Dp(12));
        manifest.SetMinLines(1);
        var space = (LinearLayout.LayoutParams)manifest.LayoutParameters!;
        space.Height = 0;
        space.Weight = 1;
        manifest.LayoutParameters = space;
        _editorCommit = () => _editor.Apply(manifest.Text ?? "");
        panel.AddView(EditorButton("AuthoringApplyManifest", () =>
        {
            _editorCommit();
            RenderEditor("manifest");
            EditorStatus(UiText.Get("AuthoringAppliedManifest"));
        }));
    }

    private void BuildAssistant(LinearLayout panel)
    {
        var connection = _editorConnection!;
        var draft = _editor!;
        panel.Drag += EditorAttachmentDrop;
        var thread = Column();
        thread.SetPadding(Dp(16), Dp(14), Dp(16), Dp(10));
        var history = new ScrollView(this) { FillViewport = true };
        history.AddView(thread);
        panel.AddView(history, new LinearLayout.LayoutParams(-1, 0, 1));
        if (connection.Provider is not null)
            thread.AddView(Label(UiText.Format("AuthoringConnected", connection.Service!.Name, connection.Model!), 13, true, Muted));
        var welcome = Column();
        if (draft.History.Count == 0)
        {
            welcome.AddView(Label(UiText.Get("AuthoringMobileChatWelcome"), 21, true));
            if (connection.Provider is null)
            {
                var connect = Action(UiText.Get("AuthoringConnectTitle"), ShowEditorProviders, primary: true);
                welcome.AddView(connect, new LinearLayout.LayoutParams(-2, -2) { TopMargin = Dp(12) });
            }
            thread.AddView(welcome, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(8), BottomMargin = Dp(8) });
        }
        foreach (var message in draft.History)
            AddMessage(message.Role == "user", message.Content);

        bool attachedImages = draft.Attachments.Any(attachment => attachment.Image is not null);
        bool supportsImages = connection.Provider?.SupportsImageInput == true;
        if (!attachedImages || !supportsImages) _editorImages = false;
        var composer = Column();
        composer.SetBackgroundColor(Color(Surface));
        composer.SetPadding(Dp(12), Dp(5), Dp(12), Dp(8));
        var separator = new View(this);
        separator.SetBackgroundColor(Color(Line));
        panel.AddView(separator, -1, Dp(1));
        panel.AddView(composer);
        if (draft.Attachments.Count > 0)
        {
            var files = Action(UiText.Format("AuthoringMobileAttachmentCount", draft.Attachments.Count), ShowAttachments);
            composer.AddView(files, -2, -2);
        }
        if (attachedImages && supportsImages)
        {
            var images = new CheckBox(this) { Text = UiText.Get("AuthoringShareImages"), Checked = _editorImages };
            images.CheckedChange += (_, _) => _editorImages = images.Checked;
            images.SetTextColor(Color(Ink));
            images.SetMinimumHeight(Dp(48));
            composer.AddView(images);
        }
        AddEditorPair(composer, EditorButton("AuthoringAttach", () => PickEditorAttachmentAsync(images: false)),
            EditorButton("AuthoringAttachImages", () => PickEditorAttachmentAsync(images: true)), top: 4);
        var prompt = new EditText(this)
        {
            Text = _editorPrompt, Hint = UiText.Get("AuthoringMobileMessageHint"),
            ContentDescription = UiText.Get("AuthoringMessageName"),
            InputType = InputTypes.ClassText | InputTypes.TextFlagMultiLine | InputTypes.TextFlagCapSentences
        };
        prompt.SetMinLines(2);
        prompt.SetMaxLines(4);
        prompt.Gravity = GravityFlags.Top | GravityFlags.Start;
        AddEditorField(composer, prompt);

        var activity = Column();
        activity.Visibility = ViewStates.Gone;
        var activityText = Label("", 13, color: Muted);
        activityText.AccessibilityLiveRegion = AccessibilityLiveRegion.Polite;
        activity.AddView(activityText);
        activity.AddView(new ProgressBar(this, null, global::Android.Resource.Attribute.ProgressBarStyleHorizontal)
            { Indeterminate = true });
        composer.AddView(activity);
        var footer = Row();
        var privacy = Label(UiText.Get("AuthoringMobilePrivacy"), 12, color: Muted);
        footer.AddView(privacy, new LinearLayout.LayoutParams(0, -2, 1) { MarginEnd = Dp(8) });
        var cancel = Action(UiText.Get("Cancel"), () => _editorJob?.Cancel());
        cancel.Visibility = ViewStates.Gone;
        var send = new Button(this) { Text = UiText.Get("AuthoringSend") };
        send.Click += (_, _) => _ = RunEditorAsync(SendAsync);
        StyleAction(send, gold: true);
        send.Enabled = connection.Provider is not null && !string.IsNullOrWhiteSpace(_editorPrompt);
        prompt.TextChanged += (_, _) =>
        {
            _editorPrompt = prompt.Text ?? "";
            send.Enabled = _editorJob is null && connection.Provider is not null && !string.IsNullOrWhiteSpace(_editorPrompt);
        };
        footer.AddView(send);
        footer.AddView(cancel);
        composer.AddView(footer);
        if (draft.History.Count > 0) ScrollToLatest();

        async Task SendAsync()
        {
            if (connection.Provider is not { } provider || string.IsNullOrWhiteSpace(_editorPrompt)) return;
            string message = _editorPrompt;
            _editorJob!.CancelAfter(TimeSpan.FromMinutes(10));
            HideEditorKeyboard();
            welcome.Visibility = ViewStates.Gone;
            var pendingMessage = AddMessage(true, message);
            ScrollToLatest();
            activity.Visibility = ViewStates.Visible;
            send.Visibility = ViewStates.Gone;
            cancel.Enabled = true;
            cancel.Visibility = ViewStates.Visible;
            try
            {
                var reply = await draft.SendAsync(provider, message, _editorImages, _editorJob.Token, stage => activityText.Text = stage);
                _editorPrompt = "";
                RenderEditor("assistant");
                EditorStatus(UiText.Get(reply.Document is null ? "AuthoringAnswerReceived" : "AuthoringDraftReady"));
            }
            finally
            {
                thread.RemoveView(pendingMessage);
                if (draft.History.Count == 0) welcome.Visibility = ViewStates.Visible;
                activity.Visibility = ViewStates.Gone;
                send.Visibility = ViewStates.Visible;
                cancel.Visibility = ViewStates.Gone;
            }
        }

        void ScrollToLatest() => history.Post(() => history.ScrollTo(0, thread.Height));

        View AddMessage(bool fromUser, string message)
        {
            var bubble = Column();
            bubble.Background = Background(fromUser ? Soft : Surface, Line, 13);
            bubble.SetPadding(Dp(12), Dp(8), Dp(12), Dp(10));
            bubble.AddView(Label(UiText.Get(fromUser ? "AuthoringYou" : "AuthoringAssistantName"), 13, true));
            var body = Label(message, 15);
            body.SetTextIsSelectable(true);
            bubble.AddView(body);
            thread.AddView(bubble, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(8) });
            return bubble;
        }

        void ShowAttachments()
        {
            var list = Column();
            list.SetPadding(Dp(16), Dp(8), Dp(16), Dp(8));
            var scroll = new ScrollView(this);
            scroll.AddView(list);
            var dialog = new AlertDialog.Builder(this).SetTitle(UiText.Get("AuthoringFiles"))!
                .SetView(scroll)!.SetNegativeButton(UiText.Get("Close"), (_, _) => { })!.Create()!;
            if (attachedImages && !supportsImages) list.AddView(Label(UiText.Get("AuthoringImagesLocalOnly"), 13));
            foreach (var attachment in draft.Attachments)
            {
                var row = Row();
                row.AddView(Label(attachment.Name, 14), new LinearLayout.LayoutParams(0, -2, 1));
                var remove = Action(UiText.Get("AuthoringRemove"), () =>
                {
                    draft.Detach(attachment);
                    dialog.Dismiss();
                    RenderEditor("assistant");
                });
                remove.ContentDescription = UiText.Format("AuthoringMobileRemoveAttachment", attachment.Name);
                row.AddView(remove, new LinearLayout.LayoutParams(-2, -2) { MarginStart = Dp(8) });
                list.AddView(row);
            }
            dialog.Show();
        }
    }

    private async Task PickEditorAttachmentAsync(bool images)
    {
        Uri[] files = await PickEditorFilesAsync(images ? "image/*" : "*/*", multiple: true,
            types: images ? AuthoringAttachment.ImageMimeTypes : AuthoringAttachment.DocumentMimeTypes);
        if (files.Length == 0) return;
        await AttachEditorFilesAsync(files, images);
    }

    private async Task AttachEditorFilesAsync(Uri[] files, bool? imagesOnly = null)
    {
        EditorStatus(UiText.Get("AuthoringReadingAttachments"));
        string? status = null;
        try
        {
            status = await _editor!.AttachFilesAsync(files, uri => ReadEditorAttachmentAsync(uri, imagesOnly), _editorJob!.Token);
        }
        finally
        {
            if (!_destroyed) RenderEditor("assistant");
            if (status is not null) EditorStatus(status);
        }
    }

    private void EditorAttachmentDrop(object? sender, View.DragEventArgs args)
    {
        var drag = args.Event;
        args.Handled = _editorJob is null && _editor is not null;
        if (!args.Handled || drag?.Action != DragAction.Drop || drag.ClipData is not { } data) return;
        var uris = Enumerable.Range(0, data.ItemCount).Select(index => data.GetItemAt(index)?.Uri)
            .OfType<Uri>().Where(uri => uri.Scheme == "content").ToArray();
        args.Handled = uris.Length > 0;
        if (!args.Handled) return;
        var permissions = RequestDragAndDropPermissions(drag);
        _ = RunEditorAsync(async () =>
        {
            try { await AttachEditorFilesAsync(uris); }
            finally { permissions?.Release(); }
        });
    }

    private void BuildProviders(LinearLayout panel, Action close, Action connectionChanged)
    {
        var connection = _editorConnection!;
        var options = AuthoringProviderSession.Services;
        var provider = EditorSelect(panel, "AuthoringProviderLabel", options.Select(item => item.Name).ToArray());
        provider.SetSelection(Math.Max(0, Array.IndexOf(options.ToArray(), connection.Service)));
        var local = Column();
        var endpoint = EditField(local, "AuthoringEndpointLabel", connection.Endpoint);
        local.AddView(Label(UiText.Get("AuthoringSecureEndpoint"), 13));
        panel.AddView(local);
        var hosted = Column();
        var key = EditField(hosted, "AuthoringApiKeyLabel", "", secret: true);
        hosted.AddView(Label(UiText.Get("AuthoringKeyStoreHint"), 13));
        panel.AddView(hosted);
        var model = EditorSelect(panel, "AuthoringModelLabel", [UiText.Get("AuthoringAutomatic")]);
        IReadOnlyList<AuthoringModel> models = [];
        void ResetModels()
        {
            models = [];
            SetEditorItems(model, [UiText.Get("AuthoringAutomatic")]);
        }
        void ConfigureFields()
        {
            bool usesKey = options[provider.SelectedItemPosition].Cloud is not null;
            local.Visibility = usesKey ? ViewStates.Gone : ViewStates.Visible;
            hosted.Visibility = usesKey ? ViewStates.Visible : ViewStates.Gone;
            key.Text = "";
            ResetModels();
        }
        provider.ItemSelected += (_, _) => ConfigureFields();
        endpoint.TextChanged += (_, _) => ResetModels();
        key.TextChanged += (_, _) => ResetModels();
        ConfigureFields();
        hosted.AddView(EditorButton("AuthoringForgetKey", async () =>
        {
            await connection.ForgetAsync(options[provider.SelectedItemPosition].Cloud!.Value, _editorJob!.Token);
            connectionChanged();
            key.Text = "";
            EditorStatus(UiText.Get("AuthoringDisconnected"));
        }));
        panel.AddView(EditorButton("AuthoringLoadModels", () => Connect(false)));
        panel.AddView(EditorButton("AuthoringConnectButton", () => Connect(true)));
        async Task Connect(bool connect)
        {
            string requested = model.SelectedItemPosition > 0 ? models[model.SelectedItemPosition - 1].Id : "";
            _editorJob!.CancelAfter(TimeSpan.FromMinutes(3));
            EditorStatus(UiText.Get(connect ? "AuthoringConnecting" : "AuthoringLoadingModels"));
            models = await connection.ConfigureAsync(options[provider.SelectedItemPosition], endpoint.Text?.Trim() ?? "",
                key.Text?.Trim() ?? "", requested, connect, _editorJob.Token);
            if (connect)
            {
                key.Text = "";
                close();
                return;
            }
            SetEditorItems(model, [UiText.Get("AuthoringAutomatic"), .. models.Select(item => item.Label)]);
            model.SetSelection(Array.FindIndex(models.ToArray(), item => item.Id == requested) + 1);
            EditorStatus(UiText.Format("AuthoringModelsLoaded", models.Count));
        }
    }

    private async Task OpenEditorFileAsync()
    {
        if (!await CanDiscardEditorAsync("AuthoringOpen")) return;
        if (await PickForEditorAsync("*/*") is not { } uri) return;
        await WithEditorFileAsync(uri, (path, token) => Task.Run(() => _editor!.Open(path), token), Package.MaxArchiveBytes, openingDraft: true);
        LeaveEditorPreview();
        _editorPage = null;
        _editorBlock = 0;
        _editorPrompt = _editor!.HasHtmlSource ? UiText.Get("AuthoringInitialPrompt") : "";
        RenderEditor("content");
        EditorStatus(_editor.HasHtmlSource ? UiText.Format("AuthoringImported", EditorFileName(uri)) : UiText.Get("AuthoringOpened"));
    }

    private async Task SaveEditorFileAsync()
    {
        _editorCommit?.Invoke();
        var folder = Directory.CreateTempSubdirectory("dinter-output-");
        string path = Path.Combine(folder.FullName, "Dinter.dint");
        try
        {
            var token = _editorJob!.Token;
            await Task.Run(() => _editor!.Save(path), token);
            if (await PickForEditorAsync("application/vnd.dinter.document", save: true) is not { } uri) return;
            using (Stream destination = ContentResolver!.OpenOutputStream(uri, "wt") ??
                throw new IOException(UiText.Get("FileProviderError")))
            using (Stream source = File.OpenRead(path))
            {
                await source.CopyToAsync(destination, token);
                await destination.FlushAsync(token);
            }
            _editor!.MarkSaved();
            EditorStatus(UiText.Format("AuthoringSaved", EditorFileName(uri)));
        }
        finally { folder.Delete(true); }
    }

    private async Task<Uri?> PickForEditorAsync(string mime, bool save = false) =>
        (await PickEditorFilesAsync(mime, save)).FirstOrDefault();

    private Task<Uri[]> PickEditorFilesAsync(string mime, bool save = false, bool multiple = false,
        IReadOnlyList<string>? types = null)
    {
        var picker = new Intent(save ? Intent.ActionCreateDocument : Intent.ActionOpenDocument);
        picker.AddCategory(Intent.CategoryOpenable);
        picker.SetType(mime);
        if (save) picker.PutExtra(Intent.ExtraTitle, "Dinter.dint");
        if (multiple) picker.PutExtra(Intent.ExtraAllowMultiple, true);
        if (types is not null) picker.PutExtra(Intent.ExtraMimeTypes, types.ToArray());
        var pending = new TaskCompletionSource<Uri[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        _editorPick = pending;
        StartActivityForResult(picker, EditorPickerRequest);
        return pending.Task;
    }

    private async Task<AuthoringAttachment> ReadEditorAttachmentAsync(Uri uri, bool? imagesOnly = null)
    {
        AuthoringAttachment? attachment = null;
        await WithEditorFileAsync(uri, (path, token) => Task.Run(() => attachment = AuthoringAttachment.Read(path, token, imagesOnly), token),
            AuthoringAttachment.MaxFileBytes);
        return attachment!;
    }

    private async Task WithEditorFileAsync(Uri uri, Func<string, CancellationToken, Task> action, long limit, bool openingDraft = false)
    {
        if (uri.Scheme != "content") throw new IOException(UiText.Get("FileProviderError"));
        var folder = Directory.CreateTempSubdirectory("dinter-input-");
        try
        {
            string path = Path.Combine(folder.FullName, AuthoringFile.AttachmentName(EditorFileName(uri)));
            using Stream source = ContentResolver!.OpenInputStream(uri) ?? throw new IOException(UiText.Get("FileProviderError"));
            if (openingDraft && !Contract.IsDocumentPath(path)) limit = 4L * 1024 * 1024;
            await AuthoringFile.StageAsync(source, path, limit, _editorJob!.Token);
            await action(path, _editorJob.Token);
        }
        finally { folder.Delete(true); }
    }

    private string EditorFileName(Uri uri)
    {
        using var cursor = ContentResolver!.Query(uri, [IOpenableColumns.DisplayName], null, null, null);
        return cursor?.MoveToFirst() == true && cursor.GetString(0) is { } name ? name
            : throw new IOException(UiText.Get("FileProviderError"));
    }

    private void LeaveEditorPreview()
    {
        if (_editorPreview is null) return;
        StopVideos();
        _active = _editorReader!;
        _editorPreview = null;
    }

    private async Task CloseEditorAsync()
    {
        if (!await CanDiscardEditorAsync("Close")) return;
        LeaveEditorPreview();
        _editor = null;
        _editorControls.Clear();
        _editorReader = null;
        UnregisterEditorBack();
        BuildShell();
        RenderActive();
    }

    private async Task<bool> CanDiscardEditorAsync(string action)
    {
        bool dirty;
        try
        {
            _editorCommit?.Invoke();
            dirty = _editor!.IsDirty || _editor.Attachments.Count > 0;
        }
        catch (InvalidDataException) { dirty = true; }
        if (!dirty) return true;
        var choice = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var dialog = new AlertDialog.Builder(this).SetMessage(UiText.Get("AuthoringDiscard"))!
            .SetPositiveButton(UiText.Get(action), (_, _) => choice.TrySetResult(true))!
            .SetNegativeButton(UiText.Get("Cancel"), (_, _) => choice.TrySetResult(false))!.Create()!;
        dialog.DismissEvent += (_, _) => choice.TrySetResult(false);
        dialog.Show();
        return await choice.Task;
    }

    private Button EditorButton(string key, Action action) => EditorButton(key, () => { action(); return Task.CompletedTask; });
    private Button EditorButton(string key, Func<Task> action) => Action(UiText.Get(key), () => _ = RunEditorAsync(action));
    private async Task RunEditorAsync(Func<Task> action)
    {
        if (_editorJob is not null) return;
        using var pending = new CancellationTokenSource();
        _editorJob = pending;
        var controls = new List<View>();
        if (_providerPanel is { } provider) DisableChildren(provider, controls);
        else foreach (var control in _editorControls) DisableChildren(control, controls);
        try { await action(); }
        catch (OperationCanceledException) { EditorStatus(UiText.Get("AuthoringSendCancelled")); }
        catch (Exception error) when (error is IOException or InvalidDataException or InvalidOperationException or UnauthorizedAccessException or
            ArgumentException or System.Net.Http.HttpRequestException or System.Text.Json.JsonException or
            Java.IO.IOException or Java.Lang.SecurityException or KeyNotFoundException)
        { EditorStatus(error.Message); }
        finally
        {
            _editorJob = null;
            _editorPick = null;
            if (!_destroyed) foreach (var view in controls) view.Enabled = true;
            if (_showEditorProviderAfterRequest)
            {
                _showEditorProviderAfterRequest = false;
                if (!_destroyed) ShowEditorProviders();
            }
        }
    }

    private static void DisableChildren(View view, List<View> controls)
    {
        if (view is ViewGroup group)
        {
            for (int index = 0; index < group.ChildCount; index++)
                if (group.GetChildAt(index) is { } child) DisableChildren(child, controls);
        }
        if (view.Enabled) { view.Enabled = false; controls.Add(view); }
    }

    private void EditorStatus(string value)
    {
        if (!_destroyed && (_providerNotice ?? _editorNotice) is { } notice)
        {
            notice.Text = value;
            notice.Visibility = string.IsNullOrEmpty(value) ? ViewStates.Gone : ViewStates.Visible;
        }
    }

    private EditText EditField(LinearLayout panel, string label, string text, bool multiline = false, bool secret = false)
    {
        string caption = UiText.Get(label).TrimStart('_');
        panel.AddView(Label(caption, 14, true));
        var box = new EditText(this)
        {
            Text = text, ContentDescription = caption,
            InputType = InputTypes.ClassText | (secret ? InputTypes.TextVariationPassword | InputTypes.TextFlagNoSuggestions
                : multiline ? InputTypes.TextFlagMultiLine | InputTypes.TextFlagCapSentences : InputTypes.TextFlagCapSentences),
            SaveEnabled = !secret
        };
        if (multiline)
        {
            box.SetMinLines(4);
            box.Gravity = GravityFlags.Top | GravityFlags.Start;
        }
        else box.SetMaxLines(1);
        if (secret) box.ImportantForAutofill = ImportantForAutofill.No;
        AddEditorField(panel, box);
        return box;
    }

    private Spinner EditorSelect(LinearLayout panel, string name, string[] items)
    {
        string caption = UiText.Get(name).TrimStart('_');
        panel.AddView(Label(caption, 14, true));
        var selector = new Spinner(this) { ContentDescription = caption };
        SetEditorItems(selector, items);
        panel.AddView(selector, -1, Dp(48));
        return selector;
    }

    private void SetEditorItems(Spinner selector, string[] items)
    {
        var adapter = new ArrayAdapter<string>(this, Resource.Layout.reader_select_item, items);
        adapter.SetDropDownViewResource(global::Android.Resource.Layout.SimpleSpinnerDropDownItem);
        selector.Adapter = adapter;
    }
}
