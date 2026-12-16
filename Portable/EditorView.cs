using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Documentos;
using static Dinter.Portable.EditorControls;

namespace Dinter.Portable;

internal sealed partial class EditorView : UserControl, IDisposable
{
    private static readonly FilePickerFileType DinterFile = new("Dinter")
    {
        Patterns = ["*.dint", "*.dinter"], MimeTypes = ["application/vnd.dinter.document"],
        AppleUniformTypeIdentifiers = ["app.dinter.document"]
    };

    private readonly AuthoringEditorSession _draft = new(recoveryDirectory: AuthoringDraft.DefaultRecoveryDirectory);
    private readonly AuthoringProviderSession _connection;
    private readonly Func<ReaderView> _reader;
    private readonly Func<string, Task<bool>>? _export;
    private readonly CancellationTokenSource _lifetime = new();
    private CancellationTokenSource? _pending;
    private readonly ContentControl _body = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Stretch };
    private readonly ScrollViewer _assistant = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    private readonly Grid _editingArea = new() { ColumnDefinitions = new("*,0") };
    private readonly TextBlock _status = Label("");
    private readonly WrapPanel _actions = new();
    private readonly WrapPanel _modes = new();
    private Action? _commit;
    private ReaderView? _preview;
    private int _previewSize;
    private string? _pageId;
    private int _blockIndex;
    private int _rowIndex;
    private string _prompt = "";
    private bool _shareImages;
    private IAuthoringProvider? _imageProvider;
    private bool _restoringProvider;
    private bool _sending;
    private readonly Button _agentToggle;
    private bool _assistantOpen;
    private Action? _openProviderAfterRequest;
    private string _mode = "content";

    public EditorView(AuthoringProviderSession connection, Func<ReaderView> reader, Func<string, Task<bool>>? export,
        PublishedDocument? publication, Action close)
    {
        _connection = connection;
        _reader = reader;
        _export = export;
        if (publication is not null) _draft.Open(publication);
        _actions.Children.Add(Button("Close", async () =>
        {
            if (HasPendingChanges() && !await ConfirmDiscardAsync("Close")) return;
            close();
        }));
        _actions.Children.Add(Button("AuthoringOpen", OpenAsync));
        _actions.Children.Add(Button("AuthoringSave", SaveAsync, primary: true));
        _actions.Children.Add(Button("PresentationUndo", () => RestoreEdit(_draft.Undo)));
        _actions.Children.Add(Button("PresentationRedo", () => RestoreEdit(_draft.Redo)));
        _actions.Children.Add(Button("PresentationRecover", RecoverAsync));
        _modes.Children.Add(Button("AuthoringDesign", () => Show("content")));
        _modes.Children.Add(Button("AuthoringPreview", () => Show("preview")));
        _modes.Children.Add(Button("AuthoringManifest", () => Show("manifest")));
        _agentToggle=Button("AuthoringAssistant", ToggleAssistant);
        _agentToggle.IsVisible=_connection.Provider!=null;
        _modes.Children.Add(_agentToggle);
        var cancel = Button("Cancel", () => _pending?.Cancel());
        var chrome = new StackPanel
        {
            Margin = new Thickness(12, 8), Spacing = 4,
            Children = { _actions, _modes, _status, cancel }
        };
        cancel.IsVisible = false;
        CancelButton = cancel;
        DockPanel.SetDock(chrome, Dock.Top);
        _editingArea.Children.Add(_body);
        _editingArea.Children.Add(_assistant);
        _editingArea.SizeChanged += (_, _) => LayoutAssistant();
        Content = new DockPanel { Background = Brush.Parse("#F5F6F1"), Children = { chrome, _editingArea } };
        LayoutAssistant();
        Show("content");
        _ = RestoreProviderAsync();
    }

    private Button CancelButton { get; }
    internal void OpenProviderSettingsWhenIdle(Action open)
    {
        if (_pending is null) open();
        else
        {
            _openProviderAfterRequest = open;
            _status.Text = UiText.Get("AuthoringProviderQueued");
        }
    }

    internal void RefreshProvider()
    {
        _agentToggle.IsVisible=_connection.Provider!=null;
        if (!_agentToggle.IsVisible) { _assistantOpen=false; _assistant.Content=null; LayoutAssistant(); }
        if (!ReferenceEquals(_imageProvider, _connection.Provider) || _connection.Provider?.SupportsImageInput != true)
            _shareImages = false;
        _imageProvider = _connection.Provider;
        if (_assistantOpen) _assistant.Content = Assistant();
    }

    private void ToggleAssistant()
    {
        if (_connection.Provider==null) return;
        Commit();
        if (_mode == "proposal") Render("content");
        _assistantOpen = !_assistantOpen;
        LayoutAssistant();
        if (!_assistantOpen) return;
        if (!_sending) _assistant.Content = Assistant();
        _ = RestoreProviderAsync();
    }

    private void LayoutAssistant()
    {
        bool split = _assistantOpen && _editingArea.Bounds.Width >= 860;
        _editingArea.ColumnDefinitions[1].Width = new GridLength(split ? 350 : 0);
        Grid.SetColumn(_assistant, split ? 1 : 0);
        _assistant.IsVisible = _assistantOpen;
        _body.IsVisible = !_assistantOpen || split || _mode == "proposal";
        if (_mode == "proposal" && !split) _assistant.IsVisible = false;
    }

    private async Task RestoreProviderAsync()
    {
        if (_restoringProvider || _connection.Service is null || _connection.Provider is not null) return;
        _restoringProvider = true;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            await _connection.RestoreAsync(timeout.Token);
            if (_connection.Provider is not null && !_lifetime.IsCancellationRequested) RefreshProvider();
        }
        catch (OperationCanceledException) { }
        catch (Exception error) when (IsEditorError(error)) { if (_assistantOpen) _status.Text = error.Message; }
        finally { _restoringProvider = false; }
    }

    private void Show(string mode)
    {
        Commit();
        if (mode != "proposal" && _editingArea.Bounds.Width < 860) _assistantOpen = false;
        Render(mode);
    }

    private void Render(string mode)
    {
        _mode = mode;
        _commit = null;
        _preview?.Dispose();
        _preview = null;
        LayoutAssistant();
        if (mode is "preview" or "proposal")
        {
            _preview = _reader();
            _preview.ShowPublication(mode == "proposal" ? _draft.Proposal!.Preview() : _draft.Preview(), _pageId);
            var preview=_preview;
            var shell=new DockPanel();
            var bar=new WrapPanel();
            DockPanel.SetDock(bar,Dock.Top);
            var choice=Select(bar,"PreviewSize",AuthoringPresentation.PreviewLabels,_previewSize);
            shell.Children.Add(bar);
            var scroll=new ScrollViewer { Content=preview, VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,
                HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch };
            void Resize()
            {
                if(choice.SelectedIndex<0) return;
                _previewSize=choice.SelectedIndex;
                int width=AuthoringPresentation.PreviewWidths[_previewSize];
                preview.Width=width==0 ? double.NaN : width;
                scroll.HorizontalScrollBarVisibility=width==0 ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
            }
            choice.SelectionChanged+=(_,_)=>Resize();
            Resize();
            shell.Children.Add(scroll);
            _body.Content=shell;
            return;
        }
        _body.Content = mode == "manifest" ? DesignerScroll(Manifest()) : DesignWorkspace();
    }

    private StackPanel EditContent()
    {
        var panel = Form();
        var document = _draft.Document;
        var page = document.Pages.FirstOrDefault(item => item.Id == _pageId) ?? document.Pages[0];
        _pageId = page.Id;
        var editable = AuthoringEditorSession.BlocksForEditing(page).ToArray();
        _blockIndex = Math.Clamp(_blockIndex, 0, editable.Length - 1);
        var title = Field(panel, "AuthoringDocumentTitle", document.Title);
        var pages = Select(panel, "AuthoringSelectedPage", document.Pages.Select(item => item.Title).ToArray(),
            Array.IndexOf(document.Pages, page));
        var pageTitle = Field(panel, "AuthoringPageTitle", page.Title);
        var blocks = Select(panel, "AuthoringSelectedBlock", editable.Select((item, index) =>
            $"{index + 1}. {AuthoringEditorSession.BlockCaption(item)}").ToArray(), _blockIndex);
        var block = editable[_blockIndex];
        var text = block.Type == "text" ? Field(panel, "AuthoringTextLabel", AuthoringEditorSession.BlockText(block), multiline: true) : null;
        if (text is not null) AddTextTools(panel, text, page.Id, _blockIndex);
        var blockTitle = block.Type != "text"
            ? Field(panel, "AuthoringTitleLabel", block.Title ?? "") : null;
        var target = block.Type == "link" ? Field(panel, "AuthoringTargetLabel", block.Page ?? block.Url ?? "") : null;
        TextBox[]? cells = null;
        int row = -1;
        if (block.Type is "table" or "chart" && document.Datasets[block.Dataset!] is { Rows.Length: > 0 } data)
        {
            row = _rowIndex = Math.Clamp(_rowIndex, 0, data.Rows.Length - 1);
            var rows = Select(panel, "AuthoringSelectTableRow", Enumerable.Range(0, data.Rows.Length)
                .Select(index => AuthoringTable.RowLabel(index, data)).ToArray(), row);
            rows.SelectionChanged += (_, _) => SelectContent(rows, row, () => _rowIndex = rows.SelectedIndex);
            cells = data.Fields.Select((field, index) =>
            {
                var cell = new TextBox { Text = AuthoringTable.Value(data, row, index), TextWrapping = TextWrapping.Wrap };
                panel.Children.Add(Label(field.Label));
                panel.Children.Add(cell);
                return cell;
            }).ToArray();
        }
        int index = _blockIndex;
        _commit = () => _draft.UpdateContent(title.Text ?? "", page.Id, pageTitle.Text ?? "", index, text?.Text ?? "",
            blockTitle?.Text?.Trim(), target?.Text?.Trim(), row, cells?.Select(cell => cell.Text ?? "").ToArray());
        pages.SelectionChanged += (_, _) => SelectContent(pages, Array.IndexOf(document.Pages, page), () =>
        {
            _pageId = document.Pages[pages.SelectedIndex].Id;
            _blockIndex = _rowIndex = 0;
        });
        blocks.SelectionChanged += (_, _) => SelectContent(blocks, index, () => { _blockIndex = blocks.SelectedIndex; _rowIndex = 0; });
        var tools = new WrapPanel();
        AddPresentationTools(tools, page, block, index, row);
        if (block.Type == "table") tools.Children.Add(Button("AuthoringTableAvailableWidth", () =>
        {
            Commit();
            _draft.ResetTableWidth(page.Id, index);
            Render("content");
        }));
        tools.Children.Add(Button("AuthoringDeleteBlock", () => { Commit(); _draft.RemoveBlock(page.Id, index); Render("content"); }));
        panel.Children.Add(tools);
        return panel;
    }

    private void SelectContent(ComboBox picker, int previous, Action select)
    {
        if (picker.SelectedIndex < 0 || picker.SelectedIndex == previous) return;
        try { Commit(); select(); Render("content"); }
        catch (Exception error) when (IsEditorError(error))
        {
            _status.Text = error.Message;
            picker.SelectedIndex = previous;
        }
    }

    private StackPanel Manifest()
    {
        var panel = Form();
        string original = AuthoringDraft.Manifest(_draft.Document);
        var manifest = Field(panel, "AuthoringManifest", original, multiline: true);
        manifest.FontFamily = new FontFamily("monospace");
        manifest.MinHeight = 340;
        _commit = () => { if (manifest.Text != original) _draft.Apply(manifest.Text ?? ""); };
        panel.Children.Add(Button("AuthoringApplyManifest", () =>
        {
            Commit();
            Render("manifest");
            _status.Text = UiText.Get("AuthoringAppliedManifest");
        }));
        return panel;
    }

    private StackPanel Assistant()
    {
        var panel = Form();
        panel.Background = Brushes.Transparent;
        DragDrop.SetAllowDrop(panel, true);
        DragDrop.AddDragOverHandler(panel, (_, e) =>
        {
            e.DragEffects = _pending is null && e.DataTransfer.Formats.Contains(DataFormat.File)
                ? e.DragEffects & DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        });
        DragDrop.AddDropHandler(panel, async (_, e) =>
        {
            if (_pending is not null || e.DataTransfer.TryGetFiles() is not { Length: > 0 } items) return;
            e.Handled = true;
            e.DragEffects &= DragDropEffects.Copy;
            await RunAsync(() => AttachAsync(items));
        });
        panel.Children.Add(Label(_connection.Provider is not null
            ? UiText.Format("AuthoringConnected", _connection.Service!.DisplayName(_connection.Endpoint), _connection.Model!)
            : UiText.Get("AuthoringConnectBeforeSending")));
        panel.Children.Add(Label(UiText.Get("AuthoringPrivacy")));
        foreach (var message in _draft.History)
            panel.Children.Add(Label(UiText.Get(message.Role == "user" ? "AuthoringYou" : "AuthoringAssistantName") +
                Environment.NewLine + message.Content));
        if (_draft.Proposal is not null)
        {
            var proposal = new WrapPanel();
            proposal.Children.Add(Button("AuthoringProposalPreview", () => Show("proposal")));
            proposal.Children.Add(Button("AuthoringProposalApply", () =>
            {
                Commit();
                _draft.ApplyProposal();
                Render("content");
                RefreshProvider();
                _status.Text = UiText.Get("AuthoringDraftReady");
            }, primary: true));
            proposal.Children.Add(Button("AuthoringProposalDiscard", () =>
            {
                _draft.DiscardProposal();
                if (_mode == "proposal") Render("content");
                RefreshProvider();
            }));
            panel.Children.Add(proposal);
        }
        var shortcuts=new WrapPanel();
        panel.Children.Add(shortcuts);
        var prompt = Field(panel, "AuthoringMessageLabel", _prompt, multiline: true);
        if (_connection.Provider!=null) foreach (var command in AgentComposition.Commands)
        {
            var button=new Button { Content=command,Margin=new Thickness(2) };
            button.Click+=(_,_)=> {
                prompt.Text=AgentComposition.Prefix(command,prompt.Text ?? "");
                prompt.CaretIndex=prompt.Text.Length;
                prompt.Focus();
            };
            shortcuts.Children.Add(button);
        }
        prompt.TextChanged += (_, _) => _prompt = prompt.Text ?? "";
        bool attachedImages = _draft.Attachments.Any(attachment => attachment.IsImage);
        bool supportsImages = _connection.Provider?.SupportsImageInput == true;
        if (!attachedImages || !supportsImages) _shareImages = false;
        if (attachedImages && supportsImages)
        {
            var share = new CheckBox { Content = UiText.Get("AuthoringShareImages"), IsChecked = _shareImages };
            share.IsCheckedChanged += (_, _) => _shareImages = share.IsChecked == true;
            panel.Children.Add(share);
        }
        else if (attachedImages) panel.Children.Add(Label(UiText.Get("AuthoringImagesLocalOnly")));
        var tools = new WrapPanel();
        tools.Children.Add(Button("AuthoringAttach", async () =>
            await AttachAsync(await PickAttachmentsAsync(true, images: false, "AuthoringAttachTitle"), imagesOnly: false)));
        tools.Children.Add(Button("AuthoringAttachImages", async () =>
            await AttachAsync(await PickAttachmentsAsync(true, images: true, "AuthoringAttachImages"), imagesOnly: true)));
        var activity = new StackPanel { IsVisible = false, Spacing = 5 };
        var activityText = Label("");
        activity.Children.Add(activityText);
        activity.Children.Add(new ProgressBar { IsIndeterminate = true });
        panel.Children.Add(activity);
        var send = Button("AuthoringSend", async () =>
        {
            if (_connection.Provider is not { } provider || string.IsNullOrWhiteSpace(_prompt)) return;
            Commit();
            _pending!.CancelAfter(TimeSpan.FromMinutes(10));
            activity.IsVisible = true;
            try
            {
                var reply = await _draft.SendAsync(provider, _prompt, _shareImages, _pending.Token, stage => activityText.Text = stage,
                    reviewChanges: true);
                _prompt = "";
                if (_mode == "proposal" && reply.Document is not null) Render("content");
                RefreshProvider();
                _status.Text = UiText.Get(reply.Document is null ? "AuthoringAnswerReceived" : "AuthoringProposalReady");
            }
            finally { activity.IsVisible = false; }
        }, primary: true, keepEditing: true);
        send.IsEnabled = _connection.Provider is not null;
        tools.Children.Add(send);
        panel.Children.Add(tools);
        foreach (var attachment in _draft.Attachments)
        {
            var row = new WrapPanel { Children = { Label(attachment.Name), Button("AuthoringRemove", () =>
            {
                _draft.Detach(attachment);
                RefreshProvider();
            }) } };
            panel.Children.Add(row);
        }
        return panel;
    }

    private async Task OpenAsync()
    {
        if (HasPendingChanges() && !await ConfirmDiscardAsync("AuthoringOpen")) return;
        if (await PickAsync(false, ["*.dint", "*.dinter", "*.zip", "*.html", "*.htm"], "AuthoringOpen") is not [var file]) return;
        string sourceName = file.Name;
        using (file)
        {
            if (!OperatingSystem.IsIOS() && file.TryGetLocalPath() is { } path)
                await Task.Run(() => _draft.Open(path), _pending!.Token);
            else
            {
                var folder = Directory.CreateTempSubdirectory("dinter-open-");
                try
                {
                    string staged = Path.Combine(folder.FullName, AuthoringFile.AttachmentName(file.Name));
                    await using var stream = await file.OpenReadAsync();
                    await AuthoringFile.StageAsync(stream, staged,
                        DocumentDelivery.CanOpen(staged) ? Package.MaxArchiveBytes : 4L * 1024 * 1024, _pending!.Token);
                    await Task.Run(() => _draft.Open(staged), _pending.Token);
                }
                finally { folder.Delete(true); }
            }
        }
        _pageId = null;
        _blockIndex = 0;
        _shareImages = false;
        _prompt = _draft.HasHtmlSource ? UiText.Get("AuthoringInitialPrompt") : "";
        Render("content");
        RefreshProvider();
        _status.Text = _draft.HasHtmlSource ? UiText.Format("AuthoringImported", sourceName) : UiText.Get("AuthoringOpened");
    }

    private async Task AttachAsync(IEnumerable<IStorageItem> items, bool? imagesOnly = null)
    {
        var files = items.ToArray();
        if (files.Length == 0) return;
        try
        {
            _status.Text = UiText.Get("AuthoringReadingAttachments");
            _status.Text = await _draft.AttachFilesAsync(files, item => item is IStorageFile file
                ? ReadAttachmentAsync(file, imagesOnly)
                : throw new InvalidDataException(UiText.Format("AuthoringUnsupportedAttachment", item.Name)), _pending!.Token);
        }
        finally
        {
            foreach (var file in files) file.Dispose();
            if (!_lifetime.IsCancellationRequested) RefreshProvider();
        }
    }

    private async Task<AuthoringAttachment> ReadAttachmentAsync(IStorageFile file, bool? imagesOnly = null)
    {
        var folder = Directory.CreateTempSubdirectory("dinter-open-");
        try
        {
            string path = Path.Combine(folder.FullName, AuthoringFile.AttachmentName(file.Name));
            await using var stream = await file.OpenReadAsync();
            var token = _pending!.Token;
            await AuthoringFile.StageAsync(stream, path, AuthoringAttachment.MaxFileBytes, token);
            return await Task.Run(() => AuthoringAttachment.Read(path, token, imagesOnly), token);
        }
        finally { folder.Delete(true); }
    }

    private async Task SaveAsync()
    {
        Commit();
        var folder = Directory.CreateTempSubdirectory("dinter-save-");
        string path = Path.Combine(folder.FullName, "Dinter.dint");
        try
        {
            await Task.Run(() => _draft.Save(path), _pending!.Token);
            var picker = TopLevel.GetTopLevel(this)?.StorageProvider;
            string name;
            if (_export is not null)
            {
                if (!await _export(path)) return;
                name = Path.GetFileName(path);
            }
            else if (picker is { CanSave: true })
            {
                using var file = await picker.SaveFilePickerAsync(new FilePickerSaveOptions
                {
                    Title = UiText.Get("AuthoringSaveTitle"), SuggestedFileName = "Dinter.dint", DefaultExtension = "dint",
                    FileTypeChoices = [DinterFile], ShowOverwritePrompt = true
                });
                if (file is null) return;
                name = file.Name;
                if (file.TryGetLocalPath() is { } destination)
                    await Task.Run(() => _draft.Save(destination, replace: true), _pending.Token);
                else
                {
                    await using Stream output = await file.OpenWriteAsync();
                    if (output.CanSeek) output.SetLength(0);
                    await using var input = File.OpenRead(path);
                    await input.CopyToAsync(output, _pending.Token);
                    await output.FlushAsync(_pending.Token);
                }
            }
            else throw new IOException(UiText.Get("AuthoringSaveTitle"));
            _draft.MarkSaved();
            _status.Text = UiText.Format("AuthoringSaved", name);
        }
        finally { folder.Delete(true); }
    }

    private bool HasPendingChanges()
    {
        try { Commit(); }
        catch (Exception error) when (IsEditorError(error)) { return true; }
        return _draft.IsDirty || _draft.Attachments.Count > 0;
    }

    private async Task<bool> ConfirmDiscardAsync(string action)
    {
        object? previous = _body.Content;
        var decision = new TaskCompletionSource<bool>();
        var panel = Form();
        panel.Children.Add(Label(UiText.Get("AuthoringDiscard")));
        foreach (var (label, discard) in new[] { (action, true), ("Cancel", false) })
        {
            var button = new Button { Content = UiText.Get(label) };
            button.Classes.Add("reader");
            button.Click += (_, _) => decision.TrySetResult(discard);
            panel.Children.Add(button);
        }
        using var cancel = _pending!.Token.Register(() => decision.TrySetResult(false));
        _body.Content = panel;
        _body.IsEnabled = true;
        try { return await decision.Task; }
        finally { _body.IsEnabled = false; _body.Content = previous; }
    }

    private async Task<IReadOnlyList<IStorageFile>> PickAsync(bool multiple, IReadOnlyList<string>? patterns, string title)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { CanOpen: true } picker) return [];
        var type = new FilePickerFileType(UiText.Get("AuthoringSupportedFiles")) { Patterns = patterns };
        return await picker.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = multiple, Title = UiText.Get(title),
            FileTypeFilter = patterns is null ? [FilePickerFileTypes.All] : [type, FilePickerFileTypes.All]
        });
    }

    private async Task<IReadOnlyList<IStorageFile>> PickAttachmentsAsync(bool multiple, bool images, string title)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { CanOpen: true } picker) return [];
        var type = images ? new FilePickerFileType(UiText.Get("AuthoringImageFiles"))
        {
            Patterns = AuthoringAttachment.ImagePatterns, MimeTypes = AuthoringAttachment.ImageMimeTypes,
            AppleUniformTypeIdentifiers = ["public.png", "public.jpeg"]
        } : new FilePickerFileType(UiText.Get("AuthoringSupportedFiles"))
        {
            Patterns = AuthoringAttachment.DocumentPatterns, MimeTypes = AuthoringAttachment.DocumentMimeTypes,
            AppleUniformTypeIdentifiers = ["com.adobe.pdf", "public.text", "public.html", "public.json", "public.xml",
                "org.openxmlformats.wordprocessingml.document", "org.openxmlformats.spreadsheetml.sheet",
                "org.openxmlformats.presentationml.presentation", "com.microsoft.excel.xls",
                "com.microsoft.waveform-audio", "public.mpeg-4"]
        };
        return await picker.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = multiple, Title = UiText.Get(title), FileTypeFilter = [type]
        });
    }

    private void Commit() => _commit?.Invoke();

    private Button Button(string key, Action action, bool primary = false) =>
        Button(key, () => { action(); return Task.CompletedTask; }, primary, allowWhileSending: true);

    private Button Button(string key, Func<Task> action, bool primary = false, bool keepEditing = false, bool allowWhileSending = false)
    {
        var button = new Button { Content = UiText.Get(key), Margin = new Thickness(0, 0, 6, 4) };
        button.Classes.Add("reader");
        if (primary) button.Classes.Add("primary");
        button.Click += async (_, _) =>
        {
            if (_pending is not null)
            {
                if (key == "Cancel") _pending.Cancel();
                else if (_sending && allowWhileSending)
                {
                    try { await action(); }
                    catch (Exception error) when (IsEditorError(error)) { _status.Text = error.Message; }
                }
                return;
            }
            await RunAsync(action, button, keepEditing);
        };
        return button;
    }

    private async Task RunAsync(Func<Task> action, Button? button = null, bool keepEditing = false)
    {
        using var pending = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _pending = pending;
        _sending = keepEditing;
        try
        {
            if (button is not null) button.IsEnabled = false;
            _actions.IsEnabled = _assistant.IsEnabled = false;
            _modes.IsEnabled = _body.IsEnabled = keepEditing;
            CancelButton.IsVisible = true;
            await action();
        }
        catch (OperationCanceledException) { _status.Text = UiText.Get("AuthoringSendCancelled"); }
        catch (Exception error) when (IsEditorError(error)) { _status.Text = error.Message; }
        finally
        {
            _pending = null;
            _sending = false;
            if (button is not null) button.IsEnabled = true;
            _actions.IsEnabled = _modes.IsEnabled = _body.IsEnabled = _assistant.IsEnabled = true;
            CancelButton.IsVisible = false;
            var open = _openProviderAfterRequest;
            _openProviderAfterRequest = null;
            if (!_lifetime.IsCancellationRequested) open?.Invoke();
        }
    }

    internal static bool IsEditorError(Exception error) => error is IOException or InvalidDataException or InvalidOperationException or
        UnauthorizedAccessException or ArgumentException or System.Net.Http.HttpRequestException or
        System.Text.Json.JsonException or KeyNotFoundException;

    public void Dispose()
    {
        _lifetime.Cancel();
        _lifetime.Dispose();
        _preview?.Dispose();
        _draft.Dispose();
    }

    internal void VerifyEditing(string path)
    {
        _draft.SetRecoveryDirectory(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, "test-recovery"));
        Render("content");
        if (_connection.Provider==null)
        {
            ToggleAssistant();
            if (_agentToggle.IsVisible || _assistant.IsVisible)
                throw new InvalidOperationException("The offline editor offered an unavailable assistant.");
        }
        // Exercise adaptive panel geometry with an inert placeholder, without starting an agent.
        _assistantOpen=true;
        LayoutAssistant();
        _editingArea.Measure(new Size(1000, 600));
        _editingArea.Arrange(new Rect(0, 0, 1000, 600));
        LayoutAssistant();
        if (!_body.IsVisible || !_assistant.IsVisible || Grid.GetColumn(_assistant) != 1)
            throw new InvalidOperationException("The editor and assistant did not render together at desktop width.");
        _editingArea.Measure(new Size(550, 600));
        _editingArea.Arrange(new Rect(0, 0, 550, 600));
        LayoutAssistant();
        if (_body.IsVisible || !_assistant.IsVisible || Grid.GetColumn(_assistant) != 0)
            throw new InvalidOperationException("The assistant did not switch to a single pane at narrow width.");
        _assistantOpen=false;
        LayoutAssistant();
        var fields = EditorPanel().Children.OfType<TextBox>().ToArray();
        if (fields.Length != 3) throw new InvalidOperationException("The content editor did not render its fields.");
        fields[0].Text = "Dinter editor verification";
        fields[2].Text = "Edited in the installed application";
        Commit();
        Render("preview");
        if (_preview?.Publication?.Definition.Title != "Dinter editor verification")
            throw new InvalidOperationException("The preview did not use the edited publication.");
        _draft.Save(path, replace: true);
        var reopened = Package.Open(path);
        if (reopened.Definition.Title != "Dinter editor verification" ||
            reopened.Definition.Pages[0].Blocks[0].Text != "Edited in the installed application")
            throw new InvalidDataException("The installed editor did not preserve the edits when saving.");

        string page = reopened.Definition.Pages[0].Id;
        _draft.Edit(document => AuthoringPresentation.Format(document, page, 0, 0, 6, "bold"));
        _draft.Edit(document => AuthoringPresentation.Format(document, page, 0, 0, 6, "link", page));
        _draft.Edit(document => document with { Theme = new(Text: new(Foreground: "#FFFFFF", Background: "#17352E")) });
        _draft.Edit(document => AuthoringPresentation.AddDataBlock(document, page, -1, chart: true));
        string dataset = _draft.Document.Datasets.Keys.Single();
        _draft.Edit(document => AuthoringPresentation.ChangeRow(document, dataset, 0, add: true));
        _draft.Edit(document => AuthoringTable.Edit(document, dataset, 0, ["Estación", "-12"]));
        Render("preview");
        if (_preview?.GetLogicalDescendants().OfType<TextBlock>().Any(label => label.Text == "Estación · -12") != true)
            throw new InvalidDataException("The shared editor preview did not render the signed chart value.");
        var link = _preview.GetLogicalDescendants().OfType<TextBlock>()
            .SelectMany(label => label.Inlines?.OfType<InlineUIContainer>() ?? []).Single();
        if (link.Child is not Button { Content: TextBlock { Foreground: ISolidColorBrush foreground } } ||
            foreground.Color != Colors.White)
            throw new InvalidDataException("The inline link did not keep the document's light foreground.");
        string v3Path = Path.ChangeExtension(path, ".v3.dint");
        _draft.Save(v3Path, replace: true);
        _draft.MarkSaved();
        if (Package.Open(v3Path).Definition is not { Version: Contract.LiveVersion } verified ||
            verified.Pages[0].Blocks[0].Spans?[0].Bold != true)
            throw new InvalidDataException("The shared editor did not reopen the v3 draft with the applied formatting.");
        Render("content");
        UseDesignerToolAsync("section", page, -1, false).GetAwaiter().GetResult();
        UseDesignerToolAsync("group", page, _blockIndex, false).GetAwaiter().GetResult();
        UseDesignerToolAsync("selector", page, _blockIndex, false).GetAwaiter().GetResult();
        if (_draft.Document.Pages[0].Blocks[^1] is not { Blocks: [{ Blocks: [{ Type: "selector" }] }] } ||
            _body.GetLogicalDescendants().OfType<ComboBox>().All(picker => picker.SelectedItem as string != UiText.Get("AuthoringOptionAll")))
            throw new InvalidDataException("The installed designer did not render the selector inside its nested container.");
    }

    private StackPanel EditorPanel() => _designProperties ?? throw new InvalidOperationException("The designer properties are unavailable.");
}
