using Android.App;
using Android.Content;
using Android.OS;
using Android.Views;
using Android.Widget;
using Documentos;
using System.Text.Json;
using Uri = Android.Net.Uri;
using File = System.IO.File;

namespace Dinter.Mobile;

[Activity(Name = "app.dinter.reader.MainActivity", MainLauncher = true, Exported = true,
    LaunchMode = global::Android.Content.PM.LaunchMode.SingleTop,
    ConfigurationChanges = global::Android.Content.PM.ConfigChanges.Orientation |
        global::Android.Content.PM.ConfigChanges.ScreenSize | global::Android.Content.PM.ConfigChanges.KeyboardHidden,
    Theme = "@style/DinterTheme", Icon = "@drawable/dinter")]
[IntentFilter([Intent.ActionView], Categories = [Intent.CategoryDefault],
    DataMimeType = "application/vnd.dinter.document", DataScheme = "content")]
// Some senders use a generic MIME type and an opaque URI. OpenAsync validates the package contents.
[IntentFilter([Intent.ActionView], Categories = [Intent.CategoryDefault],
    DataMimeType = "application/octet-stream", DataScheme = "content")]
public sealed partial class MainActivity : Activity
{
    private const int PickRequest = 17;
    private LinearLayout _content = null!;
    private LinearLayout _navigation = null!;
    private ScrollView _scroll = null!;
    private LinearLayout _tabHeaders = null!;
    private HorizontalScrollView _tabScroll = null!;
    private readonly List<ReaderTab> _tabs = [];
    private ReaderTab _active = new();
    private PublishedDocument? _publication => _active.Document;
    private ReaderSession? _session => _active.Session;
    private string? _page { get => _active.Page; set => _active.Page = value; }
    private Stack<(string Page, int Scroll)> _history => _active.History;
    private bool _destroyed;
    private readonly List<Action> _refresh = [];
    private readonly PageSounds _sounds = new();
    private Button? _speaker;
    private readonly List<VideoView> _videos = [];
    private readonly List<(global::Android.Media.MediaPlayer Player, string File)> _audio = [];
    private readonly List<string> _embeddedVideos = [];

    private sealed class ReaderTab
    {
        internal string BlankEditorId { get; } = $"draft:{Guid.NewGuid():N}";
        internal Uri? Source { get; set; }
        internal PublishedDocument? Document { get; set; }
        internal ReaderSession? Session { get; set; }
        internal string? Page { get; set; }
        internal int Scroll { get; set; }
        internal Stack<(string Page, int Scroll)> History { get; } = new();
    }

    protected override void OnPause()
    {
        foreach (var tab in _tabs) tab.Session?.SaveProgress();
        if (_sounds.Enabled) { _sounds.Toggle(); UpdateSpeaker(); }
        base.OnPause();
    }

    protected override void OnCreate(Bundle? state)
    {
        base.OnCreate(state);
        if (Resources?.Configuration?.Locales?.Get(0)?.ToLanguageTag() is { Length: > 0 } language)
            System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo(language);
        _tabs.Add(_active);
        BuildShell();
        if (OperatingSystem.IsAndroidVersionAtLeast(35))
        {
            int lightStatus = (int)WindowInsetsControllerAppearance.LightStatusBars;
            Window?.InsetsController?.SetSystemBarsAppearance(lightStatus, lightStatus);
        }
        ShowWelcome();
        if (state?.GetStringArray("tabSources") is { Length: > 0 } sources)
            _ = RestoreTabsAsync(sources, state.GetStringArray("tabPages") ?? [], state.GetString("document"));
        else if (state?.GetString("document") is { } saved && Uri.Parse(saved) is { } uri)
            _ = OpenAsync(uri, state.GetString("page"));
        else HandleIntent(Intent);
    }

