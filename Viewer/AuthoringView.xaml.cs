using System.ComponentModel;
using System.Data;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace Documentos.Viewer;

public partial class AuthoringView : UserControl, IDisposable
{
    private sealed record Node(int Page, int[] Path);
    private readonly AuthoringDraft _draft = AuthoringDraft.CreateBlank();
    private readonly List<AuthoringMessage> _history = [];
    private readonly AuthoringConnection _authoring;
    private IAuthoringProvider? _provider;
    private IAuthoringProvider? _runningProvider;
    private AuthoringProposal? _proposal;
    private bool _previewingProposal;
    private string _conversation = Guid.NewGuid().ToString("N");
    private CancellationTokenSource? _request;
    private DocumentView? _preview;
    private TreeViewItem? _selected;
    private string _manifest = "", _title = "", _text = "", _target = "";
    private string? _draftPath;
    private bool _updating, _busy, _dirty, _authored;
    private bool _loadingTable;
    private bool _editingCanvasText;
    private string? _tableDataset;
    private int _tableRow = -1;
    private DataTable? _tableData;

    internal AuthoringView(string? path, AuthoringConnection connection)
    {
        _authoring = connection;
        InitializeComponent();
        CanvasText.TextChanged += (_, _) => UpdateFormatAvailability();
        CanvasText.SelectionChanged += (_, _) => UpdateFormatAvailability();
        InitialFields.Content = null;
        InitialSelection.Content = null;
        Attachments.SelectionChanged += (_, _) => RefreshAttachedImageTool();
        _draft.EnableRecovery(AuthoringDraft.DefaultRecoveryDirectory);
        foreach (var command in AgentComposition.Commands)
        {
            var shortcut = new Button { Content=command, Padding=new Thickness(5,3,5,3), Margin=new Thickness(0,0,4,4) };
            shortcut.Click += (_,_) => {
                if (_authoring.Provider==null) return;
                Prompt.Text=AgentComposition.Prefix(command,Prompt.Text);
                Prompt.Focus();
                Prompt.CaretIndex=Prompt.Text.Length;
            };
            AgentCommands.Children.Add(shortcut);
        }
        _authoring.Changed += ConnectionChanged;
        ConnectionChanged(this, EventArgs.Empty);
        Refresh(new(0, []));
        if (path is not null) Run(() => Open(path));
        if (_authoring.Choice!=null && _authoring.Provider==null) _=RestoreProviderAsync();
    }

