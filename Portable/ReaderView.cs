using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Documentos;

namespace Dinter.Portable;

public sealed partial class ReaderView : UserControl, IDisposable
{
    private const string Ink = "#17352E";
    private const string Green = "#215747";
    private const string Paper = "#F5F6F1";
    private readonly Avalonia.Threading.DispatcherTimer _settled=new() {Interval=TimeSpan.FromMilliseconds(400)};
    private Control? _readingPage;
    private readonly StackPanel _body = new() { Spacing = 11, Margin = new Thickness(18), MaxWidth = 1150 };
    private readonly WrapPanel _navigation = new() { Margin = new Thickness(16, 8) };
    private readonly TextBlock _notice = Text("", 14, "#A32F35");
    private readonly ScrollViewer _scroll = new() { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
    private readonly List<Action> _refresh = [];
    private readonly Stack<Page> _history = new();
    private readonly List<Bitmap> _bitmaps = [];
    private readonly List<string> _temporaryMediaFiles = [];
    private readonly Func<byte[],byte[],bool,byte[]>? _protectNotes;
    private readonly Func<byte[], IDisposable?>? _playAudio;
    private readonly Func<YouTubeVideo, string, Task<bool>>? _playYouTube;
    private readonly Func<string, bool>? _playLocalVideo;
    private IDisposable? _playingAudio;
    private readonly Bitmap? _brandIcon;
    private readonly Button _open;
    private readonly Button _language;
    private Action? _renderScreen;
    private PublishedDocument? _interactive;
    private ReaderSession? _session;
    private Page? _page;
    private bool _busy;
    private bool _disposed;
    private Func<Block, Control, Control>? _designerFrame;
    internal Func<IStorageFile, Task>? OpenInWorkspace { get; set; }
    internal PublishedDocument? Publication => _interactive;

    internal void ShowPublication(PublishedDocument publication, string? page = null, bool remember = false)
    {
        _interactive = publication;
        _history.Clear();
        _session = new ReaderSession(publication.Definition);
        if (remember) _session.AttachMemory(publication.Resources,protect:_protectNotes);
        page ??= _session.PageId;
        ShowPage(publication.Definition.Pages.FirstOrDefault(item => item.Id == page) ?? publication.Definition.Pages[0]);
    }

    internal Control DesignPage(PublishedDocument publication, Page page, Func<Block, Control, Control> frame)
    {
        _interactive = publication;
        _session = new ReaderSession(publication.Definition);
        _refresh.Clear();
        _designerFrame = frame;
        try
        {
            var body = new StackPanel { Spacing = 9 };
            if (!page.HideTitle) body.Children.Add(Text(page.Title, 23, bold: true));
            foreach (var block in page.Blocks) body.Children.Add(Render(block));
            Refresh();
            return Styled(body, DocumentPresentation.PageStyle(publication.Definition, page));
        }
        finally { _designerFrame = null; }
    }

    public ReaderView(Func<byte[], IDisposable?>? playAudio = null,
        Func<YouTubeVideo, string, Task<bool>>? playYouTube = null, Func<string, bool>? playLocalVideo = null,
        Func<byte[],byte[],bool,byte[]>? protectNotes = null)
    {
        _protectNotes=protectNotes;
        _playAudio = playAudio;
        _playYouTube = playYouTube;
        _playLocalVideo = playLocalVideo;
        var header = new DockPanel { LastChildFill = true };
        _open = Button(UiText.OpenDocument, async () => await PickAsync());
        _open.Classes.Add("primary");
        DockPanel.SetDock(_open, Dock.Right);
        header.Children.Add(_open);
        _language = new Button { Margin = new Thickness(0, 0, 8, 0) };
        _language.Classes.Add("reader");
        DockPanel.SetDock(_language, Dock.Right);
        header.Children.Add(_language);
        LocalizeHeader();
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10,
            VerticalAlignment = VerticalAlignment.Center };
        using Stream? icon = typeof(ReaderView).Assembly.GetManifestResourceStream("Dinter.Icon.png");
        if (icon is not null)
        {
            _brandIcon = new Bitmap(icon);
            brand.Children.Add(new Image { Source = _brandIcon, Width = 32, Height = 32 });
        }
        var productName = Text("Dinter", 25, "#FFFFFF", true);
        productName.VerticalAlignment = VerticalAlignment.Center;
        brand.Children.Add(productName);
        header.Children.Add(brand);
        var banner = new Border { Background = Brush("#102C25"), Padding = new Thickness(18, 14), Child = header };
        _notice.Margin = new Thickness(18, 0, 18, 9);
        _notice.IsVisible = false;
        _scroll.Content = _body;
        _settled.Tick+=(_,_)=> { _settled.Stop(); _session?.SaveProgress(); };
        _scroll.ScrollChanged+=(_,e)=> {
            if (_session?.HasMemory!=true || _readingPage==null || e.OffsetDelta.Y==0) return;
            _session.ScrollPosition(_scroll.Offset.Y);
            _settled.Stop(); _settled.Start();
        };
        var root = new DockPanel { Background = Brush(Paper) };
        foreach (Control strip in new Control[] { banner, _navigation, _notice })
        {
            DockPanel.SetDock(strip, Dock.Top);
            root.Children.Add(strip);
        }
        root.Children.Add(_scroll);
        Content = root;
        ShowWelcome();
        ReaderLanguage.Current.PropertyChanged += LanguageChanged;
    }

