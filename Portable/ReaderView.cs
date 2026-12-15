using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Controls.Primitives;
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
    private readonly PageSounds _sounds = new();
    private readonly Border _externalPrompt = new() { IsVisible = false, Padding = new Thickness(12),
        Background = Brush(Paper), VerticalAlignment = VerticalAlignment.Top };
    private readonly Func<byte[], bool, IDisposable?>? _soundPlayer;
    private readonly Button _speaker = new()
    {
        HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
        Padding = new Thickness(10), Margin = new Thickness(0,0,16,10), Width = 44, Height = 44,
        Opacity = .5, CornerRadius = new CornerRadius(22), IsVisible = false
    };
    private readonly Bitmap? _brandIcon;
    internal Action? EditAction, ChromeChanged, CloseAction;
    internal bool FocusedReading => _restore.IsVisible;
    private readonly Border _welcomeBanner;
    private readonly Button _restore = new() { Content="↙", Opacity=.45, IsVisible=false,
        VerticalAlignment=VerticalAlignment.Top, HorizontalAlignment=HorizontalAlignment.Right, Margin=new Thickness(10) };
    private readonly Dictionary<string,Control> _anchors = new();
    private bool _flow;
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
        _session.IndexDesignPage(page);
        _designerFrame = frame;
        try
        {
            var body = new StackPanel { Spacing = 9 };
            var pageStyle = _session.ReadingPageStyle(page);
            if (!page.HideTitle) body.Children.Add(Text(page.Title, 23, pageStyle?.Foreground ?? Ink, bold: true));
            foreach (var block in page.Blocks) body.Children.Add(Render(block));
            Refresh();
            return Styled(body, pageStyle);
        }
        finally { _designerFrame = null; }
    }

    public ReaderView(Func<byte[], IDisposable?>? playAudio = null,
        Func<YouTubeVideo, string, Task<bool>>? playYouTube = null, Func<string, bool>? playLocalVideo = null,
        Func<byte[],byte[],bool,byte[]>? protectNotes = null, Func<byte[], bool, IDisposable?>? soundPlayer = null)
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
        var banner = _welcomeBanner = new Border { Background = Brush("#102C25"), Padding = new Thickness(18, 14), Child = header };
        _notice.Margin = new Thickness(18, 0, 18, 9);
        _notice.IsVisible = false;
        _scroll.Content = _body;
        SizeChanged += (_,_)=>FitReadingMargin();
        _settled.Tick+=(_,_)=> { _settled.Stop(); _session?.SaveProgress(); };
        _scroll.ScrollChanged += (_,_) => ObservePassages();
        _restore.Click += (_,_) => SetFocusMode(false);
        ToolTip.SetTip(_restore,UiText.Get("ReadingFocus"));
        KeyDown += (_,args) => {
            if (_readingPage != null && (args.Key == Key.F11 || (args.Key == Key.Escape && FocusedReading)))
            { SetFocusMode(!FocusedReading); args.Handled = true; }
        };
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
        _soundPlayer = soundPlayer;
        _speaker.Click += (_, _) => { _sounds.Toggle(); UpdateSpeaker(); };
        _speaker.PointerEntered += (_, _) => _speaker.Opacity = 1;
        _speaker.PointerExited += (_, _) => _speaker.Opacity = _speaker.IsFocused ? 1 : .5;
        _speaker.GotFocus += (_, _) => _speaker.Opacity = 1;
        _speaker.LostFocus += (_, _) => _speaker.Opacity = .5;
        DetachedFromVisualTree += (_, _) => SuspendPlayback();
        AttachedToVisualTree += (_, _) =>
        {
            if (_readingPage == null || _page == null) return;
            AttachSounds(_page);
            Avalonia.Threading.Dispatcher.UIThread.Post(ObservePassages,Avalonia.Threading.DispatcherPriority.Loaded);
        };
        root.Children.Add(new Grid { Children = { _scroll, _speaker, _restore, _externalPrompt } });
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
        _welcomeBanner.IsVisible = true;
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
            Patterns = [$"*{Contract.Extension}", $"*{Contract.LegacyExtension}", "*.zip"], MimeTypes = ["application/vnd.dinter.document", "application/zip"],
            AppleUniformTypeIdentifiers = ["app.dinter.document", "public.zip-archive"]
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
        if (!DocumentDelivery.CanOpen(name))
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
            var publication = await Task.Run(() => DocumentDelivery.Open(local, name));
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

    private void ResetBody(bool leaving = true)
    {
        StopAudio();
        if (leaving) { _sounds.Dispose(); _speaker.IsVisible = false; }
        _externalPrompt.IsVisible = false;
        _externalPrompt.Child = null;
        _anchors.Clear();
        _body.MaxWidth=1150;
        _readingPage=null;
        _body.Children.Clear();
        foreach (Bitmap bitmap in _bitmaps) bitmap.Dispose();
        _bitmaps.Clear();
        _refresh.Clear();
        _scroll.Offset = default;
        _notice.IsVisible = false;
    }

    private void UpdateSpeaker()
    {
        _speaker.IsVisible = _sounds.HasVisibleCue && _soundPlayer != null;
        FitReadingMargin();
        // Vector paths keep the control readable without an emoji font.
        var symbol = "M2,9 H6 L12,4 V20 L6,15 H2 Z " + (_sounds.Enabled
            ? "M14,8 Q19,12 14,16 L14,14 Q16,12 14,10 Z M16,4 Q26,12 16,20 L16,18 Q23,12 16,6 Z"
            : "M15,8 L18,11 L21,8 L22,9 L19,12 L22,15 L21,16 L18,13 L15,16 L14,15 L17,12 L14,9 Z");
        _speaker.Content = new PathIcon { Data = Geometry.Parse(symbol), Width = 20, Height = 20 };
        ToolTip.SetTip(_speaker, _sounds.Label);
        Avalonia.Automation.AutomationProperties.SetName(_speaker, _sounds.Label);
    }

    public void ReportAudioFailure(IDisposable track) =>
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (_sounds.ReleaseFailedTrack(track)) Notice(UiText.Get("AudioPlaybackFailed"));
        });

    private void AttachSounds(Page page)
    {
        if (!_session!.HasSounds || _soundPlayer == null)
        {
            _sounds.Dispose();
            UpdateSpeaker();
            return;
        }
        _sounds.Attach(_session, page, (block, loop) =>
        {
            var playing = _soundPlayer!(_interactive!.Resources[block.Resource!], loop);
            if (playing == null) Notice(UiText.Get("AudioPlaybackFailed"));
            return playing;
        });
        UpdateSpeaker();
        _sounds.Refresh();
    }

    private void ShowPage(Page page)
    {
        ResetBody(leaving: false);
        _page = page;
        _renderScreen = () => ShowPage(page);
        _welcomeBanner.IsVisible = false;
        _flow = DocumentPresentation.ReadingColumn(page);
        _body.MaxWidth = _flow ? page.Style?.MaxWidth ?? 720 : 1150;
        BuildPageNavigation(page);
        var blocks = new StackPanel { Spacing = 10 };
        _session!.Visit(page.Id);
        AttachSounds(page);
        FitReadingMargin();
        var pageStyle = _session.ReadingPageStyle(page);
        if (!page.HideTitle) blocks.Children.Add(Text(page.Title, 29, pageStyle?.Foreground ?? Ink, bold: true));
        foreach (Block block in page.Blocks)
        {
            var visual = Render(block);
            if (block.Type=="text" && block.Id!=null) _anchors[block.Id]=visual;
            blocks.Children.Add(visual);
        }
        if (DocumentPresentation.NextPage(_interactive!.Definition,page) is { } next)
            blocks.Children.Add(Button(UiText.Get("ReadingNext")+"   →",()=>Navigate(next.Id)));
        var content=Styled(blocks, pageStyle);
        var host=new LayoutTransformControl { Child=content,LayoutTransform=new ScaleTransform(_session.Zoom,_session.Zoom) };
        _body.Children.Add(host);
        _readingPage=host;
        Avalonia.Threading.Dispatcher.UIThread.Post(ObservePassages,Avalonia.Threading.DispatcherPriority.Loaded);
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
        Button Tool(string icon,string title,Action click)
        {
            var tool = Button(icon,click);
            tool.Padding=new Thickness(9,4);
            tool.MinWidth=40;
            ToolTip.SetTip(tool,UiText.Get(title));
            Avalonia.Automation.AutomationProperties.SetName(tool,UiText.Get(title));
            _navigation.Children.Add(tool);
            return tool;
        }
        Page[] pages = _interactive!.Definition.Pages;
        var index = Tool("☰","ReadingContents",()=>{});
        var menu = new MenuFlyout();
        foreach (var target in pages)
        {
            var choice = new MenuItem { Header=target.Title };
            choice.Click += (_,_)=> { _history.Clear(); ShowPage(target); };
            menu.Items.Add(choice);
        }
        index.Flyout = menu;
        Tool("Aa","ReadingAppearance",()=>{}).Flyout = new Flyout { Content=Appearance(page) };
        Tool("↗","ReadingFocus",()=>SetFocusMode(true));
        var more = Tool("···","ReadingMore",()=>{});
        more.Click += (_,_) =>
        {
            var actions=new StackPanel { Spacing=6, MaxWidth=260 };
            actions.Children.Add(Button(UiText.Get("Search"),()=>ShowSearch()));
            if (OpenInWorkspace != null)
            {
                actions.Children.Add(Button(UiText.OpenDocument,async ()=>await PickAsync()));
                if (EditAction != null) actions.Children.Add(Button(UiText.Get("AuthoringEditor"),EditAction));
                var language=Button(UiText.Get("Language"),()=>{});
                language.Flyout=_language.Flyout;
                actions.Children.Add(language);
            }
            if (_session!.HasMemory) actions.Children.Add(ReadingTools(page));
            if (CloseAction != null) actions.Children.Add(Button(UiText.Get("Close"),CloseAction));
            var pop=new Flyout {Content=new ScrollViewer { Content=actions, MaxHeight=Math.Max(120,Bounds.Height*.7) }};
            pop.ShowAt(more);
        };
    }

    private void ObservePassages()
    {
        if (_readingPage==null) return;
        _sounds.Observe(_scroll.Viewport.Height, id => _anchors.TryGetValue(id,out var item) &&
            item.IsEffectivelyVisible && item.Bounds.Height>0 ? item.TranslatePoint(default,_scroll)?.Y : null);
    }

    private void FitReadingMargin()
    {
        var inset=Bounds.Width<830 && (_speaker.IsVisible || FocusedReading) ? 58 : 18;
        _body.Margin=new Thickness(18,18,inset,18);
    }

    private void SetFocusMode(bool focus)
    {
        _navigation.IsVisible=!focus;
        _restore.IsVisible=focus;
        FitReadingMargin();
        ChromeChanged?.Invoke();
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

    internal void SuspendPlayback() { _sounds.Dispose(); StopAudio(); }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _settled.Stop();
        _session?.SaveProgress();
        OpenInWorkspace = null;
        CloseAction = null;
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