    private void ShowWelcome()
    {
        ReaderChrome(false);
        var welcome = Column();
        welcome.Background = Background(Surface, Line, 22);
        welcome.SetPadding(Dp(22), Dp(23), Dp(22), Dp(22));
        var mark = new ImageView(this) { ImportantForAccessibility = ImportantForAccessibility.No };
        mark.SetImageResource(Resource.Drawable.dinter);
        welcome.AddView(mark, new LinearLayout.LayoutParams(Dp(52), Dp(52)) { BottomMargin = Dp(16) });
        welcome.AddView(Label(UiText.Get("OpenInteractive"), 29, true));
        var description = Label(UiText.Get("ChooseDeviceRead"), 16, color: Muted);
        description.SetPadding(0, Dp(6), 0, Dp(18));
        welcome.AddView(description);
        _content.AddView(welcome);
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        HandleIntent(intent);
    }

    protected override void OnSaveInstanceState(Bundle outState)
    {
        base.OnSaveInstanceState(outState);
        var open = _tabs.Where(tab => tab.Document is not null && tab.Source is not null).ToArray();
        outState.PutStringArray("tabSources", open.Select(tab => tab.Source!.ToString()!).ToArray());
        outState.PutStringArray("tabPages", open.Select(tab => tab.Page ?? "").ToArray());
        var activeReader = _editorVisible ? _editorReader : _active;
        outState.PutString("document", activeReader?.Source?.ToString());
        outState.PutString("page", activeReader?.Page);
    }

    protected override void OnDestroy()
    {
        _destroyed = true;
        _editorJob?.Cancel();
        _assistantRequest?.Cancel();
        _editorPick?.TrySetResult([]);
        _editor?.Dispose();
        foreach (var editor in _parkedEditors.Values) editor.Dispose();
        UnregisterEditorBack();
        StopVideos();
        base.OnDestroy();
    }

    private LinearLayout? _welcomeBar, _readerTabs;
    private Button? _showControls;
    private bool _readingFocus, _flow;
    private readonly Dictionary<string,View> _passages = new();

    private void ObservePassages()
    {
        if (_passages.Count==0 || _scroll.Height<=0) return;
        var origin=new int[2];
        _scroll.GetLocationOnScreen(origin);
        _sounds.Observe(_scroll.Height,id => {
            if (!_passages.TryGetValue(id,out var item) || !item.IsShown || item.Height==0) return null;
            var xy=new int[2];
            item.GetLocationOnScreen(xy);
            return xy[1]-origin[1];
        });
    }

    private void ReaderChrome(bool focus)
    {
        _readingFocus=focus;
        bool reading=_publication!=null;
        if (!_editorVisible && _welcomeBar!=null && _readerTabs!=null)
        {
            _welcomeBar.Visibility=reading ? ViewStates.Gone : ViewStates.Visible;
            _readerTabs.Visibility=focus ? ViewStates.Gone : ViewStates.Visible;
        }
        if (reading && _content!=null)
            _content.SetPadding(Dp(16),Dp(14),Dp(focus || _sounds.HasVisibleCue ? 60 : 16),Dp(24));
        _navigation.Visibility=focus ? ViewStates.Gone : ViewStates.Visible;
        if (_showControls!=null) _showControls.Visibility=focus ? ViewStates.Visible : ViewStates.Gone;
    }

    private void BuildShell()
    {
        var root = Column();
        root.SetFitsSystemWindows(true);
        root.SetBackgroundColor(Color(Canvas));
        var header = Row();
        header.SetBackgroundColor(Color("#102C25"));
        header.SetPadding(Dp(16), Dp(10), Dp(14), Dp(10));
        var icon = new ImageView(this) { ImportantForAccessibility = ImportantForAccessibility.No };
        icon.SetImageResource(Resource.Drawable.dinter);
        header.AddView(icon, Dp(29), Dp(29));
        var name = Label("Dinter", 22, true, "#FFFFFF");
        name.SetPadding(Dp(10), 0, 0, 0);
        header.AddView(name, new LinearLayout.LayoutParams(0, -2, 1));
        name.SetSingleLine();
        name.Ellipsize = global::Android.Text.TextUtils.TruncateAt.End;
        var language = Action(UiText.Get("Language"), ChooseLanguage);
        language.ContentDescription = UiText.Get("InterfaceLanguage");
        header.AddView(language, new LinearLayout.LayoutParams(-2, -2) { MarginEnd = Dp(8) });
        header.AddView(Action(UiText.Get("OpenDocument"), Pick, gold: true));
        root.AddView(_welcomeBar=header);
        root.AddView(_readerTabs=BuildDocumentTabs());
        BuildReaderSurface(root);
        SetContentView(root);
    }