    private void LocalizeHeader()
    {
        _open.Content = UiText.OpenDocument;
        _language.Content = UiText.Get("Language");
        Avalonia.Automation.AutomationProperties.SetName(_language, UiText.Get("InterfaceLanguage"));
        var menu = new MenuFlyout();
        foreach (var option in ReaderLanguage.Current.Options)
        {
            var choice = new MenuItem { Header = option.Code == ReaderLanguage.Current.Code ? $"✓  {option.Label}" : option.Label };
            choice.Click += (_, _) => SetLanguage(option.Code);
            menu.Items.Add(choice);
        }
        _language.Flyout = menu;
    }

    private void SetLanguage(string code)
    {
        ReaderLanguage.Current.Code = code;
    }

    private void LanguageChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName != nameof(ReaderLanguage.Code)) return;
        LocalizeHeader();
        var offset = _scroll.Offset;
        _renderScreen?.Invoke();
        Avalonia.Threading.Dispatcher.UIThread.Post(() => _scroll.Offset = offset, Avalonia.Threading.DispatcherPriority.Loaded);
    }

    private void ShowWelcome()
    {
        ResetBody();
        _renderScreen = ShowWelcome;
        _body.Children.Add(new Border
        {
            Background = Brush("#FFFFFF"), BorderBrush = Brush("#D5E0DB"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(22), Padding = new Thickness(24),
            Child = new StackPanel { Spacing = 8, Children =
                { Text(UiText.Get("OpenInteractive"), 29, bold: true), Text(UiText.Get("ChooseDevice"), 16, "#49645B") } }
        });
    }

    internal async Task PickAsync()
    {
        if (_busy || TopLevel.GetTopLevel(this)?.StorageProvider is not { CanOpen: true } picker) return;
        var type = new FilePickerFileType(UiText.Get("DinterFile"))
        {
            Patterns = [$"*{Contract.Extension}", $"*{Contract.LegacyExtension}"], MimeTypes = ["application/vnd.dinter.document"],
            AppleUniformTypeIdentifiers = ["app.dinter.document"]
        };
        try
        {
            var files = await picker.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = UiText.Get("OpenDocument"), FileTypeFilter = [type, FilePickerFileTypes.All], AllowMultiple = false
            });
            if (files.FirstOrDefault() is { } file)
            {
                if (OpenInWorkspace is { } open) await open(file);
                else await OpenFileAsync(file);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
        { Notice(error.Message); }
    }

    internal async Task<bool> OpenFileAsync(IStorageFile file)
    {
        using (file) return await OpenAsync(file.Name, file.OpenReadAsync);
    }

    internal Task<bool> OpenPathAsync(string path) => OpenAsync(Path.GetFileName(path),
        () => Task.FromResult<Stream>(File.OpenRead(path)));

    private async Task<bool> OpenAsync(string name, Func<Task<Stream>> getStream)
    {
        if (_busy || _disposed) return false;
        if (!Contract.IsDocumentPath(name))
        { Notice(UiText.Get("ChooseDinter")); return false; }
        _busy = true;
        _notice.IsVisible = false;
        var local = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}{Contract.Extension}");
        try
        {
            using (Stream input = await getStream())
            await using (var output = File.Create(local))
            {
                byte[] buffer = new byte[65536];
                while (await input.ReadAsync(buffer) is > 0 and var count)
                {
                    if (output.Length + count > Package.MaxArchiveBytes)
                        throw new InvalidDataException(UiText.Get("FileTooLarge"));
                    await output.WriteAsync(buffer.AsMemory(0, count));
                }
            }
            var publication = await Task.Run(() => Package.Open(local));
            if (_disposed) return false;
            ShowPublication(publication, remember: true);
            return true;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or ArgumentException)
        { Notice(error.Message); return false; }
        finally
        {
            File.Delete(local);
            _busy = false;
        }
    }

    private void Notice(string text)
    {
        _notice.Text = text;
        _notice.IsVisible = true;
    }

    private void ResetBody()
    {
        StopAudio();
        _readingPage=null;
        _body.Children.Clear();
        foreach (Bitmap bitmap in _bitmaps) bitmap.Dispose();
        _bitmaps.Clear();
        _refresh.Clear();
        _scroll.Offset = default;
        _notice.IsVisible = false;
    }

    private void ShowPage(Page page)
    {
        ResetBody();
        _page = page;
        _renderScreen = () => ShowPage(page);
        BuildPageNavigation(page);
        var blocks = new StackPanel { Spacing = 10 };
        _session!.Visit(page.Id);
        if (_session.HasMemory) blocks.Children.Add(ReadingTools(page));
        if (!page.HideTitle) blocks.Children.Add(Text(page.Title, 29, bold: true));
        foreach (Block block in page.Blocks) blocks.Children.Add(Render(block));
        var content=Styled(blocks,_session!.ReadingPageStyle(page));
        var host=new LayoutTransformControl { Child=content,LayoutTransform=new ScaleTransform(_session.Zoom,_session.Zoom) };
        _body.Children.Add(host);
        _readingPage=host;
        double offset=_session.Offset;
        if (offset>0) Avalonia.Threading.Dispatcher.UIThread.Post(()=> {
            if (ReferenceEquals(_readingPage,host)) _scroll.Offset=new Vector(0,offset);
        },Avalonia.Threading.DispatcherPriority.Loaded);
    }

    private void BuildPageNavigation(Page page)
    {
        _navigation.Children.Clear();
        if (_history.Count > 0)
        {
            var back = Button(UiText.Get("Back"), () => ShowPage(_history.Pop()));
            back.Margin = new Thickness(0, 0, 10, 4);
            _navigation.Children.Add(back);
        }
        Page[] pages = _interactive!.Definition.Pages;
        if (pages.Length > 1)
            _navigation.Children.Add(Choose(pages.Select(item => item.Title).ToArray(), Array.IndexOf(pages, page), selected =>
            {
                if (!ReferenceEquals(page, pages[selected]))
                {
                    _history.Clear();
                    ShowPage(pages[selected]);
                }
            }));
        _navigation.Children.Add(Button(UiText.Get("Search"), () => ShowSearch()));
    }

    private void Navigate(string id)
    {
        if (_page is not null) _history.Push(_page);
        ShowPage(_interactive!.Definition.Pages.Single(page => page.Id == id));
    }

    private void ShowSearch(string initialQuery = "")
    {
        ResetBody();
        var query = new TextBox { Watermark = UiText.Get("SearchPrompt"), Text = initialQuery };
        _renderScreen = () => ShowSearch(query.Text ?? "");
        if (_page is { } page) BuildPageNavigation(page);
        var results = new StackPanel { Spacing = 6 };
        void Find()
        {
            results.Children.Clear();
            foreach (Match hit in _session!.Search(query.Text ?? "").Take(200))
                results.Children.Add(Button($"{hit.PageTitle} · {hit.Excerpt}", () => Navigate(hit.PageId)));
            if (results.Children.Count == 0) results.Children.Add(Text(UiText.Get("NoMatches")));
        }
        query.KeyDown += (_, args) => { if (args.Key == Key.Enter) Find(); };
        _body.Children.Add(Text(UiText.Get("SearchDocument"), 24, bold: true));
        _body.Children.Add(query);
        _body.Children.Add(Button(UiText.Get("Search"), Find));
        _body.Children.Add(results);
        if (!string.IsNullOrWhiteSpace(initialQuery)) Find();
        query.Focus();
    }

    internal void SuspendPlayback() => StopAudio();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _settled.Stop();
        _session?.SaveProgress();
        OpenInWorkspace = null;
        ReaderLanguage.Current.PropertyChanged -= LanguageChanged;
        _brandIcon?.Dispose();
        foreach (string file in _temporaryMediaFiles)
        {
            try { File.Delete(file); }
            catch (IOException) { }
        }
        ResetBody();
    }
}
