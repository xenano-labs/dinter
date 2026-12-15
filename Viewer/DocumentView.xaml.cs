using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Documentos.Viewer;

public partial class DocumentView : UserControl, IDisposable
{
    private const int PageSize = 24;
    private readonly System.Windows.Threading.DispatcherTimer _settled=new() { Interval=TimeSpan.FromMilliseconds(400) };
    private FrameworkElement? _readingPage;
    private sealed record TableView(Block Model, Grid Rows, Button Compare, TextBlock PageLabel,
        Button Previous, Button Next)
    {
        public int PageIndex { get; set; }
    }
    private sealed record Screen(FrameworkElement Content, double ScrollOffset, TableView[] Tables,
        (Block Model, TextBlock Value)[] Metrics, KeyValuePair<string, Expander>[] Sections, Action? Rebuild, string Language);
    private readonly List<Action> _liveRefresh = [];
    private readonly List<TableView> _tables = [];
    private readonly List<(Block Model, TextBlock Value)> _metrics = [];
    private readonly Dictionary<string, Expander> _sections = new(StringComparer.Ordinal);
    private readonly Stack<Screen> _history = new();
    private readonly Action<string> _openExternalLink;
    internal Func<ExternalDestination,bool>? ConfirmLink { get; set; }
    private readonly Func<OpenFileDialog, string?> _chooseSource;
    private readonly Func<string, string?> _choosePublishDestination;
    private Document? _document;
    private IReadOnlyDictionary<string, byte[]> _resources = new Dictionary<string, byte[]>();
    private ImportedHtml? _html;
    private string? _htmlSource;
    private ReaderSession? _session;
    private string _query = "";
    private bool _busy;
    private bool _designSurface;
    private Func<Block, FrameworkElement, FrameworkElement>? _designFrame;
    private Func<Block, int?>? _designActiveTab;
    internal Func<string, Task<bool>>? OpenInWorkspace { get; set; }
    internal string? DocumentPath => _documentPath;
    internal bool IsBusy => _busy;
    private Action? _rebuild;
    private string? _fileName;
    private string? _savedName;
    private string? _documentPath;

    public DocumentView() : this(OpenInBrowser) { }

    internal DocumentView(Action<string> openExternalLink, Func<OpenFileDialog, string?>? chooseSource = null,
        Func<string, string?>? choosePublishDestination = null)
    {
        _openExternalLink = openExternalLink;
        _chooseSource = chooseSource ?? (picker => picker.ShowDialog(Window.GetWindow(this)) == true ? picker.FileName : null);
        _choosePublishDestination = choosePublishDestination ?? ChoosePublishDestination;
        InitializeComponent();
        SoundToggle.MouseEnter += (_, _) => SoundToggle.Opacity = 1;
        SoundToggle.MouseLeave += (_, _) => SoundToggle.Opacity = SoundToggle.IsKeyboardFocused ? 1 : .5;
        SoundToggle.GotKeyboardFocus += (_, _) => SoundToggle.Opacity = 1;
        SoundToggle.LostKeyboardFocus += (_, _) => SoundToggle.Opacity = .5;
        Unloaded += (_, _) => _sounds.Dispose();
        Loaded += (_, _) =>
        {
            if (_readingPage == null || !ReferenceEquals(ContentHost.Content, _readingPage)) return;
            AttachSounds();
            Dispatcher.BeginInvoke(ObserveReading, System.Windows.Threading.DispatcherPriority.ContextIdle);
        };
        SizeChanged += (_, _) => LayoutReadingBar();
        IndexPopup.PreviewKeyDown += (_,args) =>
        {
            if (args.Key == Key.Escape) { IndexPopup.IsOpen=false; ContentsButton.Focus(); args.Handled=true; }
        };
        Scroll.ScrollChanged += (_, _) => ObserveReading();
        _settled.Tick+=(_,_)=> { _settled.Stop(); _session?.SaveProgress(); };
        Scroll.ScrollChanged+=(_,e)=> {
            if (_session?.HasMemory!=true || !ReferenceEquals(e.OriginalSource,Scroll) ||
                _readingPage==null || !ReferenceEquals(ContentHost.Content,_readingPage) || e.VerticalChange==0) return;
            _session.ScrollPosition(Scroll.VerticalOffset);
            _settled.Stop(); _settled.Start();
        };
        CommandBindings.Add(new CommandBinding(ApplicationCommands.Open, Open_Click));
        CommandBindings.Add(new CommandBinding(ApplicationCommands.Find, (_, _) => ShowSearch(true),
            (_, args) => args.CanExecute = _document is not null));
        ReaderLanguage.Current.PropertyChanged += LanguageChanged;
        ShowWelcome();
    }

    public void Dispose()
    {
        _sounds.Dispose();
        _settled.Stop();
        _session?.SaveProgress();
        ReaderLanguage.Current.PropertyChanged -= LanguageChanged;
        OpenInWorkspace = null;
    }

