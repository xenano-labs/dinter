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
    private Button? _editorSend;
    private View? _editorContent;
    private string? _editorPage;
    private int _editorBlock;
    private string _editorPrompt = "";
    private bool _editorImages;
    private EditorBack? _editorBack;

    private void ShowEditor()
    {
        if (_editorPreview is not null)
        {
            ReturnFromPreview();
            return;
        }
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
        RenderEditor("content");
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
        if (_editorPreview is not null) ReturnFromPreview();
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
        _editorCommit = null;
        _editorSend = null;
        var root = Column();
        root.SetFitsSystemWindows(true);
        root.SetBackgroundColor(Color(Canvas));
        var actions = Row();
        actions.AddView(EditorButton("Close", CloseEditorAsync));
        actions.AddView(EditorButton("AuthoringOpen", OpenEditorFileAsync));
        actions.AddView(EditorButton("AuthoringSave", SaveEditorFileAsync));
        var provider = Action(UiText.Get("AuthoringProviderAccess"), ShowEditorProviders);
        var modes = Row();
        modes.AddView(EditorButton("AuthoringContent", () => SwitchEditor("content")));
        modes.AddView(EditorButton("AuthoringAssistant", () => SwitchEditor("assistant")));
        modes.AddView(EditorButton("AuthoringManifest", () => SwitchEditor("manifest")));
        modes.AddView(EditorButton("AuthoringPreview", PreviewEditor));
        root.AddView(provider);
        root.AddView(new HorizontalScrollView(this) { ContentDescription = UiText.Get("AuthoringEditor") }.WithChild(actions));
        root.AddView(new HorizontalScrollView(this).WithChild(modes));
        _editorNotice = Label("", 14, color: Muted);
        _editorNotice.SetPadding(Dp(12), Dp(5), Dp(12), 0);
        _editorNotice.AccessibilityLiveRegion = AccessibilityLiveRegion.Polite;
        root.AddView(_editorNotice);
        var cancel = Action(UiText.Get("Cancel"), () => _editorJob?.Cancel());
        cancel.Visibility = ViewStates.Gone;
        _editorCancel = cancel;
        root.AddView(cancel);
        var panel = Column();
        panel.SetPadding(Dp(14), Dp(8), Dp(14), Dp(28));
        var scroll = new ScrollView(this) { FillViewport = true };
        scroll.AddView(panel);
        root.AddView(scroll, new LinearLayout.LayoutParams(-1, 0, 1));
        _editorContent = panel;
        switch (mode)
        {
            case "manifest": BuildManifest(panel); break;
            case "assistant": BuildAssistant(panel); break;
            default: BuildContent(panel); break;
        }
        SetContentView(root);
    }

    private void SwitchEditor(string mode) { _editorCommit?.Invoke(); RenderEditor(mode); }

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
        BuildProviders(panel, dialog.Dismiss);
        dialog.DismissEvent += (_, _) =>
        {
            _providerPanel = null;
            _providerNotice = null;
            _editorJob?.Cancel();
            if (_editorConnection?.Provider?.SupportsImageInput != true) _editorImages = false;
            if (!_destroyed && _editorSend is not null) RenderEditor("assistant");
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
        int blockIndex = _editorBlock = Math.Clamp(_editorBlock, 0, editable.Length - 1);
        var title = EditField(panel, "AuthoringDocumentTitle", document.Title);
        panel.AddView(Action(UiText.Get("AuthoringSelectedPage") + " · " + page.Title, () =>
            ChooseEditorItem("AuthoringSelectedPage", document.Pages.Select(item => item.Title).ToArray(), index =>
            {
                _editorPage = document.Pages[index].Id;
                _editorBlock = _editorRow = 0;
            })));
        var pageTitle = EditField(panel, "AuthoringPageTitle", page.Title);
        var block = editable[blockIndex];
        panel.AddView(Action(UiText.Get("AuthoringSelectedBlock") + " · " + (block.Title ?? block.Type), () =>
            ChooseEditorItem("AuthoringSelectedBlock", editable.Select((item, index) =>
                $"{index + 1}. {item.Title ?? item.Type}").ToArray(), index => { _editorBlock = index; _editorRow = 0; })));
        var text = block.Type == "text" ? EditField(panel, "AuthoringTextLabel", AuthoringEditorSession.BlockText(block), multiline: true) : null;
        var blockTitle = block.Type is "table" or "link" ? EditField(panel, "AuthoringTitleLabel", block.Title ?? "") : null;
        var target = block.Type == "link" ? EditField(panel, "AuthoringTargetLabel", block.Page ?? block.Url ?? "") : null;
        EditText[]? cells = null;
        int row = -1;
        if (block.Type == "table" && document.Datasets[block.Dataset!] is { Rows.Length: > 0 } data)
        {
            row = _editorRow = Math.Clamp(_editorRow, 0, data.Rows.Length - 1);
            panel.AddView(Action(UiText.Get("AuthoringSelectTableRow") + " · " + AuthoringTable.RowLabel(row, data), () =>
                ChooseEditorItem("AuthoringSelectTableRow", Enumerable.Range(0, data.Rows.Length)
                    .Select(index => AuthoringTable.RowLabel(index, data)).ToArray(), index => _editorRow = index)));
            cells = data.Fields.Select((field, index) =>
            {
                var cell = new EditText(this) { Text = AuthoringTable.Value(data, row, index), ContentDescription = field.Label };
                panel.AddView(Label(field.Label));
                panel.AddView(cell);
                return cell;
            }).ToArray();
        }
        _editorCommit = () => draft.UpdateContent(title.Text ?? "", page.Id, pageTitle.Text ?? "", blockIndex, text?.Text ?? "",
            blockTitle?.Text?.Trim(), target?.Text?.Trim(), row, cells?.Select(cell => cell.Text ?? "").ToArray());
        if (block.Type == "table") panel.AddView(EditorButton("AuthoringTableAvailableWidth", () =>
        {
            _editorCommit?.Invoke();
            draft.ResetTableWidth(page.Id, blockIndex);
            RenderEditor("content");
        }));
        panel.AddView(EditorButton("AuthoringAddPage", () =>
        {
            _editorCommit?.Invoke();
            _editorPage = draft.AddPage();
            _editorBlock = 0;
            RenderEditor("content");
        }));
        panel.AddView(EditorButton("AuthoringAddText", () =>
        {
            _editorCommit?.Invoke();
            _editorBlock = draft.AddText(page.Id);
            RenderEditor("content");
        }));
        panel.AddView(EditorButton("AuthoringDeleteBlock", () =>
        {
            _editorCommit?.Invoke();
            draft.RemoveBlock(page.Id, blockIndex);
            RenderEditor("content");
        }));
        panel.AddView(EditorButton("AuthoringInsertImage", async () =>
        {
            _editorCommit?.Invoke();
            if (await PickEditorFilesAsync("image/*", types: AuthoringAttachment.ImageMimeTypes) is not [var uri]) return;
            var image = await ReadEditorAttachmentAsync(uri, imagesOnly: true);
            draft.Attach(image);
            _editorBlock = draft.InsertImage(page.Id, image);
            RenderEditor("content");
        }));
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
        panel.AddView(Label(connection.Provider is not null
            ? UiText.Format("AuthoringConnected", connection.Service!.Name, connection.Model!)
            : UiText.Get("AuthoringConnectBeforeSending"), 15, true));
        panel.AddView(Label(UiText.Get("AuthoringPrivacy"), 13));
        foreach (var message in draft.History)
            panel.AddView(Label(UiText.Get(message.Role == "user" ? "AuthoringYou" : "AuthoringAssistantName") +
                Environment.NewLine + message.Content, 14));
        var prompt = EditField(panel, "AuthoringMessageLabel", _editorPrompt, multiline: true);
        prompt.TextChanged += (_, _) => _editorPrompt = prompt.Text ?? "";
        bool attachedImages = draft.Attachments.Any(attachment => attachment.Image is not null);
        bool supportsImages = connection.Provider?.SupportsImageInput == true;
        if (!attachedImages || !supportsImages) _editorImages = false;
        if (attachedImages && supportsImages)
        {
            var images = new CheckBox(this) { Text = UiText.Get("AuthoringShareImages"), Checked = _editorImages };
            images.CheckedChange += (_, _) => _editorImages = images.Checked;
            panel.AddView(images);
        }
        else if (attachedImages) panel.AddView(Label(UiText.Get("AuthoringImagesLocalOnly"), 13));
        panel.AddView(EditorButton("AuthoringAttach", () => PickEditorAttachmentAsync(images: false)));
        panel.AddView(EditorButton("AuthoringAttachImages", () => PickEditorAttachmentAsync(images: true)));
        foreach (var attachment in draft.Attachments)
        {
            panel.AddView(Label(attachment.Name, 14));
            panel.AddView(EditorButton("AuthoringRemove", () => { draft.Detach(attachment); RenderEditor("assistant"); }));
        }
        var activity = Column();
        activity.Visibility = ViewStates.Gone;
        var activityText = Label("");
        activity.AddView(activityText);
        activity.AddView(new ProgressBar(this, null, global::Android.Resource.Attribute.ProgressBarStyleHorizontal)
            { Indeterminate = true });
        panel.AddView(activity);
        var send = EditorButton("AuthoringSend", async () =>
        {
            if (connection.Provider is not { } provider || string.IsNullOrWhiteSpace(_editorPrompt)) return;
            _editorJob!.CancelAfter(TimeSpan.FromMinutes(10));
            activity.Visibility = ViewStates.Visible;
            try
            {
                var reply = await draft.SendAsync(provider, _editorPrompt, _editorImages, _editorJob.Token, stage => activityText.Text = stage);
                _editorPrompt = "";
                RenderEditor("assistant");
                EditorStatus(UiText.Get(reply.Document is null ? "AuthoringAnswerReceived" : "AuthoringDraftReady"));
            }
            finally { activity.Visibility = ViewStates.Gone; }
        });
        send.Enabled = connection.Provider is not null;
        _editorSend = send;
        panel.AddView(send);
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

    private void BuildProviders(LinearLayout panel, Action close)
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

    private void PreviewEditor()
    {
        _editorCommit?.Invoke();
        var publication = _editor!.Preview();
        _active = _editorPreview = new ReaderTab { Document = publication, Session = new ReaderSession(publication.Definition) };
        BuildShell();
        RenderActive();
    }

    private void ReturnFromPreview()
    {
        StopVideos();
        _active = _editorReader!;
        _editorPreview = null;
        RenderEditor("content");
    }

    private async Task CloseEditorAsync()
    {
        if (!await CanDiscardEditorAsync("Close")) return;
        _editor = null;
        _editorContent = null;
        _editorSend = null;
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
    private Button? _editorCancel;

    private async Task RunEditorAsync(Func<Task> action)
    {
        if (_editorJob is not null) return;
        using var pending = new CancellationTokenSource();
        _editorJob = pending;
        if (_editorCancel is not null) _editorCancel.Visibility = ViewStates.Visible;
        var controls = new List<View>();
        if ((_providerPanel ?? _editorContent) is { } content) DisableChildren(content, controls);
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
            if (_editorCancel is not null && !_destroyed) _editorCancel.Visibility = ViewStates.Gone;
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
        if (!_destroyed && (_providerNotice ?? _editorNotice) is { } notice) notice.Text = value;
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
        box.SetTextColor(Color(Ink));
        if (multiline) box.SetMinLines(4);
        if (secret) box.ImportantForAutofill = ImportantForAutofill.No;
        panel.AddView(box);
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

internal static class EditorScroll
{
    public static HorizontalScrollView WithChild(this HorizontalScrollView scroll, View view)
    {
        scroll.AddView(view);
        return scroll;
    }
}
