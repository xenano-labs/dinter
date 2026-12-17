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
    private string _editorSource = "";
    private readonly Dictionary<string, AuthoringEditorSession> _parkedEditors = new(StringComparer.Ordinal);
    private bool _editorVisible;
    private AuthoringProviderSession? _editorConnection;
    private ReaderTab? _editorReader;
    private ReaderTab? _editorPreview;
    private int _previewSize;
    // HorizontalScrollView measures its child with an unspecified horizontal size.
    private sealed class PreviewColumn(global::Android.Content.Context context,int width) : LinearLayout(context)
    {
        protected override void OnMeasure(int widthMeasureSpec,int heightMeasureSpec) =>
            base.OnMeasure(MeasureSpec.MakeMeasureSpec(width,MeasureSpecMode.Exactly),heightMeasureSpec);
    }
    private float ReaderWidth => _editorPreview!=null && _previewSize!=0
        ? AuthoringPresentation.PreviewWidths[_previewSize]
        : Resources!.DisplayMetrics!.WidthPixels / Resources.DisplayMetrics.Density;
    private TaskCompletionSource<Uri[]>? _editorPick;
    private int _editorRow;
    private CancellationTokenSource? _editorJob;
    private CancellationTokenSource? _assistantRequest;
    private TextView? _assistantActivity;
    private bool _showEditorProviderAfterRequest;
    private LinearLayout? _providerPanel;
    private TextView? _providerNotice;
    private Action? _editorCommit;
    private TextView? _editorNotice;
    private readonly List<View> _editorControls = [];
    private string _editorMode = "assistant";
    private string? _editorPage;
    private string? _expandedEditorPage;
    private int _editorBlock = -1;
    private bool _editorInspect;
    private string _editorPrompt = "";
    private bool _editorImages;
    private EditorBack? _editorBack;

    private bool _restoringProvider;

    private void ShowEditor() => ShowEditor("content");

    private void ShowVisualEditor() => _ = RunEditorAsync(() => SwitchVisualEditorAsync("content"));

    private void ShowReaderAssistant() => _ = RunEditorAsync(() => SwitchVisualEditorAsync("assistant"));

    private async Task SwitchVisualEditorAsync(string mode)
    {
        if (_editorVisible) return;
        var target = _active;
        // A tab with a source URI and no publication is still loading.
        if (target.Document is null && target.Source is not null) return;
        string source = target.Source?.ToString() ?? target.BlankEditorId;
        if (_editor is { } current && _editorSource != source)
        {
            bool keep = current.CanUndo || current.CanRedo;
            if (current.IsDirty || current.Attachments.Count > 0)
            {
                var choice = await ChooseDraftSwitchAsync(current.HasDocument);
                if (choice == DraftSwitch.Cancel || _destroyed || !ReferenceEquals(target, _active)) return;
                if (choice == DraftSwitch.Save && !await SaveEditorFileAsync()) return;
                if (_destroyed || !ReferenceEquals(target, _active)) return;
                keep = choice != DraftSwitch.Discard;
                if (!keep)
                {
                    current.ClearRecovery();
                    if (current.RecoveryError is not null) { EditorStatus(""); return; }
                }
            }
            if (keep)
            {
                if (_parkedEditors.Remove(_editorSource, out var previous)) previous.Dispose();
                _parkedEditors.Add(_editorSource, current);
            }
            else current.Dispose();
            _assistantRequest?.Cancel();
            _editor = null;
        }
        if (_editor is null)
        {
            _editorSource = source;
            if (!_parkedEditors.Remove(source, out _editor))
            {
                _editor = CreateEditorSession();
                if (target.Document is { } publication) _editor.Open(publication);
            }
            ResetEditorSelection();
        }
        ShowEditor(mode);
    }

    private enum DraftSwitch { Save, Keep, Discard, Cancel }

    private async Task<DraftSwitch> ChooseDraftSwitchAsync(bool canSave)
    {
        (DraftSwitch Choice, string Label)[] options = canSave
            ? [(DraftSwitch.Save, "AuthoringSave"), (DraftSwitch.Keep, "PresentationKeepDraft"), (DraftSwitch.Discard, "PresentationDiscardDraft")]
            : [(DraftSwitch.Keep, "PresentationKeepDraft"), (DraftSwitch.Discard, "PresentationDiscardDraft")];
        var result = new TaskCompletionSource<DraftSwitch>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var dialog = new AlertDialog.Builder(this).SetTitle(UiText.Get("PresentationSwitchDraft"))!
            .SetItems(options.Select(option => UiText.Get(option.Label)).ToArray(), (_, e) => result.TrySetResult(options[e.Which].Choice))!
            .SetNegativeButton(UiText.Get("Cancel"), (_, _) => result.TrySetResult(DraftSwitch.Cancel))!.Create()!;
        dialog.DismissEvent += (_, _) => result.TrySetResult(DraftSwitch.Cancel);
        dialog.Show();
        return await result.Task;
    }

    private AuthoringEditorSession CreateEditorSession() => new(
        recoveryDirectory: Path.Combine(FilesDir!.AbsolutePath, "drafts"));

    private AuthoringProviderSession ProviderSession() => _editorConnection ??= new(new AndroidAuthoringKeys(ApplicationContext!),
        profiles: new AuthoringProviderProfileStore(Path.Combine(FilesDir!.AbsolutePath, "authoring-provider.json")));

    private void ResetEditorSelection()
    {
        _editorPage = _expandedEditorPage = null;
        _editorBlock = -1;
        _editorRow = 0;
        _editorPrompt = "";
        _editorInspect = _editorImages = false;
    }

    private void ShowEditor(string mode)
    {
        if (_editorVisible) return;
        StopVideos();
        _active.Scroll = _scroll.ScrollY;
        _editorReader = _active;
        if (_editor is null && !_parkedEditors.Remove("", out _editor)) _editor = CreateEditorSession();
        ProviderSession();
        _editorVisible = true;
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            _editorBack = new EditorBack(HandleEditorBack);
            OnBackInvokedDispatcher?.RegisterOnBackInvokedCallback(0, _editorBack);
        }
        RenderEditor(mode);
    }

    public override void OnBackPressed()
    {
        if (_editorVisible) { HandleEditorBack(); return; }
#pragma warning disable CA1422 // Preserve Android's default action when this legacy callback is dispatched.
        base.OnBackPressed();
#pragma warning restore CA1422
    }

    private void HandleEditorBack()
    {
        if (_editorPreview is not null)
        {
            if (_history.Count > 0) Return();
            else SwitchEditor("assistant");
        }
        else if (_editorJob is null && _editorMode == "content" && _editorInspect)
            _ = RunEditorAsync(() => { ShowEditorStructure(); return Task.CompletedTask; });
        else if (_editorJob is null && _editorMode != "assistant" && _editorConnection?.Provider!=null)
            _ = RunEditorAsync(() => SelectEditorMode("assistant"));
        else _ = RunEditorAsync(() => OpenReaderTabAsync(_editorReader!));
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
        if (mode=="assistant" && _editorConnection?.Provider==null) mode="content";
        _editorMode = mode;
        _editorCommit = null;
        _editorControls.Clear();
        var root = Column();
        root.SetFitsSystemWindows(true);
        root.SetBackgroundColor(Color(Canvas));
        root.FocusableInTouchMode = true;
        root.AddView(BuildDocumentTabs());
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
            case "proposal":
                panel.AddView(Choose(AuthoringPresentation.PreviewLabels,_previewSize,index=>{
                    if(index<0 || index==_previewSize || _editorPreview==null) return;
                    _previewSize=index;
                    StopVideos();
                    RenderEditor(mode);
                },UiText.Get("PreviewSize")));
                if(_previewSize==0) BuildReaderSurface(panel);
                else
                {
                    var viewport=new HorizontalScrollView(this);
                    int width=Dp(AuthoringPresentation.PreviewWidths[_previewSize]);
                    var preview=new PreviewColumn(this,width) {Orientation=Orientation.Vertical};
                    viewport.AddView(preview,width,-1);
                    panel.AddView(viewport,new LinearLayout.LayoutParams(-1,0,1));
                    BuildReaderSurface(preview);
                }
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
        if (_editorConnection?.Service!=null && _editorConnection.Provider==null) _ = RestoreEditorProviderAsync();
    }

    private async Task RestoreEditorProviderAsync()
    {
        var connection = ProviderSession();
        if (_restoringProvider || connection.Service is null || connection.Provider is not null) return;
        _restoringProvider = true;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        try
        {
            await connection.RestoreAsync(timeout.Token);
            if (connection.Provider is not null && !_destroyed && _editorVisible && _editorJob==null)
                RefreshProviderControls(openAssistant:false);
        }
        catch (OperationCanceledException) { }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or
            System.Net.Http.HttpRequestException or System.Text.Json.JsonException or InvalidOperationException or KeyNotFoundException)
        {
            if (!_destroyed && _editorVisible && _editorMode == "assistant") EditorStatus(error.Message);
        }
        finally { _restoringProvider = false; }
    }

    private void RefreshProviderControls(bool openAssistant)
    {
        // A provider can finish connecting after the user has started typing.
        // Leave incomplete or invalid edits in place so the author can correct them.
        try { _editorCommit?.Invoke(); }
        catch (Exception error) when (IsEditorError(error)) { EditorStatus(error.Message); return; }
        if (openAssistant) LeaveEditorPreview();
        RenderEditor(openAssistant ? "assistant" : _editorMode);
    }

    private void SwitchEditor(string mode)
    {
        if (mode == _editorMode || mode != "assistant" && !_editor!.HasDocument) return;
        _editorCommit?.Invoke();
        if (mode is "preview" or "proposal")
        {
            var publication = mode == "proposal" ? _editor!.Proposal!.Preview() : _editor!.Preview();
            _active = _editorPreview = new ReaderTab
            {
                Document = publication, Session = new ReaderSession(publication.Definition), Page = _editorPage
            };
        }
        else LeaveEditorPreview();
        HideEditorKeyboard();
        RenderEditor(mode);
    }

    private Task OpenEditorProviderSettingsAsync()
    {
        ShowEditorProviders();
        return Task.CompletedTask;
    }

    private void ShowEditorProviders()
    {
        if (_providerPanel is not null || _destroyed) return;
        if (_editorJob is not null || _assistantRequest is not null)
        {
            _showEditorProviderAfterRequest = true;
            EditorStatus(UiText.Get("AuthoringProviderQueued"));
            return;
        }

        ProviderSession();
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
        bool connected = false;
        BuildProviders(panel, () => { connected = true; dialog.Dismiss(); }, () => connectionChanged = true);
        dialog.DismissEvent += (_, _) =>
        {
            _providerPanel = null;
            _providerNotice = null;
            _editorJob?.Cancel();
            if (connected || connectionChanged || _editorConnection?.Provider?.SupportsImageInput != true) _editorImages = false;
            if (_destroyed) return;
            if ((connected || connectionChanged) && _editorVisible) RefreshProviderControls(connected);
        };
        dialog.Show();
    }

    private void BuildContent(LinearLayout panel)
    {
        var draft = _editor!;
        var document = draft.Document;
        var page = document.Pages.FirstOrDefault(item => item.Id == _editorPage);
        var blocks = page is null ? [] : AuthoringEditorSession.BlocksForEditing(page).ToArray();
        var block = _editorBlock >= 0 ? blocks.ElementAtOrDefault(_editorBlock) : null;
        if (!_editorInspect)
        {
            BuildEditorDesigner(panel, document);
            return;
        }

        var structure = EditorButton("AuthoringDesign", ShowEditorStructure);
        StyleEditorAction(structure);
        panel.AddView(structure, new LinearLayout.LayoutParams(-2, -2) { BottomMargin = Dp(12) });
        string heading = block?.Type switch
        {
            "text" => UiText.Get("AuthoringSelectedText"),
            "table" => UiText.Get("AuthoringSelectedTable"),
            not null => EditorBlockCaption(block),
            _ => page?.Title ?? UiText.Get("AuthoringDocument")
        };
        panel.AddView(Label(heading, 20, true));
        if (page is null)
        {
            var title = EditField(panel, "AuthoringTitleLabel", document.Title);
            var description = EditField(panel, "AuthoringMobileDescription", document.Description ?? "", multiline: true);
            _editorCommit = () =>
            {
                if (title.Text != document.Title || description.Text != (document.Description ?? ""))
                    draft.UpdateDocument(title.Text ?? "", description.Text ?? "");
            };
        }
        else if (block is null)
        {
            var title = EditField(panel, "AuthoringTitleLabel", page.Title);
            _editorCommit = () => draft.UpdateContent(document.Title, page.Id, title.Text ?? "", -1, "");
            AddPresentationTools(panel, page, null, -1, -1);
        }
        else BuildEditorBlock(panel, document, page, block);

        var apply = EditorButton("AuthoringApply", () =>
        {
            _editorCommit?.Invoke();
            HideEditorKeyboard();
            RenderEditor("content");
            EditorStatus(UiText.Get("AuthoringApplied"));
        });
        StyleEditorAction(apply);
        panel.AddView(apply, new LinearLayout.LayoutParams(-2, -2) { TopMargin = Dp(8), BottomMargin = Dp(10) });
        if (page is not null && block is null)
        {
            AddEditorPair(panel, EditorButton("AuthoringAddText", () => AddEditorText(page.Id)),
                EditorButton("AuthoringMobileInsertImage", () => InsertEditorImageAsync(page.Id)), top: 0);
        }
        if (page is not null && block is not null)
        {
            panel.AddView(EditorButton("AuthoringDeleteBlock", () =>
            {
                draft.RemoveBlock(page.Id, _editorBlock, addPlaceholder: false);
                    _editorBlock = -1;
                RenderEditor("content");
            }), -2, -2);
        }
    }

    private void BuildEditorStructure(LinearLayout panel, Document document)
    {
        panel.AddView(Label(UiText.Get("AuthoringStructure"), 16, true),
            new LinearLayout.LayoutParams(-1, -2) { BottomMargin = Dp(8) });
        AddNode(panel, document.Title, 0, () => SelectEditorNode(null, -1), bold: true);
        panel.AddView(EditorButton("AuthoringAddPage", () => SelectEditorNode(_editor!.AddPage(), -1)), -2, -2);
        foreach (var page in document.Pages)
        {
            var nodes = Row();
            nodes.SetPadding(Dp(12), 0, 0, 0);
            bool expanded = page.Id == _expandedEditorPage;
            var expand = EditorIcon(expanded ? "▾" : "▸", expanded ? "AuthoringMobileCollapsePage" : "AuthoringMobileExpandPage", () =>
            {
                _expandedEditorPage = expanded ? null : page.Id;
                RenderEditor("content");
            }, 17);
            expand.ContentDescription += " · " + page.Title;
            nodes.AddView(expand, Dp(48), -2);
            var name = StructureNode(page.Title, () => SelectEditorNode(page.Id, -1), bold: true);
            nodes.AddView(name, new LinearLayout.LayoutParams(0, -2, 1));
            panel.AddView(nodes);
            if (!expanded) continue;
            int index = 0;
            AddBlocks(page.Blocks, depth: 0);

            void AddBlocks(Block[] items, int depth)
            {
                foreach (var item in items)
                {
                    int selected = index++;
                    AddNode(panel, EditorBlockCaption(item), 2 + Math.Min(depth, 4), () => SelectEditorNode(page.Id, selected));
                    if (item.Blocks is { Length: > 0 } children) AddBlocks(children, depth + 1);
                }
            }
        }
    }

    private void AddNode(LinearLayout panel, string title, int depth, Action select, bool bold = false)
    {
        var node = StructureNode(title, select, bold);
        panel.AddView(node, new LinearLayout.LayoutParams(-1, -2) { MarginStart = Dp(depth * 16) });
    }

    private Button StructureNode(string title, Action select, bool bold)
    {
        var node = TabAction(title, select);
        node.Gravity = GravityFlags.CenterVertical | GravityFlags.Start;
        node.SetTextColor(Color(Ink));
        if (bold) node.SetTypeface(node.Typeface, global::Android.Graphics.TypefaceStyle.Bold);
        return node;
    }

    private void SelectEditorNode(string? page, int block)
    {
        _editorPage = page;
        if (page is not null) _expandedEditorPage = page;
        _editorBlock = block;
        _editorRow = 0;
        _editorInspect = true;
        RenderEditor("content");
    }

    private void ShowEditorStructure()
    {
        _editorCommit?.Invoke();
        _editorInspect = false;
        HideEditorKeyboard();
        RenderEditor("content");
    }

    private void BuildEditorBlock(LinearLayout panel, Document document, Page page, Block block)
    {
        var text = block.Type == "text" ? EditField(panel, "AuthoringTextLabel", AuthoringEditorSession.BlockText(block), multiline: true) : null;
        if (text is not null) AddTextTools(panel, text, page.Id, _editorBlock);
        var blockTitle = block.Type != "text"
            ? EditField(panel, "AuthoringTitleLabel", block.Title ?? "") : null;
        var target = block.Type == "link" ? EditField(panel, "AuthoringTargetLabel", block.Page ?? block.Url ?? "") : null;
        EditText[]? cells = null;
        int row = -1;
        int blockIndex = _editorBlock;
        if (block.Type is "table" or "chart")
        {
            if (block.Type == "table" && block.Style?.MaxWidth is not null) panel.AddView(EditorButton("AuthoringTableAvailableWidth", () =>
            {
                _editorCommit?.Invoke();
                _editor!.ResetTableWidth(page.Id, blockIndex);
                RenderEditor("content");
            }), -2, -2);
            if (document.Datasets[block.Dataset!] is { Rows.Length: > 0 } data)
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
        }
        _editorCommit = () => _editor!.UpdateContent(document.Title, page.Id, page.Title, blockIndex, text?.Text ?? "",
            blockTitle?.Text?.Trim(), target?.Text?.Trim(), row, cells?.Select(cell => cell.Text ?? "").ToArray());
        AddPresentationTools(panel, page, block, blockIndex, row);
    }

    private void AddEditorText(string page) => ShowContentEntry(text =>
        SelectEditorNode(page, _editor!.AddText(page, text)));

    private async Task InsertEditorImageAsync(string page)
    {
        _editorCommit?.Invoke();
        if (await PickEditorFilesAsync("image/*", types: AuthoringAttachment.ImageMimeTypes) is not [var uri]) return;
        var image = await ReadEditorAttachmentAsync(uri, imagesOnly: true);
        _editor!.Attach(image);
        SelectEditorNode(page, _editor.InsertImage(page, image));
    }

    private void ShowContentEntry(Action<string> insert)
    {
        _editorCommit?.Invoke();
        var fields = Column();
        fields.SetPadding(Dp(16), Dp(8), Dp(16), 0);
        var text = EditField(fields, "AuthoringTextLabel", "", multiline: true);
        var scroll = new ScrollView(this);
        scroll.AddView(fields);
        var dialog = new AlertDialog.Builder(this).SetTitle(UiText.Get("AuthoringAddText"))!.SetView(scroll)!
            .SetNegativeButton(UiText.Get("Cancel"), (_, _) => { })!
            .SetPositiveButton(UiText.Get("AuthoringMobileAdd"), (_, _) => _ = RunEditorAsync(() =>
            {
                insert(text.Text?.Trim() ?? "");
                return Task.CompletedTask;
            }))!.Create()!;
        dialog.Show();
        var add = dialog.GetButton((int)DialogButtonType.Positive)!;
        add.Enabled = false;
        text.TextChanged += (_, _) => add.Enabled = !string.IsNullOrWhiteSpace(text.Text);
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
        string original = AuthoringDraft.Manifest(_editor!.Document);
        var manifest = EditField(panel, "AuthoringManifest", original, multiline: true);
        panel.SetPadding(Dp(16), Dp(16), Dp(16), Dp(12));
        manifest.SetMinLines(1);
        var space = (LinearLayout.LayoutParams)manifest.LayoutParameters!;
        space.Height = 0;
        space.Weight = 1;
        manifest.LayoutParameters = space;
        _editorCommit = () =>
        {
            if (manifest.Text != original) _editor.Apply(manifest.Text ?? "");
        };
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
            thread.AddView(Label(UiText.Format("AuthoringConnected", connection.Service!.DisplayName(connection.Endpoint), connection.Model!), 13, true, Muted));
        var welcome = Column();
        if (draft.History.Count == 0 && !draft.HasDocument)
        {
            welcome.AddView(Label(UiText.Get("AuthoringMobileChatWelcome"), 18, true));
            thread.AddView(welcome, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(8), BottomMargin = Dp(8) });
        }
        if (connection.Provider is null)
        {
            var connect = TabAction(UiText.Get("AuthoringConnectTitle"), ShowEditorProviders);
            connect.SetPaddingRelative(0, 0, Dp(8), 0);
            thread.AddView(connect, -2, -2);
        }
        foreach (var message in draft.History)
            AddMessage(message.Role == "user", message.Content);
        if (draft.Proposal is not null)
        {
            thread.AddView(Label(UiText.Get("AuthoringProposalReady"), 14, true));
            thread.AddView(EditorButton("AuthoringProposalPreview", () => SwitchEditor("proposal")), -2, -2);
            thread.AddView(EditorButton("AuthoringProposalApply", () =>
            {
                draft.ApplyProposal();
                ResetEditorSelection();
                SwitchEditor("content");
                EditorStatus(UiText.Get("AuthoringDraftReady"));
            }), -2, -2);
            thread.AddView(EditorButton("AuthoringProposalDiscard", () =>
            {
                draft.DiscardProposal();
                RenderEditor("assistant");
            }), -2, -2);
        }
        if (draft.HasDocument)
        {
            var result = EditorButton("AuthoringMobileViewResult", () => SwitchEditor("preview"));
            StyleEditorAction(result, primary: true);
            thread.AddView(result, new LinearLayout.LayoutParams(-2, -2) { TopMargin = Dp(4) });
        }

        bool attachedImages = draft.Attachments.Any(attachment => attachment.IsImage);
        bool supportsImages = connection.Provider?.SupportsImageInput == true;
        if (!attachedImages || !supportsImages) _editorImages = false;
        var composer = Column();
        composer.SetBackgroundColor(Color(Surface));
        composer.SetPadding(Dp(10), 0, Dp(10), Dp(7));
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
        var attach = Row();
        AddAttachmentAction("AuthoringAttach", false);
        AddAttachmentAction("AuthoringAttachImages", true);
        composer.AddView(attach);

        var prompt = new EditText(this)
        {
            Text = _editorPrompt, Hint = UiText.Get("AuthoringMobileMessageHint"),
            ContentDescription = UiText.Get("AuthoringMessageName"),
            InputType = InputTypes.ClassText | InputTypes.TextFlagMultiLine | InputTypes.TextFlagCapSentences
        };
        if (connection.Provider!=null)
        {
            var line=Row();
            foreach (var command in AgentComposition.Commands)
                line.AddView(TabAction(command,()=> {
                    prompt.Text=AgentComposition.Prefix(command,prompt.Text ?? "");
                    prompt.SetSelection(prompt.Text!.Length);
                    prompt.RequestFocus();
                }));
            var shortcuts=new HorizontalScrollView(this);
            shortcuts.AddView(line);
            composer.AddView(shortcuts);
        }
        prompt.SetMinLines(1);
        prompt.SetMaxLines(3);
        prompt.Gravity = GravityFlags.CenterVertical | GravityFlags.Start;
        var input = Row();
        input.SetGravity(GravityFlags.Bottom);
        var messageField = Column();
        AddEditorField(messageField, prompt, top: 0, bottom: 0);
        prompt.TextSize = 14;
        input.AddView(messageField, new LinearLayout.LayoutParams(0, -2, 1) { MarginEnd = Dp(6) });

        var activity = Column();
        activity.Visibility = ViewStates.Gone;
        var activityText = Label("", 13, color: Muted);
        activityText.AccessibilityLiveRegion = AccessibilityLiveRegion.Polite;
        activity.AddView(activityText);
        activity.AddView(new ProgressBar(this, null, global::Android.Resource.Attribute.ProgressBarStyleHorizontal)
            { Indeterminate = true });
        composer.AddView(activity);
        var cancel = Action(UiText.Get("Cancel"), () => _assistantRequest?.Cancel());
        StyleEditorAction(cancel);
        cancel.Visibility = ViewStates.Gone;
        var send = new Button(this) { Text = UiText.Get("AuthoringSend") };
        send.Click += (_, _) => _ = SendAsync();
        StyleEditorAction(send, gold: true);
        send.Enabled = connection.Provider is not null && !string.IsNullOrWhiteSpace(_editorPrompt);
        prompt.TextChanged += (_, _) =>
        {
            _editorPrompt = prompt.Text ?? "";
            send.Enabled = _editorJob is null && connection.Provider is not null && !string.IsNullOrWhiteSpace(_editorPrompt);
        };
        input.AddView(send);
        input.AddView(cancel);
        composer.AddView(input);
        composer.AddView(Label(UiText.Get("AuthoringMobilePrivacy"), 11, color: Muted),
            new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(4) });
        _assistantActivity = activityText;
        ShowSending(_assistantRequest is not null);
        if (draft.History.Count > 0) ScrollToLatest();

        void AddAttachmentAction(string label, bool images)
        {
            var button = TabAction(UiText.Get(label), () => _ = RunEditorAsync(() => PickEditorAttachmentAsync(images)));
            button.TextSize = 13;
            button.SetPaddingRelative(Dp(6), 0, Dp(6), 0);
            attach.AddView(button, new LinearLayout.LayoutParams(0, -2, 1));
        }

        async Task SendAsync()
        {
            if (_editorJob is not null || _assistantRequest is not null || connection.Provider is not { } provider ||
                string.IsNullOrWhiteSpace(_editorPrompt)) return;
            string message = _editorPrompt;
            using var request = new CancellationTokenSource(TimeSpan.FromMinutes(10));
            _assistantRequest = request;
            HideEditorKeyboard();
            welcome.Visibility = ViewStates.Gone;
            var pendingMessage = AddMessage(true, message);
            ScrollToLatest();
            ShowSending(true);
            string status = "";
            try
            {
                var reply = await draft.SendAsync(provider, message, _editorImages, request.Token, stage =>
                {
                    if (!_destroyed && _editorMode == "assistant" && _assistantActivity is { } current) current.Text = stage;
                }, reviewChanges: true);
                if (ReferenceEquals(_editor, draft) && _editorPrompt == message) _editorPrompt = "";
                status = UiText.Get(reply.Document is null ? "AuthoringAnswerReceived" : "AuthoringProposalReady");
            }
            catch (OperationCanceledException) { status = UiText.Get("AuthoringSendCancelled"); }
            catch (Exception error) when (IsEditorError(error)) { status = error.Message; }
            finally
            {
                _assistantRequest = null;
                if (!_destroyed && _editorVisible && ReferenceEquals(_editor, draft))
                {
                    thread.RemoveView(pendingMessage);
                    if (_editorMode is "assistant" or "proposal")
                    {
                        LeaveEditorPreview();
                        RenderEditor("assistant");
                    }
                    EditorStatus(status);
                }
                OpenQueuedProviderSettings();
            }
        }

        void ShowSending(bool pending)
        {
            if (pending) activityText.Text = UiText.Get("AuthoringWaiting");
            activity.Visibility = pending ? ViewStates.Visible : ViewStates.Gone;
            send.Visibility = pending ? ViewStates.Gone : ViewStates.Visible;
            cancel.Visibility = pending ? ViewStates.Visible : ViewStates.Gone;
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
        var localHint = Label(UiText.Get("AuthoringSecureEndpoint"), 13);
        local.AddView(localHint);
        panel.AddView(local);
        var hosted = Column();
        var key = EditField(hosted, "AuthoringApiKeyLabel", "", secret: true);
        var keyHint = Label("", 13);
        hosted.AddView(keyHint);
        panel.AddView(hosted);
        var model = EditorSelect(panel, "AuthoringModelLabel", [UiText.Get("AuthoringAutomatic")]);
        IReadOnlyList<AuthoringModel> models = [];
        void SetModels(IReadOnlyList<AuthoringModel> available, string? selected)
        {
            models = available;
            SetEditorItems(model, [UiText.Get("AuthoringAutomatic"), .. models.Select(item => item.Label)]);
            model.SetSelection(Array.FindIndex(models.ToArray(), item => item.Id == selected) + 1);
        }
        void ResetModels()
        {
            SetModels([], null);
        }
        var forget = EditorButton("AuthoringForgetKey", async () =>
        {
            await connection.ForgetAsync(options[provider.SelectedItemPosition].Cloud!.Value, _editorJob!.Token);
            ResetModels();
            connectionChanged();
            key.Text = "";
            EditorStatus(UiText.Get("AuthoringDisconnected"));
        });
        hosted.AddView(forget);
        void ConfigureFields()
        {
            var service = options[provider.SelectedItemPosition];
            bool usesKey = service.Cloud is not null;
            local.Visibility = service.EditableEndpoint ? ViewStates.Visible : ViewStates.Gone;
            localHint.Visibility = usesKey ? ViewStates.Gone : ViewStates.Visible;
            endpoint.Text = service == connection.Service ? connection.Endpoint : service.DefaultEndpoint;
            keyHint.Text = service.SessionOnly ? service.Hint : UiText.Get("AuthoringKeyStoreHint");
            forget.Visibility = service.RememberKey ? ViewStates.Visible : ViewStates.Gone;
            hosted.Visibility = usesKey ? ViewStates.Visible : ViewStates.Gone;
            key.Text = "";
            if (service == connection.Service && connection.SelectedModel is { } saved) SetModels([saved], saved.Id);
            else ResetModels();
        }
        provider.ItemSelected += (_, _) => ConfigureFields();
        endpoint.TextChanged += (_, _) =>
        {
            key.Text = "";
            ResetModels();
        };
        key.TextChanged += (_, _) => ResetModels();
        ConfigureFields();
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
            SetModels(models, requested);
            EditorStatus(UiText.Format("AuthoringModelsLoaded", models.Count));
        }
    }

    private async Task OpenEditorFileAsync()
    {
        if (!await CanDiscardEditorAsync("AuthoringOpen")) return;
        if (await PickForEditorAsync("*/*") is not { } uri) return;
        await WithEditorFileAsync(uri, (path, token) => Task.Run(() => _editor!.Open(path), token), Package.MaxArchiveBytes, openingDraft: true);
        _editorSource = uri.ToString()!;
        LeaveEditorPreview();
        _editorPage = null;
        _expandedEditorPage = null;
        _editorBlock = -1;
        _editorInspect = false;
        _editorImages = false;
        _editorPrompt = _editor!.HasHtmlSource ? UiText.Get("AuthoringInitialPrompt") : "";
        RenderEditor("assistant");
        EditorStatus(_editor.HasHtmlSource ? UiText.Format("AuthoringImported", EditorFileName(uri)) : UiText.Get("AuthoringOpened"));
    }

    private async Task<bool> SaveEditorFileAsync()
    {
        _editorCommit?.Invoke();
        var folder = Directory.CreateTempSubdirectory("dinter-output-");
        string path = Path.Combine(folder.FullName, "Dinter.dint");
        try
        {
            var token = _editorJob!.Token;
            await Task.Run(() => _editor!.Save(path), token);
            if (await PickForEditorAsync("application/vnd.dinter.document", save: true) is not { } uri) return false;
            using (Stream destination = ContentResolver!.OpenOutputStream(uri, "wt") ??
                throw new IOException(UiText.Get("FileProviderError")))
            using (Stream source = File.OpenRead(path))
            {
                await source.CopyToAsync(destination, token);
                await destination.FlushAsync(token);
            }
            _editor!.MarkSaved();
            EditorStatus(UiText.Format("AuthoringSaved", EditorFileName(uri)));
            return true;
        }
        finally { folder.Delete(true); }
    }

    private async Task<Uri?> PickForEditorAsync(string mime, bool save = false) =>
        (await PickEditorFilesAsync(mime, save)).FirstOrDefault();

    private Task<Uri[]> PickEditorFilesAsync(string mime, bool save = false, bool multiple = false,
        IReadOnlyList<string>? types = null, string fileName = "Dinter.dint")
    {
        var picker = new Intent(save ? Intent.ActionCreateDocument : Intent.ActionOpenDocument);
        picker.AddCategory(Intent.CategoryOpenable);
        picker.SetType(mime);
        if (save) picker.PutExtra(Intent.ExtraTitle, fileName);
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
            if (openingDraft && !DocumentDelivery.CanOpen(path)) limit = 4L * 1024 * 1024;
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
        _assistantRequest?.Cancel();
        if (!_editorVisible) _active.Scroll = _scroll.ScrollY;
        LeaveEditorPreview();
        _editor!.Dispose();
        _editor = null;
        _editorSource = "";
        _editorVisible = false;
        _editorCommit = null;
        _editorControls.Clear();
        _editorReader = null;
        ResetEditorSelection();
        UnregisterEditorBack();
        BuildShell();
        RenderActive();
    }

    private Task OpenReaderTabAsync(ReaderTab tab)
    {
        _editorCommit?.Invoke();
        LeaveEditorPreview();
        HideEditorKeyboard();
        _editorVisible = false;
        _editorCommit = null;
        _editorControls.Clear();
        _editorNotice = null;
        UnregisterEditorBack();
        _active = tab;
        BuildShell();
        RenderActive();
        return Task.CompletedTask;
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
        catch (Exception error) when (IsEditorError(error))
        { EditorStatus(error.Message); }
        finally
        {
            _editorJob = null;
            _editorPick = null;
            if (!_destroyed) foreach (var view in controls) view.Enabled = true;
            OpenQueuedProviderSettings();
        }
    }

    private static bool IsEditorError(Exception error) => error is IOException or InvalidDataException or InvalidOperationException or
        UnauthorizedAccessException or ArgumentException or System.Net.Http.HttpRequestException or System.Text.Json.JsonException or
        Java.IO.IOException or Java.Lang.SecurityException or KeyNotFoundException;

    private void OpenQueuedProviderSettings()
    {
        if (!_showEditorProviderAfterRequest || _assistantRequest is not null || _editorJob is not null) return;
        _showEditorProviderAfterRequest = false;
        if (!_destroyed && _editorVisible) ShowEditorProviders();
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
        if (_editor?.RecoveryError is { } recovery)
            value += "\n" + UiText.Format("PresentationRecoveryError", recovery);
        if (!_destroyed && (_providerNotice ?? _editorNotice) is { } notice)
        {
            notice.Text = value;
            notice.Visibility = string.IsNullOrEmpty(value) ? ViewStates.Gone : ViewStates.Visible;
        }
        else if (!_destroyed && !string.IsNullOrEmpty(value))
            Toast.MakeText(this, value, ToastLength.Short)?.Show();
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
