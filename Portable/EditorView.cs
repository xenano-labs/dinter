using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Documentos;

namespace Dinter.Portable;

internal sealed class EditorView : UserControl, IDisposable
{
    private static readonly FilePickerFileType DinterFile = new("Dinter")
    {
        Patterns = ["*.dint", "*.dinter"], MimeTypes = ["application/vnd.dinter.document"],
        AppleUniformTypeIdentifiers = ["app.dinter.document"]
    };

    private readonly AuthoringEditorSession _draft = new();
    private readonly AuthoringProviderSession _connection;
    private readonly Func<ReaderView> _reader;
    private readonly Func<string, Task<bool>>? _export;
    private readonly CancellationTokenSource _lifetime = new();
    private CancellationTokenSource? _pending;
    private readonly ContentControl _body = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Stretch };
    private readonly TextBlock _status = Label("");
    private readonly WrapPanel _actions = new();
    private readonly WrapPanel _modes = new();
    private Action? _commit;
    private ReaderView? _preview;
    private string? _pageId;
    private int _blockIndex;
    private string _prompt = "";
    private bool _shareImages;
    private bool _showProviderAfterRequest;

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
        var provider = new Button { Content = UiText.Get("AuthoringChangeProvider"), HorizontalAlignment = HorizontalAlignment.Left };
        provider.Classes.Add("reader");
        provider.Click += (_, _) =>
        {
            if (_pending is not null)
            {
                _showProviderAfterRequest = true;
                _pending.Cancel();
                return;
            }
            ShowProviders();
        };
        _modes.Children.Add(Button("AuthoringContent", () => Show("content")));
        _modes.Children.Add(Button("AuthoringPreview", () => Show("preview")));
        _modes.Children.Add(Button("AuthoringManifest", () => Show("manifest")));
        _modes.Children.Add(Button("AuthoringAssistant", () => Show("assistant")));
        var cancel = Button("Cancel", () => _pending?.Cancel());
        var chrome = new StackPanel
        {
            Margin = new Thickness(12, 8), Spacing = 4,
            Children = { provider, _actions, _modes, _status, cancel }
        };
        cancel.IsVisible = false;
        CancelButton = cancel;
        DockPanel.SetDock(chrome, Dock.Top);
        Content = new DockPanel { Background = Brush.Parse("#F5F6F1"), Children = { chrome, _body } };
        Show("content");
    }

    private Button CancelButton { get; }
    private void ShowProviders()
    {
        try { Show("provider"); }
        catch (Exception error) when (IsEditorError(error)) { _status.Text = error.Message; }
    }

    private void Show(string mode)
    {
        Commit();
        Render(mode);
    }

    private void Render(string mode)
    {
        _commit = null;
        _preview?.Dispose();
        _preview = null;
        if (mode == "preview")
        {
            _preview = _reader();
            _preview.ShowPublication(_draft.Preview());
            _body.Content = _preview;
            return;
        }
        var panel = mode switch
        {
            "manifest" => Manifest(),
            "assistant" => Assistant(),
            "provider" => Providers(),
            _ => EditContent()
        };
        _body.Content = new ScrollViewer
        {
            Content = panel, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
        };
    }

    private StackPanel EditContent()
    {
        var panel = Form();
        var document = _draft.Document;
        var page = document.Pages.FirstOrDefault(item => item.Id == _pageId) ?? document.Pages[0];
        _pageId = page.Id;
        _blockIndex = Math.Clamp(_blockIndex, 0, page.Blocks.Length - 1);
        var title = Field(panel, "AuthoringDocumentTitle", document.Title);
        var pages = Select(panel, "AuthoringSelectedPage", document.Pages.Select(item => item.Title).ToArray(),
            Array.IndexOf(document.Pages, page));
        var pageTitle = Field(panel, "AuthoringPageTitle", page.Title);
        var blocks = Select(panel, "AuthoringSelectedBlock", page.Blocks.Select((item, index) =>
            $"{index + 1}. {item.Title ?? item.Type}").ToArray(), _blockIndex);
        var block = page.Blocks[_blockIndex];
        var text = Field(panel, "AuthoringTextLabel", AuthoringEditorSession.BlockText(block), multiline: true);
        text.IsEnabled = block.Type == "text";
        int index = _blockIndex;
        _commit = () => _draft.UpdateContent(title.Text ?? "", page.Id, pageTitle.Text ?? "", index, text.Text ?? "");
        pages.SelectionChanged += (_, _) => SelectContent(pages, Array.IndexOf(document.Pages, page), () =>
        {
            _pageId = document.Pages[pages.SelectedIndex].Id;
            _blockIndex = 0;
        });
        blocks.SelectionChanged += (_, _) => SelectContent(blocks, index, () => _blockIndex = blocks.SelectedIndex);
        var tools = new WrapPanel();
        tools.Children.Add(Button("AuthoringAddPage", () => { Commit(); _pageId = _draft.AddPage(); _blockIndex = 0; Render("content"); }));
        tools.Children.Add(Button("AuthoringAddText", () => { Commit(); _blockIndex = _draft.AddText(page.Id); Render("content"); }));
        tools.Children.Add(Button("AuthoringInsertImage", async () =>
        {
            Commit();
            if (await PickAsync(false, ["*.png", "*.jpg", "*.jpeg"], "AuthoringSelectImage") is [var file])
            {
                using var image = file;
                var attachment = await ReadAttachmentAsync(file);
                _draft.Attach(attachment);
                _blockIndex = _draft.InsertImage(page.Id, attachment);
                Render("content");
            }
        }));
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
            ? UiText.Format("AuthoringConnected", _connection.Service!.Name, _connection.Model!)
            : UiText.Get("AuthoringConnectBeforeSending")));
        panel.Children.Add(Label(UiText.Get("AuthoringPrivacy")));
        foreach (var message in _draft.History)
            panel.Children.Add(Label(UiText.Get(message.Role == "user" ? "AuthoringYou" : "AuthoringAssistantName") +
                Environment.NewLine + message.Content));
        var prompt = Field(panel, "AuthoringMessageLabel", _prompt, multiline: true);
        prompt.TextChanged += (_, _) => _prompt = prompt.Text ?? "";
        var share = new CheckBox { Content = UiText.Get("AuthoringShareImages"), IsChecked = _shareImages };
        share.IsCheckedChanged += (_, _) => _shareImages = share.IsChecked == true;
        panel.Children.Add(share);
        var tools = new WrapPanel();
        tools.Children.Add(Button("AuthoringAttach", async () =>
            await AttachAsync(await PickAsync(true, null, "AuthoringAttachTitle"), imagesOnly: false)));
        tools.Children.Add(Button("AuthoringAttachImages", async () =>
            await AttachAsync(await PickAsync(true, AuthoringAttachment.ImagePatterns, "AuthoringAttachImages"), imagesOnly: true)));
        var send = Button("AuthoringSend", async () =>
        {
            if (_connection.Provider is not { } provider || string.IsNullOrWhiteSpace(_prompt)) return;
            _pending!.CancelAfter(TimeSpan.FromMinutes(10));
            _status.Text = UiText.Get("AuthoringWaiting");
            var reply = await _draft.SendAsync(provider, _prompt, _shareImages, _pending.Token);
            _prompt = "";
            Render("assistant");
            _status.Text = UiText.Get(reply.Document is null ? "AuthoringAnswerReceived" : "AuthoringDraftReady");
        }, primary: true);
        send.IsEnabled = _connection.Provider is not null;
        tools.Children.Add(send);
        panel.Children.Add(tools);
        foreach (var attachment in _draft.Attachments)
        {
            var row = new WrapPanel { Children = { Label(attachment.Name), Button("AuthoringRemove", () =>
            {
                _draft.Detach(attachment);
                Render("assistant");
            }) } };
            panel.Children.Add(row);
        }
        return panel;
    }

    private StackPanel Providers()
    {
        var panel = Form();
        var options = AuthoringProviderSession.Services;
        int selected = Math.Max(0, Array.IndexOf(options.ToArray(), _connection.Service));
        var provider = Select(panel, "AuthoringProviderLabel", options.Select(item => item.Name).ToArray(), selected);
        var endpointGroup = Form();
        var endpoint = Field(endpointGroup, "AuthoringEndpointLabel", _connection.Endpoint);
        endpointGroup.Children.Add(Label(UiText.Get("AuthoringSecureEndpoint")));
        panel.Children.Add(endpointGroup);
        var keyGroup = Form();
        var key = Field(keyGroup, "AuthoringApiKeyLabel", "");
        key.PasswordChar = '●';
        keyGroup.Children.Add(Label(UiText.Get("AuthoringKeyStoreHint")));
        panel.Children.Add(keyGroup);
        var model = Select(panel, "AuthoringModelLabel", [UiText.Get("AuthoringAutomatic")], 0);
        IReadOnlyList<AuthoringModel> models = [];
        void ResetModels()
        {
            models = [];
            model.ItemsSource = new[] { UiText.Get("AuthoringAutomatic") };
            model.SelectedIndex = 0;
        }
        void Update()
        {
            bool cloud = options[provider.SelectedIndex].Cloud is not null;
            endpointGroup.IsVisible = !cloud;
            keyGroup.IsVisible = cloud;
            key.Text = "";
            ResetModels();
        }
        provider.SelectionChanged += (_, _) => Update();
        endpoint.TextChanged += (_, _) => ResetModels();
        key.TextChanged += (_, _) => ResetModels();
        Update();

        async Task Configure(bool connect)
        {
            string requested = model.SelectedIndex > 0 ? models[model.SelectedIndex - 1].Id : "";
            _pending!.CancelAfter(TimeSpan.FromMinutes(3));
            _status.Text = UiText.Get(connect ? "AuthoringConnecting" : "AuthoringLoadingModels");
            models = await _connection.ConfigureAsync(options[provider.SelectedIndex], endpoint.Text?.Trim() ?? "",
                key.Text?.Trim() ?? "", requested, connect, _pending.Token);
            if (connect)
            {
                key.Text = "";
                Render("assistant");
                _status.Text = UiText.Format("AuthoringConnected", _connection.Service!.Name, _connection.Model!);
                return;
            }
            model.ItemsSource = new[] { UiText.Get("AuthoringAutomatic") }.Concat(models.Select(item => item.Label)).ToArray();
            model.SelectedIndex = Array.FindIndex(models.ToArray(), item => item.Id == requested) + 1;
            _status.Text = UiText.Format("AuthoringModelsLoaded", models.Count);
        }
        var tools = new WrapPanel();
        tools.Children.Add(Button("AuthoringLoadModels", () => Configure(false)));
        tools.Children.Add(Button("AuthoringConnectButton", () => Configure(true), primary: true));
        keyGroup.Children.Add(Button("AuthoringForgetKey", async () =>
        {
            await _connection.ForgetAsync(options[provider.SelectedIndex].Cloud!.Value, _pending!.Token);
            key.Text = "";
            _status.Text = UiText.Get("AuthoringDisconnected");
        }));
        panel.Children.Add(tools);
        return panel;
    }

    private async Task OpenAsync()
    {
        if (HasPendingChanges() && !await ConfirmDiscardAsync("AuthoringOpen")) return;
        if (await PickAsync(false, ["*.dint", "*.dinter", "*.html", "*.htm"], "AuthoringOpen") is not [var file]) return;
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
                        Contract.IsDocumentPath(staged) ? Package.MaxArchiveBytes : 4L * 1024 * 1024, _pending!.Token);
                    await Task.Run(() => _draft.Open(staged), _pending.Token);
                }
                finally { folder.Delete(true); }
            }
        }
        _pageId = null;
        _blockIndex = 0;
        _prompt = _draft.HasHtmlSource ? UiText.Get("AuthoringInitialPrompt") : "";
        Render("content");
        _status.Text = _draft.HasHtmlSource ? UiText.Format("AuthoringImported", sourceName) : UiText.Get("AuthoringOpened");
    }

    private async Task AttachAsync(IEnumerable<IStorageItem> items, bool? imagesOnly = null)
    {
        var files = items.ToArray();
        if (files.Length == 0) return;
        try
        {
            var attachments = new List<AuthoringAttachment>();
            foreach (var item in files)
            {
                if (item is not IStorageFile file)
                    throw new InvalidDataException(UiText.Format("AuthoringUnsupportedAttachment", item.Name));
                attachments.Add(await ReadAttachmentAsync(file, imagesOnly));
            }
            _pending!.Token.ThrowIfCancellationRequested();
            foreach (var attachment in attachments) _draft.Attach(attachment);
            Render("assistant");
        }
        finally { foreach (var file in files) file.Dispose(); }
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

    private void Commit() => _commit?.Invoke();

    private Button Button(string key, Action action) => Button(key, () => { action(); return Task.CompletedTask; });

    private Button Button(string key, Func<Task> action, bool primary = false)
    {
        var button = new Button { Content = UiText.Get(key), Margin = new Thickness(0, 0, 6, 4) };
        button.Classes.Add("reader");
        if (primary) button.Classes.Add("primary");
        button.Click += async (_, _) =>
        {
            if (_pending is not null)
            {
                if (key == "Cancel") _pending.Cancel();
                return;
            }
            await RunAsync(action, button);
        };
        return button;
    }

    private async Task RunAsync(Func<Task> action, Button? button = null)
    {
        using var pending = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _pending = pending;
        try
        {
            if (button is not null) button.IsEnabled = false;
            _actions.IsEnabled = _modes.IsEnabled = _body.IsEnabled = false;
            CancelButton.IsVisible = true;
            await action();
        }
        catch (OperationCanceledException) { _status.Text = UiText.Get("AuthoringSendCancelled"); }
        catch (Exception error) when (IsEditorError(error)) { _status.Text = error.Message; }
        finally
        {
            _pending = null;
            if (button is not null) button.IsEnabled = true;
            _actions.IsEnabled = _modes.IsEnabled = _body.IsEnabled = true;
            CancelButton.IsVisible = false;
            if (_showProviderAfterRequest)
            {
                _showProviderAfterRequest = false;
                if (!_lifetime.IsCancellationRequested) ShowProviders();
            }
        }
    }

    internal static bool IsEditorError(Exception error) => error is IOException or InvalidDataException or InvalidOperationException or
        UnauthorizedAccessException or ArgumentException or System.Net.Http.HttpRequestException or
        System.Text.Json.JsonException or KeyNotFoundException;

    private static StackPanel Form() => new() { Spacing = 8, MaxWidth = 850, Margin = new Thickness(16) };
    private static TextBlock Label(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap };
    private static TextBox Field(Panel panel, string label, string value, bool multiline = false)
    {
        string caption = UiText.Get(label).TrimStart('_');
        panel.Children.Add(Label(caption));
        var box = new TextBox { Text = value, AcceptsReturn = multiline,
            TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap, MinHeight = multiline ? 110 : 36,
            MaxHeight = multiline ? 520 : double.PositiveInfinity };
        AutomationProperties.SetName(box, caption);
        panel.Children.Add(box);
        return box;
    }

    private static ComboBox Select(Panel panel, string label, string[] items, int selected)
    {
        string caption = UiText.Get(label).TrimStart('_');
        panel.Children.Add(Label(caption));
        var box = new ComboBox { ItemsSource = items, SelectedIndex = selected, HorizontalAlignment = HorizontalAlignment.Stretch };
        AutomationProperties.SetName(box, caption);
        panel.Children.Add(box);
        return box;
    }

    public void Dispose()
    {
        _lifetime.Cancel();
        _lifetime.Dispose();
        _preview?.Dispose();
    }

    internal void VerifyEditing(string path)
    {
        Render("content");
        var fields = EditorPanel().Children.OfType<TextBox>().ToArray();
        if (fields.Length != 3) throw new InvalidOperationException("The content editor did not render its fields.");
        fields[0].Text = "Dinter editor verification";
        fields[2].Text = "Edited in the installed application";
        Commit();
        Render("provider");
        var providerSelectors = EditorPanel().Children.OfType<ComboBox>().ToArray();
        if (providerSelectors.Length != 2 || providerSelectors[0].ItemCount != 4 ||
            providerSelectors[1].SelectedIndex != 0)
            throw new InvalidOperationException("The provider and automatic model selectors are missing.");
        Render("preview");
        if (_preview?.Publication?.Definition.Title != "Dinter editor verification")
            throw new InvalidOperationException("The preview did not use the edited publication.");
        _draft.Save(path, replace: true);
        var reopened = Package.Open(path);
        if (reopened.Definition.Title != "Dinter editor verification" ||
            reopened.Definition.Pages[0].Blocks[0].Text != "Edited in the installed application")
            throw new InvalidDataException("The installed editor did not preserve the edits when saving.");
    }

    private StackPanel EditorPanel() => (StackPanel)((ScrollViewer)_body.Content!).Content!;
}