    private void LanguageChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName != nameof(ReaderLanguage.Code)) return;
        if (_document is null) { ShowWelcome(); return; }
        BuildNavigation();
        RefreshStatus();
        double offset = Scroll.VerticalOffset;
        _rebuild?.Invoke();
        Dispatcher.BeginInvoke(() => Scroll.ScrollToVerticalOffset(offset),
            System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void ShowWelcome()
    {
        var welcome = PageBody(UiText.Get("OpenInteractive"));
        welcome.Children.Add(Text(UiText.Get("DropCompatible"),
            15, "Muted", bottom: 14));
        var open = Action(UiText.Get("ChooseDocument"), () => Open_Click(this, new RoutedEventArgs()));
        open.Style = (Style)FindResource("Primary");
        welcome.Children.Add(open);
        ContentHost.Content = welcome;
        StatusText.Text = UiText.Get("NoDocumentOpen");
    }

    internal bool TryOpen(string path)
    {
        try
        {
            PublishedDocument publication = DocumentDelivery.Open(path);
            ShowDocument(publication.Definition, publication.Resources, path, remember: true);
            return true;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            ShowError(error.Message);
            return false;
        }
    }

    internal static OpenFileDialog CreateOpenDialog(bool htmlOnly = false) => new()
    {
        Title = htmlOnly ? UiText.Get("ImportHtml") : UiText.Get("OpenDocument"),
        CheckFileExists = true,
        Filter = htmlOnly
            ? UiText.Get("HtmlFile") + " (*.html;*.htm)|*.html;*.htm"
            : UiText.Get("SupportedFiles") + " (*.dint;*.dinter;*.zip;*.html;*.htm)|*.dint;*.dinter;*.zip;*.html;*.htm"
              + "|" + UiText.Get("DinterFile") + " (*.dint;*.dinter;*.zip)|*.dint;*.dinter;*.zip|" + UiText.Get("HtmlFile") + " (*.html;*.htm)|*.html;*.htm"
    };

    private async void Open_Click(object sender, RoutedEventArgs args) => await PickDocumentAsync();

    private async void ImportHtml_Click(object sender, RoutedEventArgs args) => await PickDocumentAsync(htmlOnly: true);

    internal void ShowAuthoringPreview(Document document, IReadOnlyDictionary<string, byte[]> resources, string? page = null)
    {
        DocumentToolbar.Visibility = DocumentFooter.Visibility = Visibility.Collapsed;
        _preview = true;
        ShowDocument(document, resources, document.Title + Contract.Extension, initialPage: page);
    }

    internal void PrepareDesignSurface(Document document, IReadOnlyDictionary<string, byte[]> resources)
    {
        _designSurface = true;
        if (ReferenceEquals(_document, document)) return;
        _document = document;
        _resources = resources;
        _session = new ReaderSession(document);
    }

    internal void IndexDesignPage(Page page) => _session!.IndexDesignPage(page);
    internal BlockStyle? DesignStyle(Block block) => _session!.ReadingStyle(block);

    internal FrameworkElement RenderDesignBlock(Block block, Func<Block, FrameworkElement, FrameworkElement> frame,
        Func<Block, int?> activeTab)
    {
        _designFrame = frame;
        _designActiveTab = activeTab;
        try
        {
            var visual = Render(block);
            RefreshData();
            return visual;
        }
        finally
        {
            _designFrame = null;
            _designActiveTab = null;
            _tables.Clear();
            _metrics.Clear();
        _liveRefresh.Clear();
            _sections.Clear();
        }
    }

    internal async Task PickDocumentAsync(bool htmlOnly = false)
    {
        if (_busy) return;
        string? path = _chooseSource(CreateOpenDialog(htmlOnly));
        if (path is not null) await OpenRequestedAsync(path);
    }

    private enum FileKind { Unsupported, Dinter, Html }

    private static FileKind KindOf(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        Contract.Extension or Contract.LegacyExtension or ".zip" => FileKind.Dinter,
        ".html" or ".htm" => FileKind.Html,
        _ => FileKind.Unsupported
    };

    internal async Task<bool> OpenDocumentAsync(string path)
    {
        if (_busy) return false;
        switch (KindOf(path))
        {
            case FileKind.Dinter: return TryOpen(path);
            case FileKind.Html: return await ImportHtmlAsync(path);
            default:
                ShowError(UiText.Get("ChooseCompatible"));
                return false;
        }
    }

    private Task<bool> OpenRequestedAsync(string path) => OpenInWorkspace?.Invoke(path) ?? OpenDocumentAsync(path);

    private static string? DroppedPath(IDataObject data) =>
        data.GetData(DataFormats.FileDrop, false) is string[] { Length: 1 } paths
        && KindOf(paths[0]) != FileKind.Unsupported ? paths[0] : null;

    private void Document_DragOver(object sender, DragEventArgs args)
    {
        args.Effects = !_busy && args.AllowedEffects.HasFlag(DragDropEffects.Copy) && DroppedPath(args.Data) is not null
            ? DragDropEffects.Copy : DragDropEffects.None;
        args.Handled = true;
    }

    private async void Document_Drop(object sender, DragEventArgs args)
    {
        Document_DragOver(sender, args);
        if (args.Effects == DragDropEffects.Copy) await OpenDroppedDocumentAsync(args.Data);
    }

    internal Task<bool> OpenDroppedDocumentAsync(IDataObject data) =>
        DroppedPath(data) is { } path ? OpenRequestedAsync(path) : Task.FromResult(false);

    private async Task<bool> ImportHtmlAsync(string source)
    {
        SetBusy(true);
        try
        {
            ImportedHtml imported = await Task.Run(() => HtmlImport.Read(source));
            ShowDocument(imported.Definition, imported.Resources, source, imported);
            return true;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            ShowError(error.Message);
            return false;
        }
        finally { SetBusy(false); }
    }

    private void ShowDocument(Document document, IReadOnlyDictionary<string, byte[]> resources, string path,
        ImportedHtml? html = null, string? initialPage = null, bool remember = false)
    {
        _document = document;
        _resources = resources;
        _html = html;
        _htmlSource = html is null ? null : path;
        _documentPath = path;
        _session = new ReaderSession(document);
        if (remember) _session.AttachMemory(resources, ReadingDirectory, protect:(bytes,identity,encrypt)=>
            encrypt ? System.Security.Cryptography.ProtectedData.Protect(bytes,identity,System.Security.Cryptography.DataProtectionScope.CurrentUser) :
                System.Security.Cryptography.ProtectedData.Unprotect(bytes,identity,System.Security.Cryptography.DataProtectionScope.CurrentUser));
        initialPage ??= _session.PageId;
        _query = "";
        Banner.Visibility = Visibility.Collapsed;
        SidebarTitle.Text = document.Title;
        DocumentToolbar.Visibility = DocumentFooter.Visibility = Visibility.Collapsed;
        ReaderBar.Visibility = _focused ? Visibility.Collapsed : Visibility.Visible;
        ReadingTitle.Text = document.Title;
        _fileName = Path.GetFileName(path);
        _savedName = null;
        RefreshStatus();
        PublishButton.Visibility = html is null ? Visibility.Collapsed : Visibility.Visible;
        ConversionNotes.IsExpanded = false;
        ConversionNotes.Visibility = html is { Notices.Count: > 0 } ? Visibility.Visible : Visibility.Collapsed;
        ConversionText.Text = html is null ? "" : string.Join("\n", html.Notices);
        BuildNavigation();
        ShowPage(document.Pages.FirstOrDefault(page => page.Id == initialPage) ?? document.Pages[0]);
    }

    private async void PublishHtml_Click(object sender, RoutedEventArgs args)
    {
        if (_busy || _html is not { } html || _htmlSource is not { } source) return;
        SetBusy(true);
        try
        {
            string? destination = _choosePublishDestination(source);
            if (destination is null) return;
            if (File.Exists(destination))
            {
                ShowError(UiText.Get("SaveDuplicate"));
                return;
            }
            await Task.Run(() => html.Publish(destination));
            Banner.Visibility = Visibility.Collapsed;
            _savedName = Path.GetFileName(destination);
            RefreshStatus();
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            ShowError(error.Message);
        }
        finally { SetBusy(false); }
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        OpenButton.IsEnabled = ImportButton.IsEnabled = PublishButton.IsEnabled = !busy;
    }

    private string? ChoosePublishDestination(string source)
    {
        var picker = new SaveFileDialog
        {
            Title = UiText.Get("PublishDocument"), Filter = UiText.Get("DinterFile") + " (*.dint)|*.dint",
            FileName = Path.GetFileNameWithoutExtension(source), DefaultExt = Contract.Extension, AddExtension = true
        };
        return picker.ShowDialog(Window.GetWindow(this)) == true ? picker.FileName : null;
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        Banner.Visibility = Visibility.Visible;
        Scroll.ScrollToTop();
    }

    private void RefreshStatus()
    {
        string format = _html is null ? UiText.Format("FormatVersion", _document!.Version) : "HTML";
        StatusText.Text = _savedName is null ? $"{_fileName}   \u00b7   {format}   \u00b7   {UiText.ReadOnly}" :
            UiText.Format("SavedAs", _savedName);
    }

    private void BuildNavigation()
    {
        Navigation.Children.Clear();
        foreach (Page page in _document!.Pages)
        {
            var link = Action(page.Title, () => { IndexPopup.IsOpen=false; ShowPage(page); });
            link.Style = (Style)FindResource("Nav");
            link.ToolTip = page.Title;
            link.Name = "nav_" + page.Id.Replace('-', '_');
            link.Tag = page.Id;
            link.HorizontalAlignment = HorizontalAlignment.Stretch;
            Navigation.Children.Add(link);
        }
        var search = Action(UiText.Get("SearchDocument"), () => { IndexPopup.IsOpen=false; ShowSearch(true); });
        search.Style = (Style)FindResource("Nav");
        search.Name = "nav_search";
        search.HorizontalAlignment = HorizontalAlignment.Stretch;
        search.Margin = new Thickness(0, 12, 0, 0);
        Navigation.Children.Insert(0,search);
    }

    private void ShowPage(Page page, bool keepPrevious = false)
    {
        if (keepPrevious) Push();
        else _history.Clear();
        PresentPage(page, keepPrevious);
    }

    private void PresentPage(Page page, bool showBack)
    {
        var pageStyle = _session!.ReadingPageStyle(page);
        var body = page.HideTitle ? new StackPanel() : PageBody(page.Title, pageStyle?.Foreground);
        _currentPage = page;
        HistoryButton.Visibility = showBack ? Visibility.Visible : Visibility.Collapsed;
        _anchors.Clear();
        _tables.Clear();
        _metrics.Clear();
        _liveRefresh.Clear();
        _sections.Clear();
        _session!.Visit(page.Id);
        AttachSounds();

        SetReadingWidth(page);
        if (_session.StorageError != null) ShowError(_session.StorageError);
        AddBlocks(body, page.Blocks);
        RefreshData();
        AddPageTurn(body, page);
        var pageElement=ApplyStyle(body, pageStyle, styleText: false);
        _readingPage=pageElement;
        var saved=_session.Offset;
        pageElement.LayoutTransform=new ScaleTransform(_session.Zoom,_session.Zoom);
        Show(pageElement, () => PresentPage(page, showBack));
        Dispatcher.BeginInvoke(ObserveReading, System.Windows.Threading.DispatcherPriority.ContextIdle);
        if (saved>0) Dispatcher.BeginInvoke(()=> {
            if (ReferenceEquals(ContentHost.Content,pageElement)) Scroll.ScrollToVerticalOffset(saved);
        },System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void AddBlocks(Panel body, Block[] blocks)
    {
        WrapPanel? indicators = null;
        foreach (Block block in blocks)
        {
            FrameworkElement content = Render(block);
            if (!_designSurface && block.Type == "text" && block.Id != null && _session!.HasSounds)
                _anchors[block.Id] = content;
            if (block.Type == "metric")
            {
                if (indicators is null)
                {
                    indicators = new WrapPanel();
                    body.Children.Add(indicators);
                }
                content.Margin = new Thickness(0, 0, 10, 11);
                indicators.Children.Add(content);
            }
            else
            {
                indicators = null;
                body.Children.Add(content);
            }
        }
    }

    private static FontFamily LocalFont(string families) =>
        new(string.Join(", ", families.Split(',', StringSplitOptions.TrimEntries).Select(name => name.ToLowerInvariant() switch
        {
            "serif" => "Times New Roman",
            "sans-serif" => "Arial",
            "monospace" => "Consolas",
            _ => name
        })));

    private FrameworkElement Render(Block block)
    {
        if (_designSurface || _session!.Binding(block) is not { } link) return BuildBlock(block);
        bool reactive = block.Type is "text" or "chart" or "progress";
        var holder = new StackPanel();
        if (!reactive) holder.Children.Add(BuildBlock(block));
        void Update()
        {
            holder.Visibility = _session!.Shown(block) ? Visibility.Visible : Visibility.Collapsed;
            if (!reactive) return;
            holder.Children.Clear();
            var resolved = _session.Resolve(block);
            if (link.Artwork is { } bands)
            {
                var canvas = new System.Windows.Controls.Canvas { Height=64, ClipToBounds=true };
                foreach (var band in bands)
                {
                    var polygon = new System.Windows.Shapes.Polygon { Fill=CssBrush(band.Fill) };
                    canvas.Children.Add(polygon);
                    canvas.SizeChanged += (_,e) =>
                    {
                        var points = new PointCollection();
                        for (int i=0;i<band.Points.Length;i+=2)
                            points.Add(new Point(band.Points[i]*e.NewSize.Width,band.Points[i+1]*e.NewSize.Height));
                        polygon.Points=points;
                    };
                }
                holder.Children.Add(canvas);
            }
            holder.Children.Add(BuildBlock(resolved));
            if (_session.Explanation(block) is {Length:>0} trace)
                holder.Children.Add(new Expander { Header=UiText.Get("LiveTrace"),Content=Text(trace,13,"Muted") });
            if (link.Cite is { } citation)
                holder.Children.Add(Action(UiText.Get("SourceShow"),()=>ShowEvidence(_document!.Live!.Evidence!,citation)));
            if (link.Export == "text") holder.Children.Add(Action(UiText.Get("LiveReview"), () => ExportLetter(resolved.Text!,block.Id)));
        }
        Update();
        _liveRefresh.Add(Update);
        return holder;
    }

    private FrameworkElement BuildBlock(Block block)
    {
        var source = block;
        block = block with { Style = _session!.ReadingStyle(block) };
        FrameworkElement element = block.Type switch
        {
            "text" => RenderText(block),
            "group" => RenderGroup(block),
            "tabs" => RenderTabs(block),
            "progress" => RenderProgress(block),
            "selector" => RenderSelector(block),
            "input" => RenderInput(block),
            "table" => RenderTable(block),
            "metric" => RenderMetric(block),
            "chart" => RenderChart(block),
            "section" => _designSurface ? RenderDesignSection(block) : RenderSection(block),
            "image" => RenderImage(block),
            "video" or "audio" when _designSurface => RenderDesignMedia(block),
            "video" => Card(new DocumentVideo(block, embedded: block.Resource is { } video ? _resources[video] : null), 11),
            "audio" when _session.Binding(block)?.Sound != null => Text(block.Text!, 13, "Muted"),
            "audio" => Card(new DocumentAudio(block, _resources[block.Resource!]), 11),
            "link" when block.Page is null && YouTubeVideo.FromLink(block.Url) is { } youtube =>
                Action(block.Title!, () => new YouTubeWindow(Window.GetWindow(this)!, youtube, block.Title!, () => Follow(block)).ShowDialog()),
            "link" => Action(block.Title!, () => Follow(block)),
            _ => throw new InvalidOperationException($"Bloque no admitido: {block.Type}.")
        };
        BlockStyle? style = block.Style;
        if (block.Type == "video" && style is not null) style = style with { Background = null };
        if (style is null) element.Margin = new Thickness(0, 0, 0, 11);
        var visual = ApplyStyle(element, style, styleText: block.Type is not ("group" or "section" or "table" or "video" or "tabs"));
        if (element is TabControl tabs && _designActiveTab?.Invoke(source) is { } tab) tabs.SelectedIndex = tab;
        return _designFrame?.Invoke(source, visual) ?? visual;
    }

    private StackPanel RenderDesignSection(Block block)
    {
        var content = new StackPanel();
        content.Children.Add(Text(block.Title!, 15, "Ink", true, 6));
        AddBlocks(content, block.Blocks!);
        return content;
    }

    private Border RenderDesignMedia(Block block)
    {
        var content = new StackPanel();
        string kind = UiText.Get(block.Type == "audio" ? "AuthoringToolAudio" : "AuthoringToolVideo");
        content.Children.Add(Text(block.Title ?? kind, 15, "Ink", true, 4));
        if (!string.IsNullOrWhiteSpace(block.Text)) content.Children.Add(Text(block.Text, 13, "Muted", bottom: 4));
        content.Children.Add(Text(UiText.Get(block.Resource is null ? "AuthoringLinkedMedia" : "AuthoringEmbeddedMedia"), 12, "Muted"));
        return Card(content, 11);
    }

    private TabControl RenderTabs(Block block)
    {
        var tabs = new TabControl();
        foreach (Block panel in block.Blocks!)
            tabs.Items.Add(new TabItem { Header = panel.Title, Content = Render(panel) });
        var session = _session!;
        tabs.SelectedIndex = session.Tab(block);
        tabs.SelectionChanged += (_,e) =>
        {
            if (ReferenceEquals(e.OriginalSource,tabs)) session.OpenTab(block,tabs.SelectedIndex);
        };
        return tabs;
    }

    private StackPanel RenderProgress(Block block)
    {
        var pane = new StackPanel();
        string title = block.Value is null ? block.Title! : $"{block.Title} · {block.Value:0.##} / {block.Maximum:0.##}";
        pane.Children.Add(Text(title, 14, bottom: 5));
        var bar = new ProgressBar { Height = 14, Minimum = block.Minimum!.Value, Maximum = block.Maximum!.Value,
            Value = block.Value ?? block.Minimum.Value, IsIndeterminate = block.Value is null, Foreground = BrushOf("Accent") };
        AutomationProperties.SetName(bar, block.Title);
        pane.Children.Add(bar);
        return pane;
    }

    private Panel RenderGroup(Block block)
    {
        Panel content = block.Style?.Layout is { } layout ? new DocumentFlowPanel(layout) : new StackPanel();
        AddBlocks(content, block.Blocks!);
        return content;
    }

    private static Thickness Insets(double[] values) => new(values[3], values[0], values[1], values[2]);

    internal static Brush? CssBrush(string? value) => value is null ? null : new SolidColorBrush(
        (Color)ColorConverter.ConvertFromString(value));

    private static FrameworkElement ApplyStyle(FrameworkElement element, BlockStyle? style, bool styleText = true)
    {
        if (style is null) return element;
        if (styleText) ApplyTextStyle(element, style);
        if (element is Control control && style.Background is { } controlBackground) control.Background = CssBrush(controlBackground);
        bool wrap = (style.Background is not null && element is not Control) ||
            style.BorderWidth is not null || style.Padding is not null || style.Radius is not null;
        FrameworkElement outer = element;
        if (wrap)
        {
            var box = element as Border ?? new Border { Child = element };
            if (style.Background is { } background) box.Background = CssBrush(background);
            if (style.BorderColor is { } color) box.BorderBrush = CssBrush(color);
            if (style.BorderWidth is { } borderWidth) box.BorderThickness = new Thickness(borderWidth);
            if (style.Radius is { } radius) box.CornerRadius = new CornerRadius(radius);
            if (style.Padding is { } padding) box.Padding = Insets(padding);
            outer = box;
        }
        if (style.MaxWidth is { } maxWidth)
        {
            outer.MaxWidth = maxWidth;
            outer.HorizontalAlignment = HorizontalAlignment.Stretch;
        }
        outer.Margin = style.Margin is { } margin ? Insets(margin) : new Thickness(0, 0, 0, 9);
        return outer;
    }

    private static void ApplyTextStyle(DependencyObject node, BlockStyle style)
    {
        Brush? foreground = CssBrush(style.Foreground);
        if (node is TextBlock text)
        {
            if (foreground is not null) text.Foreground = foreground;
            if (style.FontSize is { } size) text.FontSize = size;
            if (style.FontFamily is { } family) text.FontFamily = LocalFont(family);
            if (style.FontWeight is { } weight) text.FontWeight = FontWeight.FromOpenTypeWeight(weight);
            if (style.Italic is { } italic) text.FontStyle = italic ? FontStyles.Italic : FontStyles.Normal;
            if (Enum.TryParse(style.Alignment, true, out TextAlignment alignment)) text.TextAlignment = alignment;
        }
        if (node is Control control)
        {
            if (foreground is not null) control.Foreground = foreground;
            if (style.FontSize is { } size) control.FontSize = size;
            if (style.FontFamily is { } family) control.FontFamily = LocalFont(family);
            if (style.FontWeight is { } weight) control.FontWeight = FontWeight.FromOpenTypeWeight(weight);
            if (style.Italic is { } italic) control.FontStyle = italic ? FontStyles.Italic : FontStyles.Normal;
        }
        foreach (DependencyObject child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
            ApplyTextStyle(child, style);
    }

    private StackPanel RenderText(Block block)
    {
        var content = new StackPanel();
        bool heading = RichTextEditing.IsTitleText(block);
        if (!heading && !string.IsNullOrWhiteSpace(block.Title)) content.Children.Add(Text(block.Title, 19, "Ink", true, 5));
        if (block.Text is not null)
        {
            TextBlock paragraph = heading ? Text(block.Text, 19, "Ink", true, 5) : Text(block.Text, _flow ? 19 : 14);
            if (_flow && !heading)
            {
                paragraph.LineHeight = (block.Style?.FontSize ?? 19) * 1.58;
                if (block.Style?.FontFamily == null) paragraph.FontFamily = new FontFamily("Georgia");
                paragraph.Margin = new Thickness(0,0,0,9);
            }
            if (block.Text?.Length == 0) paragraph.MinHeight = (block.Style?.FontSize ?? 14) * 1.2;
            if (block.Spans is { Length: > 0 })
            {
                paragraph.Inlines.Clear();
                foreach (TextSpan span in RichTextEditing.RenderSpans(block))
                {
                    var run = CanvasTextEditor.StyledRun(span);
                    if (span.Note is { } note)
                    {
                        var local = new Hyperlink(run) { ToolTip = UiText.Get("ReadingNote") };
                        local.Click += (_, _) => ShowNote(paragraph, note);
                        paragraph.Inlines.Add(local);
                    }
                    else if (span.Page is not null || span.Url is not null)
                    {
                        var link = new Hyperlink(run);
                        link.Click += (_, _) => Follow(new("link", Page: span.Page, Url: span.Url));
                        paragraph.Inlines.Add(link);
                    }
                    else paragraph.Inlines.Add(run);
                }
            }
            content.Children.Add(paragraph);
        }
        return content;
    }

    private StackPanel RenderChart(Block block)
    {
        var chart = _session!.Chart(block);
        var panel = new StackPanel();
        panel.Children.Add(Text(block.Title!, 19, "Ink", true, 6));
        if (chart.Points.Count == 0) panel.Children.Add(Text(UiText.Get("PresentationEmptyChart"), 14));
        foreach (var point in chart.Points)
        {
            panel.Children.Add(Text($"{point.Label} · {point.Value}", 14, bottom: 3));
            var track = new System.Windows.Controls.Canvas { Height = 14, Background = BrushOf("Soft"),
                Margin = new Thickness(0, 0, 0, 8), ClipToBounds = true };
            var bar = new System.Windows.Shapes.Rectangle { Height = 14,
                Fill = CssBrush(point.Sign < 0 ? chart.NegativeColor : chart.PositiveColor) };
            var axis = new System.Windows.Shapes.Rectangle { Height = 14, Width = 1, Fill = BrushOf("Ink") };
            track.Children.Add(bar);
            track.Children.Add(axis);
            track.SizeChanged += (_, _) =>
            {
                double width = track.ActualWidth;
                bar.Width = (point.End - point.Start) * width;
                System.Windows.Controls.Canvas.SetLeft(bar, point.Start * width);
                System.Windows.Controls.Canvas.SetLeft(axis, Math.Max(0, Math.Min(width - 1, chart.Zero * width)));
            };
            panel.Children.Add(track);
        }
        if (chart.HiddenRows > 0) panel.Children.Add(Text(UiText.Format("PresentationHiddenRows", chart.HiddenRows), 14));
        return panel;
    }

    private Border RenderSelector(Block block)
    {
        var row = new WrapPanel();
        var title = Text(block.Title!, 13, "Muted", true);
        title.VerticalAlignment = VerticalAlignment.Center;
        title.Margin = new Thickness(0, 0, 12, 4);
        row.Children.Add(title);
        var select = new ComboBox
        {
            ItemsSource = _session!.Options(block).Select(option => option.Label).ToArray(),
            SelectedIndex = _session!.Choice(block), MaxWidth = 300,
            Tag = block.Id, HorizontalAlignment = HorizontalAlignment.Left
        };
        AutomationProperties.SetName(select, block.Title);
        select.SelectionChanged += (_, _) =>
        {
            if (select.SelectedIndex < 0) return;
            _session.Choose(block, select.SelectedIndex);
            if (_session.RememberAnswers) _session.SaveProgress();
            RefreshData();
        };
        row.Children.Add(select);
        var card = Card(row, 10);
        card.HorizontalAlignment = HorizontalAlignment.Left;
        return card;
    }

    private StackPanel RenderInput(Block block)
    {
        var panel = new StackPanel();
        var heading = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        if (block.Resource is { } path)
        {
            try
            {
                using var stream = new MemoryStream(_resources[path]);
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.DecodePixelWidth = 64;
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = stream;
                bitmap.EndInit();
                var image = new Image { Source = bitmap, Width = 22, Height = 22, Margin = new Thickness(0, 0, 8, 0) };
                DockPanel.SetDock(image, Dock.Left);
                heading.Children.Add(image);
            }
            catch (Exception error) when (error is FileFormatException or IOException or NotSupportedException or ArgumentException) { }
        }
        heading.Children.Add(Text(block.Title!, 14, "Ink", true));
        panel.Children.Add(heading);
        ReaderSession session = _session!;
        string current = session.Input(block);
        void Set(string value)
        {
            session.SetInput(block, value);
            RefreshData();
            if (session.RememberAnswers || session.RememberNotes) session.SaveProgress();
        }
        Control editor;
        if (block.InputKind is "checkbox" or "switch")
        {
            var toggle = new CheckBox { IsChecked = current == "true", MinHeight = 32 };
            toggle.Checked += (_, _) => Set("true");
            toggle.Unchecked += (_, _) => Set("false");
            editor = toggle;
        }
        else if (block.InputKind == "date" && _document?.Version == 3)
        {
            var calendar = new DatePicker();
            if (DateTime.TryParseExact(current, new[] { "yyyy-MM-dd", "dd/MM/yyyy" },
                System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var date))
                calendar.SelectedDate = date;
            calendar.SelectedDateChanged += (_, _) => Set(calendar.SelectedDate?.ToString("yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture) ?? "");
            editor = calendar;
        }
        else if (block.InputKind == "range")
        {
            var slider = new Slider { Minimum = block.Minimum!.Value, Maximum = block.Maximum!.Value,
                Value = double.Parse(current, System.Globalization.CultureInfo.InvariantCulture), MinHeight = 35 };
            if (session.Binding(block)?.Step is { } step)
            {
                slider.TickFrequency=slider.SmallChange=slider.LargeChange=step;
                slider.IsSnapToTickEnabled=true;
            }
            var readout = Text(current, 13, "Muted");
            slider.ValueChanged += (_, args) =>
            {
                string text = session.Binding(block)?.Step is { } increment
                    ? (slider.Minimum + Math.Round((args.NewValue-slider.Minimum)/increment)*increment)
                        .ToString("0", System.Globalization.CultureInfo.InvariantCulture)
                    : args.NewValue.ToString("G12", System.Globalization.CultureInfo.InvariantCulture);
                readout.Text = text;
                Set(text);
            };
            panel.Children.Add(readout);
            editor = slider;
        }
        else
        {
            bool multiline = block.InputKind == "multiline";
            var field = new TextBox { Text = current, AcceptsReturn = multiline,
                TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap, MinLines = multiline ? 3 : 1,
                MaxLength = 4096, ToolTip = block.Placeholder };
            if (block.Style?.Background is { } fill) field.Background = CssBrush(fill);
            if (block.Style?.BorderColor is { } border) field.BorderBrush = CssBrush(border);
            if (block.Style?.BorderWidth is { } width) field.BorderThickness = new Thickness(width);
            if (_document!.Version == 3 && block.InputKind=="number" && block.Minimum is { } lo && block.Maximum is { } hi)
            {
                var slider = new Slider { Minimum=lo, Maximum=hi, MinHeight=28 };
                AutomationProperties.SetName(slider, block.Title);
                bool syncing=false;
                void Sync()
                {
                    syncing=true;
                    if (double.TryParse(field.Text.Replace(',','.'),System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture,out double v) && double.IsFinite(v)) slider.Value=Math.Clamp(v,lo,hi);
                    syncing=false;
                }
                Sync();
                slider.ValueChanged += (_,e) =>
                {
                    if (!syncing) field.Text=e.NewValue.ToString("0.##",UiText.Culture);
                };
                field.TextChanged += (_,_)=>Sync();
                panel.Children.Add(slider);
            }
            field.TextChanged += (_, _) => Set(field.Text);
            if (!string.IsNullOrEmpty(block.Placeholder))
                panel.Children.Add(Text(block.Placeholder, 12, "Muted"));
            editor = field;
        }
        editor.Tag = block.Id;
        AutomationProperties.SetName(editor, block.Title);
        if (block.Clearable && editor is TextBox text)
        {
            var row = new DockPanel();
            var clear = Action("×", text.Clear);
            clear.ToolTip = UiText.Get("ClearInput");
            AutomationProperties.SetName(clear, UiText.Get("ClearInput"));
            clear.IsEnabled = current.Length > 0;
            clear.Margin = new Thickness(6, 0, 0, 0);
            text.TextChanged += (_, _) => clear.IsEnabled = text.Text.Length > 0;
            DockPanel.SetDock(clear, Dock.Right);
            row.Children.Add(clear);
            row.Children.Add(text);
            panel.Children.Add(row);
        }
        else panel.Children.Add(editor);
        if (block.Text is { } hint)
        {
            var note = Text(hint, 12, "Muted");
            note.Margin = new Thickness(0, 5, 0, 0);
            panel.Children.Add(note);
        }
        return panel;
    }

    private Border RenderMetric(Block block)
    {
        var row = new WrapPanel();
        var value = Text("", 21, "Accent", true);
        value.Margin = new Thickness(0, 0, 12, 3);
        row.Children.Add(value);
        var label = Text(block.Title!, 14, "Muted", true);
        label.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(label);
        _metrics.Add((block, value));
        var card = Card(row, 10);
        card.HorizontalAlignment = HorizontalAlignment.Left;
        card.Tag = block.Id ?? block.Title;
        return card;
    }

    private Expander RenderSection(Block block)
    {
        var content = new StackPanel();
        AddBlocks(content, block.Blocks!);
        var panel = new Expander
        {
            Header = Text(block.Title!, 15, "Ink", true), Content = content, IsExpanded = _designSurface || block.Default == 1,
            Tag = block.Id ?? block.Title
        };
        if (block.Style is { } style && panel.Header is TextBlock label) ApplyTextStyle(label, style);
        AutomationProperties.SetName(panel, block.Title);
        _sections.TryAdd(block.Id ?? block.Title!, panel);
        return panel;
    }

    private Border RenderImage(Block block)
    {
        var body = new StackPanel();
        using var buffer = new MemoryStream(_resources[block.Resource!], false);
        try
        {
            var source = new BitmapImage();
            source.BeginInit();
            source.CacheOption = BitmapCacheOption.OnLoad;
            source.DecodePixelWidth = _designSurface ? 760 : 1450;
            source.StreamSource = buffer;
            source.EndInit();
            source.Freeze();
            var image = new Image { Source = source, MaxHeight = 430, HorizontalAlignment = HorizontalAlignment.Left };
            AutomationProperties.SetName(image, block.Text);
            body.Children.Add(image);
        }
        catch (Exception error) when (error is IOException or NotSupportedException or FormatException)
        {
            body.Children.Add(Text(UiText.Get("NoImage"), 14, "Muted"));
        }
        body.Children.Add(Text(block.Text!, 13, "Muted"));
        return Card(body, 11);
    }

    private FrameworkElement RenderTable(Block block)
    {
        var body = new StackPanel();
        var bar = new WrapPanel { Margin = new Thickness(0, 0, 0, 9) };
        var compare = Action(UiText.Get("Compare"), () => ShowComparison(block));
        compare.ToolTip = UiText.Get("CompareHint");
        ToolTipService.SetShowOnDisabled(compare, true);
        compare.Visibility = block.Compare ? Visibility.Visible : Visibility.Collapsed;
        var title = Text(block.Title!, 20, "Ink", true);
        title.Margin = new Thickness(0, 0, 8, 0);
        title.VerticalAlignment = VerticalAlignment.Center;
        bar.Children.Add(title);
        bar.Children.Add(compare);
        body.Children.Add(bar);
        IReadOnlyList<Field> fields = _session!.Columns(block);
        if (block.Search)
        {
            var search = new TextBox { Text = _session.TableQuery(block), MaxWidth = 300,
                HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 9), Tag = "buscar-" + block.Id };
            AutomationProperties.SetName(search, UiText.Get("SearchTable"));
            search.TextChanged += (_, _) => { _session.SearchTable(block, search.Text); RefreshData(); };
            body.Children.Add(Text(UiText.Get("SearchTable"), 12, "Muted", true, 3));
            body.Children.Add(search);
        }
        if (block.Sort)
        {
            Order[] choices = [new(null, false), ..fields.SelectMany(field =>
                new[] { new Order(field, false), new Order(field, true) })];
            var sort = new ComboBox
            {
                ItemsSource = choices, DisplayMemberPath = "Label", MaxWidth = 290,
                HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 9),
                Tag = "orden-" + block.Id, SelectedIndex = 0
            };
            AutomationProperties.SetName(sort, "Ordenar " + block.Title);
            if (_session.CurrentSort(block) is { } current)
                sort.SelectedItem = choices.First(entry => entry.Field == current.Field && entry.Descending == current.Descending);
            sort.SelectionChanged += (_, _) =>
            {
                if (sort.SelectedItem is Order selected)
                {
                    if (selected.Field is null) _session.ClearSort(block);
                    else _session.Sort(block, selected.Field, selected.Descending);
                    RefreshData();
                }
            };
            body.Children.Add(sort);
        }
        var columns = TableLayout.Columns(fields, block.Compare);
        var rows = new Grid { Tag = block.Id, Width = columns.Sum(column => column.MinimumWidth), ClipToBounds = true };
        foreach (var column in columns)
            rows.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = column.Weight > 0 ? new GridLength(column.Weight, GridUnitType.Star) : new GridLength(column.MinimumWidth),
                MinWidth = column.MinimumWidth
            });
        var scrolling = new ScrollViewer
        {
            Content = Card(rows, 0), HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, ClipToBounds = true
        };
        double minimumWidth = rows.Width;
        scrolling.SizeChanged += (_, args) => rows.Width = Math.Max(minimumWidth, args.NewSize.Width - 2);
        body.Children.Add(scrolling);
        var pager = new WrapPanel { Margin = new Thickness(0, 7, 0, 0) };
        var label = Text("", 12, "Muted");
        label.VerticalAlignment = VerticalAlignment.Center;
        label.Margin = new Thickness(0, 0, 8, 0);
        var previous = new Button { Content = UiText.Get("Previous"), Margin = new Thickness(0, 0, 6, 0) };
        var next = new Button { Content = UiText.Get("Next") };
        var model = new TableView(block, rows, compare, label, previous, next);
        previous.Click += (_, _) => { model.PageIndex--; RenderRows(model); };
        next.Click += (_, _) => { model.PageIndex++; RenderRows(model); };
        pager.Children.Add(label);
        pager.Children.Add(previous);
        pager.Children.Add(next);
        body.Children.Add(pager);
        _tables.Add(model);
        return body;
    }

    private void RefreshData()
    {
        foreach (var redraw in _liveRefresh) redraw();
        _sounds.Refresh();
        if (!_designSurface) UpdateSoundIcon();
        foreach (var binding in _metrics) binding.Value.Text = _session!.Measure(binding.Model);
        foreach (TableView table in _tables) RenderRows(table);
    }

    private void RenderRows(TableView view)
    {
        Block table = view.Model;
        IReadOnlyList<VisibleRow> rows = _session!.Visible(table);
        IReadOnlyList<Field> columns = _session.Columns(table);
        view.Rows.Children.Clear();
        view.Rows.RowDefinitions.Clear();
        var layout = TableLayout.Columns(columns, table.Compare);
        int header = AddTableRow(view.Rows, CssBrush(table.Style?.TableHeaderBackground) ?? BrushOf("Soft"));
        for (int i = 0; i < layout.Length; i++)
            AddTableCell(view.Rows, Text(layout[i].Heading, 12, "Muted", true), header, i);
        int lastPage = Math.Max(0, (rows.Count - 1) / PageSize);
        view.PageIndex = Math.Clamp(view.PageIndex, 0, lastPage);
        int start = view.PageIndex * PageSize;
        view.PageLabel.Text = lastPage == 0 ? "" : $"{start + 1}–{Math.Min(start + PageSize, rows.Count)} de {rows.Count}";
        view.Previous.IsEnabled = view.PageIndex > 0;
        view.Next.IsEnabled = view.PageIndex < lastPage;
        if (view.Next.Parent is FrameworkElement pager)
            pager.Visibility = lastPage == 0 ? Visibility.Collapsed : Visibility.Visible;
        foreach (VisibleRow row in rows.Skip(start).Take(PageSize))
        {
            int rowIndex = AddTableRow(view.Rows, BrushOf("Paper"), row);
            for (int i = 0; i < columns.Count; i++)
                AddTableCell(view.Rows, Text(ReaderSession.Display(row.Value(columns[i].Id), columns[i]), 13, "Ink", i == 0), rowIndex, i);
            if (table.Compare)
            {
                var checkbox = new CheckBox { IsChecked = _session.IsSelected(table, row.Index), Tag = row.Index,
                    Cursor = Cursors.Hand };
                AutomationProperties.SetName(checkbox, UiText.Get("SelectToCompare") + RowTitle(table, row));
                checkbox.Click += (_, _) =>
                {
                    _session.Select(table, row.Index, checkbox.IsChecked == true);
                    UpdateCompare(view);
                };
                AddTableCell(view.Rows, checkbox, rowIndex, columns.Count);
            }
            AddTableCell(view.Rows, Action(UiText.Get("View"), () => ShowDetail(table, row), row.Index), rowIndex, layout.Length - 1);
        }
        if (rows.Count == 0)
        {
            var text = Text(UiText.Get("NoRows"), 14, "Muted");
            Grid.SetColumnSpan(text, layout.Length);
            AddTableCell(view.Rows, text, AddTableRow(view.Rows, BrushOf("Paper")), 0);
        }
        UpdateCompare(view);
    }

    private void UpdateCompare(TableView table)
    {
        int count = _session!.Selected(table.Model).Count;
        table.Compare.Content = (count == 0 ? UiText.Get("Compare") : UiText.Format("ComparisonCount", count))+_session.HiddenSelection(table.Model);
        table.Compare.IsEnabled = count >= 2;
    }

    private void ShowDetail(Block table, VisibleRow row, bool push = true)
    {
        var body = PageBody(RowTitle(table, row));
        body.Children.Insert(0, BackButton());
        body.Children.Add(Text(table.Title!, 14, "Muted", bottom: 10));
        var fields = new StackPanel();
        foreach (Field field in _session!.Columns(table).Concat(_session.DetailFields(table)).DistinctBy(f=>f.Id))
        {
            fields.Children.Add(Text(field.Label, 12, "Muted", true, 2));
            fields.Children.Add(Text(ReaderSession.Display(row.Value(field.Id), field), 15, bottom: 11));
            if (_session.CellTrace(table,row,field) is {Length:>0} trace)
                fields.Children.Add(new Expander {Header=UiText.Format("LiveTraceField",field.Label),Content=Text(trace,14)});
        }
        body.Children.Add(Card(fields, 14));
        if (push) Push();
        Show(body, () => ShowDetail(table, row, push: false));
    }

    private string RowTitle(Block table, VisibleRow row)
    {
        Field field = _session!.Columns(table)[0];
        return ReaderSession.Display(row.Value(field.Id), field);
    }

    private void ShowComparison(Block table, bool push = true)
    {
        var body = PageBody(UiText.Get("Comparison"));
        body.Children.Insert(0, BackButton());
        body.Children.Add(Text(table.Title!, 14, "Muted", bottom: 12));
        IReadOnlyList<VisibleRow> rows = _session!.Selected(table);
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(154) });
        foreach (var row in rows) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
        ComparisonCell(grid, 0, 0, Text(UiText.Get("Field"), 13, "Accent", true));
        for (int index = 0; index < rows.Count; index++)
        {
            VisibleRow row = rows[index];
            var heading = new StackPanel();
            heading.Children.Add(Text(RowTitle(table, row), 16, "Ink", true, 6));
            heading.Children.Add(Action(UiText.Get("ViewDetails"), () => ShowDetail(table, row)));
            ComparisonCell(grid, 0, index + 1, heading);
        }
        Field[] fields = _session.ComparisonFields(table);
        for (int i = 0; i < fields.Length; i++)
        {
            Field field = fields[i];
            ComparisonCell(grid, i + 1, 0, Text(field.Label, 13, "Muted", true));
            for (int j = 0; j < rows.Count; j++)
                ComparisonCell(grid, i + 1, j + 1, Text(ReaderSession.Display(rows[j].Value(field.Id), field), 14));
        }
        Border comparison = Card(grid, 0);
        comparison.HorizontalAlignment = HorizontalAlignment.Left;
        body.Children.Add(new ScrollViewer { Content = comparison, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled });
        if (push) Push();
        Show(body, () => ShowComparison(table, push: false));
    }

    private void ComparisonCell(Grid grid, int row, int column, FrameworkElement content)
    {
        if (grid.RowDefinitions.Count == row) grid.RowDefinitions.Add(new RowDefinition());
        var cell = new Border
        {
            Background = BrushOf(row == 0 ? "Soft" : "Paper"), BorderBrush = BrushOf("Line"),
            BorderThickness = new Thickness(column == 0 ? 0 : 1, row == 0 ? 0 : 1, 0, 0),
            Padding = new Thickness(9), Child = content
        };
        Grid.SetRow(cell, row);
        Grid.SetColumn(cell, column);
        grid.Children.Add(cell);
    }

    private void ShowSearch(bool focus, bool resetHistory = true)
    {
        if (resetHistory) _history.Clear();
        var body = PageBody(UiText.Get("SearchDocument"));
        var input = new TextBox { Text = _query, Tag = "busqueda", Margin = new Thickness(0, 0, 0, 9) };
        AutomationProperties.SetName(input, UiText.Get("SearchText"));
        body.Children.Add(input);
        var list = new StackPanel { Tag = "coincidencias" };
        body.Children.Add(list);
        void Present()
        {
            _query = input.Text;
            list.Children.Clear();
            if (string.IsNullOrWhiteSpace(_query))
            {
                list.Children.Add(Text(UiText.Get("SearchHint"), 14, "Muted"));
                return;
            }
            IReadOnlyList<Match> matches = _session!.Search(_query);
            list.Children.Add(Text(matches.Count switch
            {
                0 => UiText.Get("NoMatches"),
                1 => UiText.Get("OneMatch"),
                _ => UiText.Format("Matches", matches.Count)
            }, 13, "Muted", bottom: 8));
            const int batchSize = 40;
            int displayed = 0;
            void ShowBatch()
            {
                foreach (Match match in matches.Skip(displayed).Take(batchSize))
                {
                    var item = new StackPanel();
                    item.Children.Add(Text(string.Join(" / ", new[] { match.PageTitle, match.Section }.Where(x => x is not null)),
                        14, "Ink", true, 4));
                    item.Children.Add(Text(match.Excerpt, 14, bottom: 7));
                    item.Children.Add(Action(UiText.Get("GoToMatch"), () => ShowMatch(match), match));
                    var card = Card(item, 10);
                    card.Margin = new Thickness(0, 0, 0, 7);
                    list.Children.Add(card);
                }
                displayed += batchSize;
                if (displayed < matches.Count)
                {
                    var more = new Button { Content = UiText.Get("MoreMatches"), HorizontalAlignment = HorizontalAlignment.Left };
                    more.Click += (_, _) => { list.Children.Remove(more); ShowBatch(); };
                    list.Children.Add(more);
                }
            }
            ShowBatch();
        }
        input.TextChanged += (_, _) => Present();
        Present();
        Show(body, () => ShowSearch(false, resetHistory: false));
        if (focus) input.Focus();
    }

    private void ShowMatch(Match match)
    {
        Document document = _document!;
        if (match.Row is int index)
        {
            Block table = document.AllBlocks().First(block => block.Id == match.TableId);
            ShowDetail(table, new VisibleRow(index, _session!.Data(table).Rows[index]));
            return;
        }
        ShowPage(document.Pages.First(page => page.Id == match.PageId), true);
        if (_sections.TryGetValue(match.TableId ?? match.Section ?? "", out Expander? target))
        {
            for (DependencyObject? node = target; node is not null; node = LogicalTreeHelper.GetParent(node))
                if (node is Expander section) section.IsExpanded = true;
            Dispatcher.BeginInvoke(() => target.BringIntoView(), System.Windows.Threading.DispatcherPriority.Loaded);
        }
    }

    private void Follow(Block link)
    {
        if (link.Page is not null)
            ShowPage(_document!.Pages.First(page => page.Id == link.Page), true);
        else
        {
            if (!ExternalDestination.TryCreate(link.Url, out var destination))
            {
                ShowError(UiText.Get("ExternalBlocked"));
                return;
            }
            bool approved = ConfirmLink?.Invoke(destination) ??
                MessageBox.Show(Window.GetWindow(this), destination.Warning, UiText.Get("ExternalOpen"),
                    MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel) == MessageBoxResult.OK;
            if (!approved) return;
            try { _openExternalLink(destination.Address.AbsoluteUri); }
            catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
            { ShowError(UiText.Get("BrowserOpenFailed")); }
        }
    }

    private static void OpenInBrowser(string url) =>
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    private readonly PageSounds _sounds = new();
    private void AttachSounds()
    {
        if (_session?.HasSounds != true)
        {
            _sounds.Dispose();
            MuteInFocus.Visibility = SoundToggle.Visibility = Visibility.Collapsed;
            return;
        }
        var page = _document!.Pages.First(p => p.Id == _session.PageId);
        _sounds.Attach(_session, page, (block, loop) =>
            PageRecording.Play(_resources[block.Resource!], loop, () => ShowError(UiText.Get("AudioPlaybackFailed"))));
        UpdateSoundIcon();
        _sounds.Refresh();
    }

    private void ToggleSound(object sender, RoutedEventArgs e)
    {
        _sounds.Toggle();
        UpdateSoundIcon();
    }

    private void UpdateSoundIcon()
    {
        SoundToggle.Visibility = _sounds.HasVisibleCue ? Visibility.Visible : Visibility.Collapsed;
        MuteInFocus.Content = SoundToggle.Content = _sounds.Icon;
        MuteInFocus.ToolTip = _sounds.Label;
        AutomationProperties.SetName(MuteInFocus,_sounds.Label);
        MuteInFocus.Visibility = _focused && _sounds.HasVisibleCue ? Visibility.Visible : Visibility.Collapsed;
        SoundToggle.ToolTip = _sounds.Label;
        AutomationProperties.SetName(SoundToggle, _sounds.Label);
    }

    private void Show(FrameworkElement element, Action rebuild)
    {
        if (!ReferenceEquals(element, _readingPage))
        {
            ReadingArea.MaxWidth = 1460;
            HistoryButton.Visibility = Visibility.Collapsed;
            _sounds.Dispose();
            MuteInFocus.Visibility = SoundToggle.Visibility = Visibility.Collapsed;
        }
        _rebuild = rebuild;
        ContentHost.Content = element;
        Scroll.ScrollToTop();
    }

    private void Push() => _history.Push(new Screen((FrameworkElement)ContentHost.Content, Scroll.VerticalOffset,
        _tables.ToArray(), _metrics.ToArray(), _sections.ToArray(), _rebuild, UiText.Culture.Name));
    private Button BackButton()
    {
        var button = Action(UiText.Get("Back"), Back);
        button.Margin = new Thickness(0, 0, 0, 14);
        return button;
    }
    private void Back()
    {
        if (!_history.TryPop(out Screen? previous)) return;
        _tables.Clear();
        _tables.AddRange(previous.Tables);
        _metrics.Clear();
        _liveRefresh.Clear();
        _metrics.AddRange(previous.Metrics);
        _sections.Clear();
        foreach (var section in previous.Sections) _sections.Add(section.Key, section.Value);
        _rebuild = previous.Rebuild;
        if (_rebuild is { } rebuild)
        {
            rebuild();
            if (_document?.Live == null && previous.Language == UiText.Culture.Name)
            {
                foreach (var table in _tables)
                    if (previous.Tables.FirstOrDefault(old => ReferenceEquals(old.Model, table.Model)) is { } saved)
                    {
                        table.PageIndex = saved.PageIndex;
                        RenderRows(table);
                    }
                foreach (var (key, saved) in previous.Sections)
                    if (_sections.TryGetValue(key, out var section)) section.IsExpanded = saved.IsExpanded;
            }
        }
        else
        {
            ContentHost.Content = previous.Content;
            RefreshData();
        }
        Dispatcher.BeginInvoke(() => Scroll.ScrollToVerticalOffset(previous.ScrollOffset),
            System.Windows.Threading.DispatcherPriority.Loaded);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (_document != null && (e.Key == Key.F11 || (e.Key == Key.Escape && _focused)))
        {
            SetFocusMode(!_focused);
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Escape && _history.Count > 0) { Back(); e.Handled = true; }
    }

    internal void Licenses_Click(object sender, RoutedEventArgs args)
    {
        using var stream = typeof(DocumentView).Assembly.GetManifestResourceStream("Documentos.Viewer.ThirdPartyNotices.txt");
        if (stream is null) return;
        using var reader = new StreamReader(stream);
        using var attachmentNotices = new StreamReader(typeof(DocumentView).Assembly
            .GetManifestResourceStream("Dinter.AttachmentNotices.txt")!);
        string notices = reader.ReadToEnd() + Environment.NewLine + Environment.NewLine + attachmentNotices.ReadToEnd();
        new Window
        {
            Owner = Window.GetWindow(this), Title = UiText.Get("ThirdPartyLicences"), Width = 690, Height = 530,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new TextBox { Text = notices, IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(11) }
        }.ShowDialog();
    }

    private StackPanel PageBody(string heading, string? foreground = null)
    {
        var content = new StackPanel();
        var title = new TextBlock { Text = heading, Style = (Style)FindResource("Heading") };
        if (foreground != null) title.Foreground = CssBrush(foreground);
        content.Children.Add(title);
        return content;
    }

    private Brush BrushOf(string key) => (Brush)FindResource(key);
    private Border Card(UIElement content, int padding) =>
        new() { Background = BrushOf("Paper"), BorderBrush = BrushOf("Line"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8), Padding = new Thickness(padding), Child = content };
    private TextBlock Text(string text, int size, string color = "Ink", bool bold = false, double bottom = 0) =>
        new() { Text = text, FontSize = size, Foreground = BrushOf(color),
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, bottom) };
    private static Button Action(string label, Action click, object? tag = null)
    {
        var button = new Button { Content = label, Tag = tag, HorizontalAlignment = HorizontalAlignment.Left };
        button.Click += (_, _) => click();
        return button;
    }

    private int AddTableRow(Grid grid, Brush background, VisibleRow? row = null)
    {
        int index = grid.RowDefinitions.Count;
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var stripe = new Border { Background = background, Tag = row, IsHitTestVisible = false,
            BorderThickness = new Thickness(0, index == 0 ? 0 : 1, 0, 0), BorderBrush = BrushOf("Line") };
        Grid.SetRow(stripe, index);
        Grid.SetColumnSpan(stripe, grid.ColumnDefinitions.Count);
        grid.Children.Add(stripe);
        return index;
    }

    private static void AddTableCell(Grid grid, FrameworkElement element, int row, int column)
    {
        Grid.SetRow(element, row);
        Grid.SetColumn(element, column);
        element.VerticalAlignment = VerticalAlignment.Center;
        element.Margin = new Thickness(9, 7, 7, 7);
        grid.Children.Add(element);
    }

    private sealed record Order(Field? Field, bool Descending)
    {
        public string Label => Field is null ? UiText.Get("OriginalOrder") : UiText.Format(Descending ? "OrderDescending" : "OrderAscending", Field.Label);
    }
}