    private LinearLayout BuildDocumentTabs()
    {
        var strip = Column();
        strip.SetBackgroundColor(Color(Surface));
        var tabs = Row();
        tabs.SetPadding(Dp(8), 0, Dp(8), 0);
        _tabScroll = new HorizontalScrollView(this);
        _tabHeaders = Row();
        _tabScroll.AddView(_tabHeaders);
        tabs.AddView(_tabScroll, new LinearLayout.LayoutParams(0, -2, 1));
        if (!_editorVisible && _publication==null)
        {
            tabs.AddView(Action(UiText.Get("AuthoringEditor"), ShowVisualEditor, gold: true), -2, -2);

        }
        strip.AddView(tabs);
        var divider = new View(this);
        divider.SetBackgroundColor(Color(Line));
        strip.AddView(divider, -1, Dp(1));
        ShowTabs();
        if (_editorVisible) _editorControls.Add(strip);
        return strip;
    }

    private void BuildReaderSurface(LinearLayout root)
    {
        _navigation = Column();
        _navigation.SetPadding(Dp(14), Dp(8), Dp(14), 0);
        root.AddView(_navigation);
        _scroll = new ScrollView(this) { FillViewport = true };
        int generation=0;
        var view=_scroll;
        view.ScrollChange+=(_,args)=> {
            if (ReferenceEquals(view,_scroll)) ObservePassages();
            if (_editorVisible || !ReferenceEquals(view,_scroll) || _session is not {HasMemory:true} session) return;
            session.ScrollPosition(args.ScrollY);
            int change=++generation;
            view.PostDelayed(()=> { if (generation==change) session.SaveProgress(); },400);
        };
        _content = Column();
        _content.SetPadding(Dp(14), Dp(12), Dp(14), Dp(25));
        _scroll.AddView(_content);
        var host = new FrameLayout(this);
        host.AddView(_scroll, -1, -1);
        _showControls=Action("↙",()=>ReaderChrome(false));
        _showControls.SetPadding(0,0,0,0);
        _showControls.ContentDescription=UiText.Get("ReadingFocus");
        _showControls.Visibility=ViewStates.Gone;
        _showControls.Alpha=.5f;
        host.AddView(_showControls,new FrameLayout.LayoutParams(Dp(48),Dp(48),GravityFlags.Top | GravityFlags.End));
        _speaker = Action("", () => { _sounds.Toggle(); UpdateSpeaker(); });
        _speaker.SetPadding(0,0,0,0);
        _speaker.TextSize = 18;
        _speaker.Background = Background(Surface, null, 24);
        _speaker.Visibility = ViewStates.Gone;
        _speaker.FocusChange += (_, e) => { if (_speaker != null) _speaker.Alpha = e.HasFocus ? 1f : .55f; };
        host.AddView(_speaker, new FrameLayout.LayoutParams(Dp(48), Dp(48), GravityFlags.Bottom | GravityFlags.End)
            { MarginEnd = Dp(10), BottomMargin = Dp(10) });
        root.AddView(host, new LinearLayout.LayoutParams(-1, 0, 1));
    }

    private void ChooseLanguage()
    {
        var options = ReaderLanguage.Current.Options;
        int selected = Array.FindIndex(options.ToArray(), option => option.Code == ReaderLanguage.Current.Code);
        var dialog = new AlertDialog.Builder(this).SetTitle(UiText.Get("InterfaceLanguage"))!;
        AlertDialog? chooser = null;
        dialog.SetSingleChoiceItems(options.Select(option => option.Label).ToArray(), selected, (_, choice) =>
            {
                chooser?.Dismiss();
                SetLanguage(options[choice.Which].Code);
            });
        dialog.SetNegativeButton(UiText.Get("Cancel"), (_, _) => { });
        chooser = dialog.Show();
    }