    internal async Task RestoreProviderAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        try { await _authoring.RestoreAsync(timeout.Token); }
        catch (OperationCanceledException) { }
        catch (Exception error) when (IsEditorError(error)) { ProviderLabel.ToolTip = error.Message; }
    }

    private async void Assistant_Click(object sender, RoutedEventArgs e)
    {
        if (_previewingProposal && AssistantButton.IsChecked == true)
        {
            _previewingProposal = false;
            Modes.SelectedItem = ContentMode;
        }
        LayoutAssistant();
        if (AssistantButton.IsChecked == true) await RestoreProviderAsync();
    }

    private void EditingArea_SizeChanged(object sender, SizeChangedEventArgs e) => LayoutAssistant();

    private void LayoutAssistant()
    {
        if (Modes is null || AssistantPanel is null) return;
        bool show = _authoring.Provider!=null && AssistantButton.IsChecked == true;
        bool split = show && EditingArea.ActualWidth >= 860;
        AssistantColumn.Width = new GridLength(split ? Math.Clamp(EditingArea.ActualWidth * .25, 260, 340) : 0);
        SplitterColumn.Width = new GridLength(split ? 6 : 0);
        AssistantPanel.SetValue(Grid.ColumnProperty, split ? 0 : 2);
        AssistantPanel.Visibility = show && (split || !_previewingProposal) ? Visibility.Visible : Visibility.Collapsed;
        AssistantSplitter.Visibility = split ? Visibility.Visible : Visibility.Collapsed;
        Modes.Visibility = !show || split || _previewingProposal ? Visibility.Visible : Visibility.Collapsed;
    }

    private Node? Selection => _selected?.Tag as Node;
    private bool Pending => ManifestText.Text != _manifest || ItemTitle.Text != _title ||
        (_editingCanvasText ? CanvasText.IsEdited : ItemText.Text != _text) ||
        LinkTarget.Text != _target || TableChanged || AttributeChanges;

    private bool TableChanged => _tableData?.Rows.Cast<DataRow>().Any(row => row.RowState == DataRowState.Modified) == true;

    public void Dispose()
    {
        _authoring.Changed -= ConnectionChanged;
        _request?.Cancel();
        _preview?.Dispose();
        _canvasRenderer?.Dispose();
        _draft.Dispose();
    }

    internal bool ConfirmDiscard(Window? owner) => !(_dirty || Pending) ||
        MessageBox.Show(owner, UiText.Get("AuthoringDiscard"), UiText.Get("EditorTitle"),
            MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    private void Open_Click(object sender, RoutedEventArgs e) => PickDraft();

    internal void PickDraft()
    {
        if (_busy || !ConfirmDiscard(Window.GetWindow(this))) return;
        var picker = DocumentView.CreateOpenDialog();
        if (picker.ShowDialog(Window.GetWindow(this)) == true) Run(() => Open(picker.FileName));
    }

    internal void Open(string path)
    {
        _draft.Open(path);
        SetProposal(null);
        _draftPath = Contract.IsDocumentPath(path) ? path : null;
        _conversation = Guid.NewGuid().ToString("N");
        _history.Clear();
        ChatMessages.Children.Clear();
        _dirty = _draftPath is null;
        _authored = false;
        _updating = true;
        Modes.SelectedItem = ContentMode;
        _updating = false;
        Refresh(null);
        SetStatus(_draft.Source is null ? UiText.Get("AuthoringOpened") : UiText.Format("AuthoringImported", _draft.Source.Name));
        Prompt.Text = _draft.Source is null ? "" : UiText.Get("AuthoringInitialPrompt");
    }

    private void Save_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        CommitEdits();
        if (_draft.Definition is not { } document) return;
        string name = new string(document.Title.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '-' : c).ToArray());
        var picker = new SaveFileDialog
        {
            Title = UiText.Get("AuthoringSaveTitle"),
            FileName = _draftPath is not null ? Path.GetFileNameWithoutExtension(_draftPath) : name[..Math.Min(name.Length, 120)].Trim(),
            InitialDirectory = _draftPath is null ? null : Path.GetDirectoryName(_draftPath),
            Filter = "Documento Dinter (*.dint)|*.dint",
            DefaultExt = ".dint",
            AddExtension = true,
            OverwritePrompt = false
        };
        var owner = Window.GetWindow(this);
        if (picker.ShowDialog(owner) != true) return;
        bool replace = File.Exists(picker.FileName);
        if (replace && MessageBox.Show(owner, UiText.Get("AuthoringReplace"), UiText.Get("AuthoringSaveTitle"),
            MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        SaveTo(picker.FileName, replace);
    });

    internal void SaveTo(string path, bool replace = false)
    {
        CommitEdits();
        _draft.Save(path, replace);
        _draft.ClearRecovery();
        _draftPath = path;
        _dirty = false;
        SetStatus(UiText.Format("AuthoringSaved", Path.GetFileName(path)) + " · " +
            UiText.Format("AuthoringSavedSize", MiB(new FileInfo(path).Length)));
    }

    private void ConnectionChanged(object? sender, EventArgs e)
    {
        ShareImages.IsChecked = false;
        AssistantButton.Visibility=AgentCommands.Visibility=_authoring.Provider==null ? Visibility.Collapsed : Visibility.Visible;
        if (_authoring.Provider==null) AssistantButton.IsChecked=false;
        LayoutAssistant();
        ProviderLabel.Text = _authoring.Choice is { } choice && _authoring.Provider is not null
            ? UiText.Format("AuthoringConnected", choice.Name, choice.Model) : UiText.Get("AuthoringDisconnected");
        SetBusy(_busy);
    }

    private IAuthoringProvider ProviderForTurn()
    {
        var provider = _authoring.Provider
            ?? throw new InvalidDataException(UiText.Get("AuthoringConnectBeforeSending"));
        if (!ReferenceEquals(_provider, provider))
        {
            _provider = provider;
            _history.Clear();
            _conversation = Guid.NewGuid().ToString("N");
        }
        return provider;
    }

    private async void Send_Click(object sender, RoutedEventArgs e) => await SendAsync();
    private void Cancel_Click(object sender, RoutedEventArgs e) => _request?.Cancel();

    private async void Prompt_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || !Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) return;
        e.Handled = true;
        await SendAsync();
    }

    internal Task? PendingResponse { get; private set; }

    internal Task SendAsync()
    {
        string message = AuthoringEditorSession.NormalizePrompt(Prompt.Text);
        if (_busy || message.Length == 0) return Task.CompletedTask;
        return PendingResponse = RequestResponseAsync(message);
    }

    private async Task RequestResponseAsync(string message)
    {
        Border? pendingMessage = null;
        try
        {
            if (message.Length > 20_000) throw new InvalidDataException(UiText.Get("AuthoringQueryLimit"));
            CommitEdits();
            var provider = ProviderForTurn();
            bool shareImages = ShareImages.IsChecked == true && provider.SupportsImageInput;
            using var snapshot = _draft.SnapshotForAssistant();
            var baseline = snapshot.Definition;
            var selection = Selection;
            _request = new CancellationTokenSource(TimeSpan.FromMinutes(10));
            var token = _request.Token;
            _runningProvider = provider;
            SetBusy(true);
            pendingMessage = AddMessage(UiText.Get("AuthoringYou"), message);
            ShowChatActivity("AuthoringPreparingRequest");
            var (context, images) = await Task.Run(() =>
            {
                var payload = snapshot.BuildContext(shareImages, out var attachments, request: message);
                if (baseline is not null && selection is { Page: >= 0 })
                {
                    var fields = payload.EnumerateObject().ToDictionary(item => item.Name, item => item.Value, StringComparer.Ordinal);
                    fields.Add("selection", JsonSerializer.SerializeToElement(new
                    {
                        page = baseline.Pages[selection.Page].Id,
                        blockPath = selection.Path.Length == 0 ? null : selection.Path
                    }));
                    payload = JsonSerializer.SerializeToElement(fields);
                }
                return (payload, attachments);
            }, token);
            bool initialImport = !_authored && message == UiText.Get("AuthoringInitialPrompt");
            var turn = new AuthoringTurn(message, context, images, _conversation, _history.TakeLast(12).ToArray(),
                initialImport || AuthoringGeneration.WantsDocument(message));
            var reply = await AuthoringGeneration.GenerateAsync(provider, turn, token, SetChatActivity);
            token.ThrowIfCancellationRequested();
            ShowChatActivity("AuthoringCheckingReply");
            reply = await Task.Run(() => snapshot.ApplyProviderReply(reply, turn, initialImport, token), token);
            token.ThrowIfCancellationRequested();
            if (reply.Document is { } document) SetProposal(new(_draft, baseline, document));
            _history.Add(new("user", message));
            _history.Add(new("assistant", reply.Message.Length <= 2000 ? reply.Message : reply.Message[..2000]));
            Prompt.Clear();
            AddMessage(UiText.Get("AuthoringAssistantName"), reply.Message);
            pendingMessage = null;
            SetStatus(UiText.Get(reply.Document is null ? "AuthoringAnswerReceived" : "AuthoringProposalReady"));
        }
        catch (OperationCanceledException) { SetStatus(UiText.Get("AuthoringSendCancelled")); }
        catch (HttpRequestException) when (_request?.IsCancellationRequested == true)
        {
            SetStatus(UiText.Get("AuthoringSendCancelled"));
        }
        catch (HttpRequestException error) when (_runningProvider is { } failedProvider && _request?.IsCancellationRequested != true &&
            error.StatusCode is null or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            _authoring.Invalidate(failedProvider);
            SetStatus(UiText.Format("AuthoringReconnect", error.Message), error: true);
        }
        catch (Exception error) when (IsEditorError(error)) { SetStatus(error.Message, error: true); }
        finally
        {
            ChatActivity.Visibility = Visibility.Collapsed;
            if (pendingMessage is not null) ChatMessages.Children.Remove(pendingMessage);
            _runningProvider = null;
            _request?.Dispose();
            _request = null;
            SetBusy(false);
        }
    }

    private void SetProposal(AuthoringProposal? proposal)
    {
        _proposal = proposal;
        ProposalActions.Visibility = proposal is null ? Visibility.Collapsed : Visibility.Visible;
        if (!_previewingProposal) return;
        _previewingProposal = false;
        Modes.SelectedItem = ContentMode;
        LayoutAssistant();
    }

    private void ProposalPreview_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        if (_proposal is null) return;
        CommitEdits();
        _previewingProposal = true;
        Modes.SelectedItem = PreviewMode;
        UpdatePreview();
        LayoutAssistant();
    });

    private void ProposalApply_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        if (_proposal is not { } proposal) return;
        CommitEdits();
        proposal.Apply();
        _dirty = _authored = true;
        SetProposal(null);
        Refresh(null);
        SetStatus(UiText.Get("AuthoringDraftReady"));
    });

    private void ProposalDiscard_Click(object sender, RoutedEventArgs e) => SetProposal(null);

    private void ShowChatActivity(string key) => SetChatActivity(UiText.Get(key));

    private void SetChatActivity(string text)
    {
        SetStatus("");
        ChatActivityText.Text = text;
        ChatActivity.Visibility = Visibility.Visible;
    }

    private Border AddMessage(string author, string message)
    {
        var body = new StackPanel();
        body.Children.Add(new TextBlock { Text = author, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 3) });
        body.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, FontSize = 14 });
        var bubble = new Border
        {
            Background = (Brush)FindResource("Soft"), CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10), Margin = new Thickness(0, 0, 5, 7), Child = body
        };
        ChatMessages.Children.Add(bubble);
        ChatScroll.ScrollToEnd();
        return bubble;
    }

    private async void Attach_Click(object sender, RoutedEventArgs e)
    {
        bool images = ReferenceEquals(sender, AttachImages);
        var picker = CreateAttachmentDialog(images);
        if (picker.ShowDialog(Window.GetWindow(this)) == true) await AddAttachmentsAsync(picker.FileNames, images);
    }

    internal static OpenFileDialog CreateAttachmentDialog(bool images) => new()
    {
        Title = UiText.Get(images ? "AuthoringAttachImages" : "AuthoringAttachTitle"),
        CheckFileExists = true, Multiselect = true,
        Filter = images ? UiText.Get("AuthoringImageFiles") + "|" + string.Join(';', AuthoringAttachment.ImagePatterns)
            : UiText.Get("AuthoringSupportedFiles") + "|" + string.Join(';', AuthoringAttachment.DocumentPatterns)
    };

    private void Files_DragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        e.Effects = !_busy ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void Files_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        e.Handled = true;
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths) await AddAttachmentsAsync(paths);
    }

    internal async Task AddAttachmentsAsync(string[] paths, bool? imagesOnly = null)
    {
        if (_busy || paths.Length == 0) return;
        using var request = new CancellationTokenSource();
        _request = request;
        SetBusy(true);
        SetStatus(UiText.Get("AuthoringReadingAttachments"));
        ShowChatActivity("AuthoringReadingAttachments");
        try
        {
            SetStatus(await _draft.AttachFilesAsync(paths,
                path => Task.Run(() => AuthoringAttachment.Read(path, request.Token, imagesOnly), request.Token), request.Token));
        }
        catch (OperationCanceledException) { SetStatus(UiText.Get("AuthoringAttachmentCancelled")); }
        catch (Exception error) when (IsEditorError(error)) { SetStatus(error.Message, error: true); }
        finally
        {
            ChatActivity.Visibility = Visibility.Collapsed;
            UpdateAttachments();
            _request = null;
            SetBusy(false);
        }
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (Attachments.SelectedItem is not AuthoringAttachment attachment) return;
        _draft.Detach(attachment);
        UpdateAttachments();
    }

    private void UpdateAttachments()
    {
        Attachments.ItemsSource = _draft.Attachments.ToArray();
        ShowImageSharing(_busy);
    }

    private void Modes_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_updating || ManifestText is null || !ReferenceEquals(e.Source, Modes)) return;
        if (Run(() =>
        {
            CommitEdits();
            if (Modes.SelectedItem == PreviewMode) UpdatePreview();
            else if (_previewingProposal) { _previewingProposal = false; LayoutAssistant(); }
        })) return;

        _updating = true;
        try { Modes.SelectedItem = e.RemovedItems.Count > 0 ? e.RemovedItems[0] : ContentMode; }
        finally { _updating = false; }
    }

    private void ResizePreview(object sender, SelectionChangedEventArgs args)
    {
        if(PreviewSize.SelectedIndex<0) return;
        int width=AuthoringPresentation.PreviewWidths[PreviewSize.SelectedIndex];
        PreviewHost.Width=width==0 ? double.NaN : width;
        PreviewScroll.HorizontalScrollBarVisibility=width==0 ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
        args.Handled=true;
    }

    private void UpdatePreview()
    {
        if(PreviewSize.ItemsSource==null)
        {
            PreviewSize.ItemsSource=AuthoringPresentation.PreviewLabels;
            PreviewSize.SelectedIndex=0;
        }
        if (_previewingProposal && _proposal is { } proposal)
        {
            var preview = proposal.Preview();
            _preview ??= new DocumentView();
            _preview.ShowAuthoringPreview(preview.Definition, preview.Resources);
            PreviewHost.Content = _preview;
            return;
        }
        if (_draft.Definition is not { } document)
        {
            PreviewHost.Content = null;
            return;
        }
        _preview ??= new DocumentView();
        string? page = Selection is { Page: >= 0 } selected ? document.Pages[selected.Page].Id : null;
        _preview.ShowAuthoringPreview(document, _draft.AssetsFor(document), page);
        PreviewHost.Content = _preview;
    }

    private void Refresh(Node? focus)
    {
        _updating = true;
        try
        {
            _selected = null;
            Structure.Items.Clear();
            ImportedNotes.Text = _authored ? "" : string.Join(Environment.NewLine, _draft.ImportNotes);
            UpdateAttachments();
            if (_draft.Definition is { } document)
            {
                var root = TreeEntry(UiText.Get("AuthoringDocument"), new(-1, []));
                root.IsExpanded = true;
                Structure.Items.Add(root);
                for (int i = 0; i < document.Pages.Length; i++)
                {
                    var page = document.Pages[i];
                    var entry = TreeEntry(page.Title, new(i, []));
                    root.Items.Add(entry);
                    AddTreeBlocks(entry, page.Blocks, i, []);
                }
                _selected = focus is null ? root : FindNode(root, focus) ?? root;
                for (var parent = ItemsControl.ItemsControlFromItemContainer(_selected) as TreeViewItem;
                    parent is not null; parent = ItemsControl.ItemsControlFromItemContainer(parent) as TreeViewItem)
                    parent.IsExpanded = true;
                _selected.IsSelected = true;
                _manifest = AuthoringDraft.Manifest(document);
            }
            else _manifest = "";
            ManifestText.Text = _manifest;
            LoadFields();
            if (Modes.SelectedItem == PreviewMode) UpdatePreview();
            SetBusy(_busy);
        }
        finally { _updating = false; }
    }

    private static TreeViewItem TreeEntry(string label, Node key) =>
        new() { Header = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap }, Tag = key };

    private static TreeViewItem? FindNode(TreeViewItem root, Node target)
    {
        var key = (Node)root.Tag;
        if (key.Page == target.Page && key.Path.SequenceEqual(target.Path)) return root;
        foreach (TreeViewItem child in root.Items)
            if (FindNode(child, target) is { } found) return found;
        return null;
    }

    private static void AddTreeBlocks(TreeViewItem parent, Block[] blocks, int page, int[] ancestor)
    {
        for (int i = 0; i < blocks.Length; i++)
        {
            var block = blocks[i];
            int[] path = [..ancestor, i];
            string label = AuthoringEditorSession.BlockCaption(block);
            var child = TreeEntry(label, new(page, path));
            parent.Items.Add(child);
            if (block.Blocks is { } nested) AddTreeBlocks(child, nested, page, path);
        }
    }

    private void Structure_Changed(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (_updating) return;
        if (!Run(() => CommitEdits(refreshTree: false)))
        {
            _updating = true;
            if (_selected is not null) _selected.IsSelected = true;
            _updating = false;
            return;
        }
        _selected = e.NewValue as TreeViewItem;
        LoadFields();
    }

    private void LoadFields()
    {
        var document = _draft.Definition;
        var selection = Selection;
        Fields.Visibility = selection is null ? Visibility.Collapsed : Visibility.Visible;
        var block = document is not null && selection is { Path.Length: > 0 } ? GetBlock(document, selection) : null;
        var page = selection is { Page: >= 0 } ? document?.Pages[selection.Page] : null;
        _title = block is not null ? block.Title ?? "" : page?.Title ?? document?.Title ?? "";
        _editingCanvasText = block?.Type == "text";
        _text = block?.Text ?? (selection is { Page: -1 } ? document?.Description ?? "" : "");
        _target = block?.Page ?? block?.Url ?? "";
        ItemTitle.Text = _title;
        ItemText.Text = _editingCanvasText ? "" : _text;
        CanvasText.LoadBlock(_editingCanvasText ? block : null);
        CanvasText.Visibility = _editingCanvasText ? Visibility.Visible : Visibility.Collapsed;
        LinkTarget.Text = _target;
        bool heading = block is { Type: "text" } && RichTextEditing.IsTitleText(block);
        ItemTitle.Visibility = ItemTitleLabel.Visibility = block is { Type: "text" } && (heading || string.IsNullOrWhiteSpace(block.Title))
            ? Visibility.Collapsed : Visibility.Visible;
        ItemText.Visibility = selection is { Page: -1 } ||
            block?.Type is "image" or "audio" or "video" ? Visibility.Visible : Visibility.Collapsed;
        BodyLabel.Visibility = ItemText.Visibility;
        ApplyFields.Visibility = block?.Type == "text" ? Visibility.Collapsed : Visibility.Visible;
        LinkFields.Visibility = block is { Type: "link" } or { Type: "video", Resource: null } ? Visibility.Visible : Visibility.Collapsed;
        TableWidth.Visibility = block?.Type == "table" && block.Style?.MaxWidth is not null ? Visibility.Visible : Visibility.Collapsed;
        LoadTable(block?.Type is "table" or "chart" ? block.Dataset : null);
        LoadPresentationActions(page, block);
        SelectionLabel.Text = UiText.Get(selection is null ? "AuthoringBegin" : block?.Type switch
        {
            "table" => "AuthoringToolTable",
            "chart" => "AuthoringToolChart",
            "text" => heading ? "AuthoringToolHeading" : "AuthoringToolText",
            "image" => "AuthoringToolImage",
            "audio" => "AuthoringToolAudio",
            "video" => "AuthoringToolVideo",
            "link" when YouTubeVideo.FromLink(block.Url) is not null => "AuthoringToolYouTube",
            "link" => "AuthoringToolLink",
            "section" => "AuthoringToolSection",
            "group" => "AuthoringToolGroup",
            "tabs" => "AuthoringToolTabs",
            "progress" => "AuthoringToolProgress",
            "metric" => "AuthoringToolMetric",
            "selector" => "AuthoringToolSelector",
            "input" => "AuthoringToolInput",
            not null => "AuthoringSelectedBlock",
            _ when page is not null => "AuthoringSelectedPage",
            _ => "AuthoringDocument"
        });
        LoadWorkspace(document, selection, page, block);
        InsertionTools.IsEnabled = ImportTableTool.IsEnabled = document is not null;
        DeleteBlock.IsEnabled = block is not null;
    }

    private void LoadTable(string? dataset)
    {
        _loadingTable = true;
        try
        {
            int row = dataset == _tableDataset ? _tableRow : 0;
            _tableDataset = dataset;
            _tableRow = -1;
            TableGrid.ItemsSource = null;
            TableGrid.Columns.Clear();
            _tableData = null;
            TableFields.Visibility = dataset is null ? Visibility.Collapsed : Visibility.Visible;
            if (dataset is null) return;
            var data = _draft.Definition!.Datasets[dataset];
            var cells = new DataTable();
            foreach (var field in data.Fields)
            {
                cells.Columns.Add(field.Id, typeof(string));
                TableGrid.Columns.Add(new DataGridTextColumn
                {
                    Header = field.Label, Binding = new Binding($"[{field.Id}]") { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged },
                    MinWidth = 105, Width = new(1, DataGridLengthUnitType.Star)
                });
            }
            for (int index = 0; index < data.Rows.Length; index++)
                cells.Rows.Add(data.Fields.Select((_, field) => (object)AuthoringTable.Value(data, index, field)).ToArray());
            cells.AcceptChanges();
            _tableData = cells;
            TableGrid.ItemsSource = cells.DefaultView;
            if (data.Rows.Length > 0) _tableRow = TableGrid.SelectedIndex = Math.Clamp(row, 0, data.Rows.Length - 1);
            RemoveTableRow.IsEnabled = _tableRow >= 0;
        }
        finally { _loadingTable = false; }
    }

    private void TableGrid_SelectedCellsChanged(object sender, SelectedCellsChangedEventArgs e)
    {
        if (_loadingTable) return;
        var item = e.AddedCells.Count > 0 ? e.AddedCells[0].Item : TableGrid.CurrentItem;
        _tableRow = item is not null ? TableGrid.Items.IndexOf(item) : TableGrid.SelectedIndex;
        RemoveTableRow.IsEnabled = _tableRow >= 0;
    }

    private void AddTableRow_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        CommitEdits();
        if (_tableDataset is not { } dataset) return;
        _tableRow = _draft.Definition!.Datasets[dataset].Rows.Length;
        Apply(AuthoringPresentation.ChangeRow(_draft.Definition, dataset, _tableRow, add: true), Selection);
        if (TableGrid.SelectedItem is not { } row || TableGrid.Columns.Count == 0) return;
        TableGrid.ScrollIntoView(row, TableGrid.Columns[0]);
        TableGrid.CurrentCell = new DataGridCellInfo(row, TableGrid.Columns[0]);
        TableGrid.Focus();
        TableGrid.BeginEdit();
    });

    private void RemoveTableRow_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        CommitEdits();
        if (_tableDataset is not { } dataset || _tableRow < 0) return;
        Apply(AuthoringPresentation.ChangeRow(_draft.Definition!, dataset, _tableRow, add: false), Selection);
    });

    private void TableWidth_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        CommitEdits();
        if (Selection is not { Path.Length: > 0 } node || _draft.Definition is not { } document ||
            GetBlock(document, node) is not { Type: "table", Style.MaxWidth: not null }) return;
        Apply(ChangePage(document, node.Page, page => page with
        {
            Blocks = ChangeBlocks(page.Blocks, node.Path, AuthoringTable.UseAvailableWidth)
        }), node);
    });

    private static Block GetBlock(Document document, Node node)
    {
        var children = document.Pages[node.Page].Blocks;
        for (int depth = 0; depth < node.Path.Length - 1; depth++) children = children[node.Path[depth]].Blocks!;
        return children[node.Path[^1]];
    }

    private static Block[] ChangeBlocks(Block[] blocks, ReadOnlySpan<int> path, Func<Block, Block?> change)
    {
        int index = path[0];
        Block? updated = path.Length == 1 ? change(blocks[index]) :
            blocks[index] with { Blocks = ChangeBlocks(blocks[index].Blocks!, path[1..], change) };
        if (updated is null) return [..blocks.AsSpan(0, index), ..blocks.AsSpan(index + 1)];
        Block[] copy = [..blocks];
        copy[index] = updated;
        return copy;
    }

    private static Document ChangePage(Document document, int index, Func<Page, Page> change)
    {
        Page[] pages = [..document.Pages];
        pages[index] = change(pages[index]);
        return document with { Pages = pages };
    }

    private void CommitEdits(bool refreshTree = true)
    {
        if (_tableData is not null)
        {
            TableGrid.CommitEdit(DataGridEditingUnit.Cell, true);
            TableGrid.CommitEdit(DataGridEditingUnit.Row, true);
        }
        if (ManifestText.Text != _manifest)
        {
            Apply(AuthoringDraft.ParseManifest(ManifestText.Text), null);
            SetStatus(UiText.Get("AuthoringAppliedManifest"));
            return;
        }
        if (!Pending || _draft.Definition is not { } document || Selection is not { } node) return;
        string? title = string.IsNullOrWhiteSpace(ItemTitle.Text) ? null : ItemTitle.Text.Trim();
        var updated = node.Page == -1 ? document with { Title = title ?? "", Description = ItemText.Text } :
            ChangePage(document, node.Page, page => node.Path.Length == 0 ? page with { Title = title ?? "" } :
                page with { Blocks = ChangeBlocks(page.Blocks, node.Path, block => UpdateBlock(document, block, title)) });
        if (TableChanged && _tableDataset is { } dataset && _tableData is { } cells)
        {
            for (int row = 0; row < cells.Rows.Count; row++)
                if (cells.Rows[row].RowState == DataRowState.Modified)
                    updated = AuthoringTable.Edit(updated, dataset, row, cells.Rows[row].ItemArray.Select(cell => (string)cell!).ToArray());
        }
        bool attributesChanged = AttributeChanges;
        if (attributesChanged)
        {
            var style = ReadAttributes();
            updated = ChangePage(updated, node.Page, page => node.Path.Length == 0 ? page with { Style = style } :
                page with { Blocks = ChangeBlocks(page.Blocks, node.Path, block => block with { Style = style }) });
        }
        if (updated.Version == Contract.Version && updated.AllBlocks().Any(block =>
            block.Type == "text" && string.IsNullOrWhiteSpace(block.Text)))
            updated = DocumentPresentation.Upgrade(updated);
        if (attributesChanged) Contract.Validate(updated);
        _draft.Apply(updated);
        _dirty = true;
        if (refreshTree) Refresh(node);
        else
        {
            _tableData?.AcceptChanges();
            var header = (TextBlock)_selected!.Header;
            header.Text = node.Page == -1 ? UiText.Get("AuthoringDocument") : node.Path.Length == 0 ? updated.Pages[node.Page].Title :
                AuthoringEditorSession.BlockCaption(GetBlock(updated, node));
            _manifest = AuthoringDraft.Manifest(updated);
            ManifestText.Text = _manifest;
        }
        SetStatus(UiText.Get("AuthoringApplied"));
    }

    private Block UpdateBlock(Document document, Block block, string? title)
    {
        if (block.Type == "link")
        {
            string target = LinkTarget.Text.Trim();
            return document.Pages.Any(page => page.Id == target)
                ? block with { Title = title, Page = target, Url = null }
                : block with { Title = title, Page = null, Url = target };
        }
        if (block is { Type: "video", Resource: null })
            return block with { Title = title, Text = ItemText.Text, Url = LinkTarget.Text.Trim(),
                OfflineBytes = LinkTarget.Text.Trim() == block.Url ? block.OfflineBytes : null };
        if (block.Type == "text")
        {
            var revised = CanvasText.ReadBlock(block);
            if (RichTextEditing.IsTitleText(block))
                title = string.IsNullOrWhiteSpace(revised.Text) ? null : revised.Text;
            return revised with { Title = title };
        }
        string? text = ItemText.Text == _text ? block.Text : ItemText.Text;
        return block with { Title = title, Text = text };
    }

    private void Apply(Document document, Node? focus)
    {
        _draft.Apply(document);
        _dirty = true;
        Refresh(focus);
    }

    private void ApplyFields_Click(object sender, RoutedEventArgs e) => Run(() => CommitEdits());
    private void ApplyManifest_Click(object sender, RoutedEventArgs e) => Run(() => CommitEdits());

    private void AddPage_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        CommitEdits();
        var document = _draft.Definition ?? new Document(Contract.Format, Contract.Version, UiText.Get("AuthoringNewDocument"), []);
        var page = new Page($"pagina-{Guid.NewGuid():N}", UiText.Get("AuthoringNewPage"), [AuthoringEditorSession.EmptyParagraph]);
        Apply(DocumentPresentation.Upgrade(document) with { Pages = [..document.Pages, page] }, new(document.Pages.Length, []));
    });

    private void AddText_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        AppendBlock(AuthoringEditorSession.EmptyParagraph);
        CanvasText.Focus();
    });

    private void InsertImage_Click(object sender, RoutedEventArgs e)
    {
        var picker = CreateAttachmentDialog(images: true);
        picker.Multiselect = false;
        if (picker.ShowDialog(Window.GetWindow(this)) == true) Run(() => InsertLocalImage(picker.FileName));
    }

    private void InsertAttachedImage_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        if (Attachments.SelectedItem is not AuthoringAttachment { Resource: { } resource } attachment)
            throw new InvalidDataException(UiText.Get("AuthoringSelectImage"));
        AppendBlock(new Block("image", Text: Path.GetFileNameWithoutExtension(attachment.Name), Resource: resource));
    });

    private void AppendBlock(Block block)
    {
        CommitEdits();
        if (_draft.Definition is { } document) InsertPreparedBlock(document, block);
    }

    private void DeleteBlock_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        CommitEdits();
        if (Selection is not { Path.Length: > 0 } node || _draft.Definition is not { } document) return;
        var revised = ChangePage(document, node.Page, page =>
        {
            var blocks = ChangeBlocks(page.Blocks, node.Path, _ => null);
            return page with { Blocks = blocks.Length == 0 ? [AuthoringEditorSession.EmptyParagraph] : blocks };
        });
        if (revised.Pages[node.Page].Blocks is [var first] && first == AuthoringEditorSession.EmptyParagraph)
            revised = DocumentPresentation.Upgrade(revised);
        Apply(revised, new(node.Page, node.Path[..^1]));
    });

    private bool Run(Action action)
    {
        try { action(); return true; }
        catch (Exception error) when (IsEditorError(error)) { SetStatus(error.Message, error: true); return false; }
    }

    private static bool IsEditorError(Exception error) => error is IOException or InvalidDataException or
        UnauthorizedAccessException or ArgumentException or HttpRequestException or JsonException or KeyNotFoundException or
        InvalidOperationException or Win32Exception;

    private void SetStatus(string status, bool error = false)
    {
        if (!error && _draft.RecoveryError is { } recovery)
        {
            status += "\n" + UiText.Format("PresentationRecoveryError", recovery);
            error = true;
        }
        EditorStatus.Text = status;
        EditorStatus.Foreground = error ? Brushes.DarkRed : (Brush)FindResource("Muted");
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        foreach (var control in new UIElement[] { AttachFiles, AttachImages, RemoveFile, Attachments, Prompt, OpenDraft, ProposalActions })
            control.IsEnabled = !busy;
        Modes.IsEnabled = !busy || _runningProvider is not null;
        AgentCommands.IsEnabled = Send.IsEnabled = !busy && _authoring.Provider is not null;
        ShowImageSharing(busy);
        CancelRequest.IsEnabled = busy;
        SaveDraft.IsEnabled = !busy && _draft.Definition is not null;
        UndoDraft.IsEnabled = !busy && (_draft.CanUndo || _draft.Definition is not null);
        RedoDraft.IsEnabled = !busy && _draft.CanRedo;
        RecoverDraft.IsEnabled = !busy;
    }

    private void ShowImageSharing(bool busy)
    {
        bool attached = _draft.Attachments.Any(attachment => attachment.IsImage);
        bool supportsImages = _authoring.Provider?.SupportsImageInput == true;
        if (!attached || !supportsImages) ShareImages.IsChecked = false;
        ShareImages.Visibility = attached && supportsImages ? Visibility.Visible : Visibility.Collapsed;
        ShareImages.IsEnabled = !busy && attached && supportsImages;
        ImageSharingHint.Visibility = attached && !supportsImages ? Visibility.Visible : Visibility.Collapsed;
    }
}