    private void SetLanguage(string code)
    {
        if (code == ReaderLanguage.Current.Code) return;
        ReaderLanguage.Current.Code = code;
        _active.Scroll = _scroll.ScrollY;
        BuildShell();
        RenderActive();
    }

    private void Pick()
    {
        var picker = new Intent(Intent.ActionOpenDocument);
        picker.AddCategory(Intent.CategoryOpenable);
        picker.SetType("*/*");
        picker.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantPersistableUriPermission);
        StartActivityForResult(picker, PickRequest);
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        if (requestCode == EditorPickerRequest)
        {
            Uri[] files = resultCode != Result.Ok ? [] : data?.ClipData is { } clip
                ? Enumerable.Range(0, clip.ItemCount).Select(index => clip.GetItemAt(index)?.Uri).OfType<Uri>()
                    .DistinctBy(file => file.ToString()).ToArray()
                : data?.Data is { } single ? [single] : [];
            _editorPick?.TrySetResult(files);
            return;
        }
        if (requestCode != PickRequest || resultCode != Result.Ok || data?.Data is not { } uri) return;
        try { ContentResolver!.TakePersistableUriPermission(uri, ActivityFlags.GrantReadUriPermission); }
        catch (Java.Lang.SecurityException) { }
        _ = OpenAsync(uri);
    }

    private void HandleIntent(Intent? intent)
    {
        if (intent?.Action != Intent.ActionView || intent.Data is not { Scheme: "content" } uri) return;
        if (!_editorVisible) _ = OpenAsync(uri);
        else _ = RunEditorAsync(async () =>
        {
            await OpenReaderTabAsync(_editorReader!);
            await OpenAsync(uri);
        });
    }

    private async Task RestoreTabsAsync(string[] sources, string[] pages, string? activeSource)
    {
        for (int i = 0; i < sources.Length && !_destroyed; i++)
            if (Uri.Parse(sources[i]) is { Scheme: "content" } uri)
                await OpenAsync(uri, pages.ElementAtOrDefault(i), select: false);
        if (_tabs.Find(tab => tab.Source?.ToString() == activeSource) is { } saved) SelectTab(saved);
    }

    private ReaderTab AddTab()
    {
        var tab = new ReaderTab();
        _tabs.Add(tab);
        return tab;
    }

    private void SelectTab(ReaderTab tab)
    {
        if (_editorVisible)
        {
            _ = RunEditorAsync(() => OpenReaderTabAsync(tab));
            return;
        }
        if (ReferenceEquals(tab, _active)) return;
        _active.Scroll = _scroll.ScrollY;
        _active = tab;
        RenderActive();
        ShowTabs();
    }

    private void CloseTab(ReaderTab tab)
    {
        int index = _tabs.IndexOf(tab);
        if (index < 0) return;
        _tabs.RemoveAt(index);
        if (_tabs.Count == 0) AddTab();
        var fallback = _tabs[Math.Min(index, _tabs.Count - 1)];
        if (_editorVisible)
        {
            if (ReferenceEquals(tab, _editorReader)) _editorReader = fallback;
            if (ReferenceEquals(tab, _active)) _active = fallback;
            ShowTabs();
            return;
        }
        if (ReferenceEquals(tab, _active)) SelectTab(fallback);
        else ShowTabs();
    }

    private void ShowTabs()
    {
        _tabHeaders.RemoveAllViews();
        foreach (ReaderTab tab in _tabs)
        {
            string title = tab.Document?.Definition.Title ?? UiText.Get("NewDocumentTab");
            AddTabHeader(title, !_editorVisible && ReferenceEquals(tab, _active), () => SelectTab(tab), () => CloseTab(tab));
        }
        if (_editor is not null)
            AddTabHeader(UiText.Get("AuthoringEditor"), _editorVisible, ShowEditor, () => _ = RunEditorAsync(CloseEditorAsync));
        var newTab = TabAction("+", () => SelectTab(AddTab()));
        newTab.ContentDescription = UiText.Get("NewDocumentTab");
        newTab.TooltipText = newTab.ContentDescription;
        _tabHeaders.AddView(newTab, Dp(48), Dp(48));

        void AddTabHeader(string title, bool selected, Action open, Action closeTab)
        {
            var tabButton = TabAction(title, open);
            tabButton.SetTextColor(Color(selected ? Accent : Muted));
            if (selected) tabButton.SetTypeface(tabButton.Typeface, global::Android.Graphics.TypefaceStyle.Bold);
            tabButton.ContentDescription = title;
            tabButton.Selected = selected;
            tabButton.SetMaxWidth(Dp(145));
            tabButton.SetSingleLine();
            tabButton.Ellipsize = global::Android.Text.TextUtils.TruncateAt.End;
            var close = TabAction("×", closeTab);
            close.ContentDescription = UiText.Format("CloseNamedTab", title);
            var actions = Row();
            actions.AddView(tabButton);
            actions.AddView(close, Dp(48), Dp(48));
            var pair = Column();
            pair.AddView(actions);
            var indicator = new View(this);
            indicator.SetBackgroundColor(Color(selected ? Accent : Surface));
            pair.AddView(indicator, -1, Dp(3));
            _tabHeaders.AddView(pair);
            if (selected) _tabScroll.Post(() =>
            {
                if (pair.Parent == _tabHeaders)
                {
                    if (pair.Right > _tabScroll.ScrollX + _tabScroll.Width)
                        _tabScroll.ScrollTo(pair.Right - _tabScroll.Width, 0);
                    else if (pair.Left < _tabScroll.ScrollX)
                        _tabScroll.ScrollTo(pair.Left, 0);
                }
            });
        }
    }

    private Button TabAction(string title, Action action)
    {
        var button = Action(title, action);
        var pressed = global::Android.Content.Res.ColorStateList.ValueOf(Color(Line));
        button.Background = new global::Android.Graphics.Drawables.RippleDrawable(pressed, null, Background(Surface, null, 0));
        return button;
    }

    private void RenderActive()
    {
        if (_publication is { } publication)
        {
            var pages = publication.Definition.Pages;
            ShowPage(pages.FirstOrDefault(page => page.Id == _page) ?? pages[0], _active.Scroll);
        }
        else
        {
            StopVideos();
            _refresh.Clear();
            _navigation.RemoveAllViews();
            _content.RemoveAllViews();
            ShowWelcome();
            _scroll.ScrollTo(0, 0);
        }
    }

    private async Task OpenAsync(Uri uri, string? page = null, bool select = true)
    {
        if (_tabs.Find(tab => tab.Source?.Equals(uri) == true) is { } existing)
        {
            if (select) SelectTab(existing);
            return;
        }

        ReaderTab target = _active.Source is null ? _active : AddTab();
        target.Source = uri;
        if (select) SelectTab(target);
        else ShowTabs();
        string file = Path.Combine(CacheDir!.AbsolutePath, $"{Guid.NewGuid():N}{Contract.Extension}");
        try
        {
            var document = await Task.Run(async () =>
            {
                using Stream source = ContentResolver!.OpenInputStream(uri) ??
                    throw new IOException(UiText.Get("FileProviderError"));
                await using (var output = File.Create(file))
                {
                    var buffer = new byte[65536];
                    while (await source.ReadAsync(buffer) is > 0 and var count)
                    {
                        if (output.Length + count > Package.MaxArchiveBytes)
                            throw new InvalidDataException(UiText.Get("FileTooLarge"));
                        await output.WriteAsync(buffer.AsMemory(0, count));
                    }
                }
                // Some content providers do not supply a display name for native documents.
                string name;
                try { name = EditorFileName(uri); }
                catch (Exception ex) when (ex is IOException or Java.Lang.SecurityException or Java.Lang.IllegalArgumentException)
                { name = file; }
                return DocumentDelivery.Open(file, name);
            });
            if (_destroyed || !_tabs.Contains(target)) return;
            target.Document = document;
            target.Session = new ReaderSession(document.Definition);
            target.Session.AttachMemory(document.Resources,protect:AndroidAuthoringKeys.ProtectNotes);
            if (page==null || target.Session.PageId==page) target.Scroll=(int)target.Session.Offset;
            target.Page = page ?? target.Session.PageId;
            if (!_editorVisible && ReferenceEquals(target, _active)) RenderActive();
            ShowTabs();
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
            or Java.IO.IOException or Java.Lang.SecurityException or ArgumentException or JsonException)
        {
            if (_destroyed || !_tabs.Contains(target)) return;
            target.Source = null;
            ShowTabs();
            if (!_editorVisible && ReferenceEquals(target, _active) && !IsFinishing)
                new AlertDialog.Builder(this).SetTitle(UiText.Get("OpenError"))!
                    .SetMessage(error.Message)!.SetPositiveButton(UiText.Get("Close"), (_, _) => { })!.Show();
        }
        finally { File.Delete(file); }
    }

    private void ShowPage(Page page, int position = 0)
    {
        StopVideos(leaving: false);
        _page = page.Id;
        _refresh.Clear();
        _navigation.RemoveAllViews();
        _content.RemoveAllViews();
        _passages.Clear();
        _flow=DocumentPresentation.ReadingColumn(page);
        ReaderChrome(_readingFocus);
        Page[] pages = _publication!.Definition.Pages;
        var bar = Row();
        if (_history.Count > 0)
        {
            var back = Action("‹", Return);
            back.ContentDescription = UiText.Get("Back");
            bar.AddView(back, new LinearLayout.LayoutParams(Dp(48), -2) { MarginEnd = Dp(10) });
        }
        if (pages.Length > 1)
            bar.AddView(Choose(pages.Select(item => item.Title).ToArray(), Array.IndexOf(pages, page),
                index => { if (pages[index].Id != _page) { _history.Clear(); ShowPage(pages[index]); } }, UiText.Get("Section")),
                new LinearLayout.LayoutParams(0, -2, 1));
        void Tool(string icon,string key,Action run)
        {
            var tool=Action(icon,run);
            tool.SetPadding(0,0,0,0);
            tool.ContentDescription=UiText.Get(key);
            tool.TooltipText=tool.ContentDescription;
            bar.AddView(tool,Dp(48),Dp(48));
        }
        Tool("Aa","ReadingAppearance",()=>ReadingOptions(page,"ReadingAppearance"));
        Tool("···","ReadingMore",()=> {
            var options=new List<(string Key,Action Run)> {
                ("SearchDocument", SearchDocument), ("ReadingFocus",()=>ReaderChrome(true))
            };
            if (_session!.HasMemory)
                foreach (string key in new[]{"ReadingBookmarks","ReadingShare","ReadingPrivacy"})
                    options.Add((key,()=>ReadingOptions(page,key)));
            if (!_editorVisible)
            {
                options.Add(("OpenDocument",Pick));
                options.Add(("AuthoringEditor",ShowVisualEditor));
                options.Add(("InterfaceLanguage",ChooseLanguage));
            }
            new AlertDialog.Builder(this).SetItems(options.Select(o=>UiText.Get(o.Key)).ToArray(),
                (_,args)=>options[args.Which].Run())!.Show();
        });
        _navigation.AddView(bar);
        LinearLayout body = Column();
        _session!.Visit(page.Id);
        _sounds.Attach(_session, page, StartSound);

        UpdateSpeaker();
        _sounds.Refresh();
        if (_session.StorageError is { } error) body.AddView(Label(error,14));
        var pageStyle = _session.ReadingPageStyle(page);
        if (!page.HideTitle) body.AddView(Label(page.Title, 27, true, pageStyle?.Foreground ?? Ink));
        AddBlocks(body, page.Blocks);
        if (DocumentPresentation.NextPage(_publication.Definition,page) is { } next)
            body.AddView(Action(UiText.Get("ReadingNext")+"   →",()=>Navigate(next.Id)));
        _content.AddView(Styled(body, pageStyle));
        ReaderTab displayed = _active;
        ScrollView scroll = _scroll;
        scroll.Post(() =>
        {
            if (ReferenceEquals(_active, displayed) && ReferenceEquals(scroll, _scroll) && _page == page.Id)
            {
                scroll.ScrollTo(0, position);
                ObservePassages();
            }
        });
    }

    private void Navigate(string id)
    {
        if (_page is not null) _history.Push((_page, _scroll.ScrollY));
        ShowPage(_publication!.Definition.Pages.Single(page => page.Id == id));
    }

    private void Return()
    {
        if (_history.TryPop(out var previous))
            ShowPage(_publication!.Definition.Pages.Single(page => page.Id == previous.Page), previous.Scroll);
    }

    private void SearchDocument()
    {
        var query = SearchField(UiText.Get("SearchPrompt"));
        new AlertDialog.Builder(this).SetTitle(UiText.Get("SearchDocument"))!.SetView(query)!
            .SetNegativeButton(UiText.Get("Cancel"), (_, _) => { })!.SetPositiveButton(UiText.Get("Search"), (_, _) =>
            {
                var hits = _session!.Search(query.Text ?? "").Take(50).ToArray();
                var dialog = new AlertDialog.Builder(this).SetTitle(UiText.Get("Results"))!;
                if (hits.Length == 0) dialog.SetMessage(UiText.Get("NoMatches"));
                else dialog.SetItems(hits.Select(hit => $"{hit.PageTitle} · {hit.Excerpt}").ToArray(),
                    (_, args) => Navigate(hits[args.Which].PageId));
                dialog.SetNegativeButton(UiText.Get("Close"), (_, _) => { })!.Show();
            })!.Show();
    }

    private void UpdateSpeaker()
    {
        if (_speaker == null) return;
        _speaker.Visibility = _sounds.HasVisibleCue ? ViewStates.Visible : ViewStates.Gone;
        ReaderChrome(_readingFocus);
        if (!_sounds.HasVisibleCue) return;
        _speaker.ContentDescription = _sounds.Label;
        _speaker.Text = _sounds.Icon;
        _speaker.Animate()!.Cancel();
        _speaker.Alpha = 1f;
        _speaker.Animate()!.Alpha(.55f)!.SetStartDelay(1800)!.SetDuration(400);
    }

    private IDisposable? StartSound(Block block, bool loop)
    {
        string file = System.IO.Path.Combine(CacheDir!.AbsolutePath, $"{Guid.NewGuid():N}.wav");
        global::Android.Media.MediaPlayer? player = null;
        try
        {
            File.WriteAllBytes(file, _publication!.Resources[block.Resource!]);
            using var recording = new Java.IO.File(file);
            player = global::Android.Media.MediaPlayer.Create(this, Uri.FromFile(recording))
                ?? throw new IOException("Unable to play WAV");
            player.Looping = loop;
            if (loop) player.SetVolume(0,0);
            player.Start();
            return new PageRecording(player);
        }
        catch (Exception ex) when (ex is IOException or Java.IO.IOException or UnauthorizedAccessException
            or Java.Lang.IllegalStateException or InvalidOperationException)
        {
            player?.Release();
            player?.Dispose();
            Toast.MakeText(this, UiText.Get("AudioPlaybackFailed"), ToastLength.Short)!.Show();
            return null;
        }
        finally
        {
            try { File.Delete(file); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    private sealed class PageRecording(global::Android.Media.MediaPlayer player) : IVolumeTrack
    {
        public void SetLevel(double level)
        {
            try { player.SetVolume((float)level, (float)level); }
            catch (Java.Lang.IllegalStateException) { }
        }
        public void Dispose()
        {
            player.Release();
            player.Dispose();
        }
    }

    private void StopVideos(bool leaving = true)
    {
        if (leaving)
        {
            _sounds.Dispose();
            if (_speaker != null) _speaker.Visibility = ViewStates.Gone;
        }
        foreach (VideoView video in _videos) video.StopPlayback();
        _videos.Clear();
        foreach (string file in _embeddedVideos)
        {
            try { File.Delete(file); }
            catch (IOException) { }
        }
        _embeddedVideos.Clear();
        foreach (var (player, file) in _audio)
        {
            player.Release();
            player.Dispose();
            try { File.Delete(file); }
            catch (IOException) { }
        }
        _audio.Clear();
    }
}
