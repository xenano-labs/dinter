using Android.App;
using Android.Content;
using Android.OS;
using Android.Views;
using Android.Widget;
using Documentos;
using Dinter.Faithful;
using System.Text.Json;
using Uri = Android.Net.Uri;
using File = System.IO.File;

namespace Dinter.Mobile;

[Activity(Name = "app.dinter.reader.MainActivity", MainLauncher = true, Exported = true,
    LaunchMode = global::Android.Content.PM.LaunchMode.SingleTop, Label = "Dinter",
    Theme = "@style/DinterTheme", Icon = "@drawable/dinter")]
[IntentFilter([Intent.ActionView], Categories = [Intent.CategoryDefault],
    DataMimeType = "application/vnd.dinter.document", DataScheme = "content")]
public sealed partial class MainActivity : Activity
{
    private const int PickRequest = 17;
    private LinearLayout _content = null!;
    private LinearLayout _navigation = null!;
    private ScrollView _scroll = null!;
    private PublishedDocument? _publication;
    private FixedPackage? _fixed;
    private ReaderSession? _session;
    private Uri? _opened;
    private string? _page;
    private int _generation;
    private readonly List<Action> _refresh = [];
    private readonly List<VideoView> _videos = [];
    private readonly List<(global::Android.Media.MediaPlayer Player, string File)> _audio = [];
    private readonly Stack<(string Page, int Scroll)> _history = new();

    protected override void OnCreate(Bundle? state)
    {
        base.OnCreate(state);
        if (Resources?.Configuration?.Locales?.Get(0)?.ToLanguageTag() is { Length: > 0 } language)
            System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo(language);
        BuildShell();
        if (OperatingSystem.IsAndroidVersionAtLeast(35))
        {
            int lightStatus = (int)WindowInsetsControllerAppearance.LightStatusBars;
            Window?.InsetsController?.SetSystemBarsAppearance(lightStatus, lightStatus);
        }
        ShowWelcome();
        string? saved = state?.GetString("document");
        if (saved is not null && Uri.Parse(saved) is { } uri)
            _ = OpenAsync(uri, state?.GetString("page"));
        else HandleIntent(Intent);
    }

    private void ShowWelcome()
    {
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
        outState.PutString("document", _opened?.ToString());
        outState.PutString("page", _page);
    }

    protected override void OnDestroy()
    {
        _generation++;
        _fixed?.Dispose();
        StopVideos();
        base.OnDestroy();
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
        root.AddView(header);
        _navigation = Column();
        _navigation.SetPadding(Dp(14), Dp(8), Dp(14), 0);
        root.AddView(_navigation);
        _scroll = new ScrollView(this) { FillViewport = true };
        _content = Column();
        _content.SetPadding(Dp(14), Dp(12), Dp(14), Dp(25));
        _scroll.AddView(_content);
        root.AddView(_scroll, new LinearLayout.LayoutParams(-1, 0, 1));
        SetContentView(root);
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
        int offset = _scroll.ScrollY;
        BuildShell();
        if (_fixed is not null && int.TryParse(_page, out int number)) ShowFixedPage(number);
        else if (_publication is not null && _page is { } id)
            ShowPage(_publication.Definition.Pages.Single(page => page.Id == id), offset);
        else ShowWelcome();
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
        if (requestCode != PickRequest || resultCode != Result.Ok || data?.Data is not { } uri) return;
        try { ContentResolver!.TakePersistableUriPermission(uri, ActivityFlags.GrantReadUriPermission); }
        catch (Java.Lang.SecurityException) { }
        _ = OpenAsync(uri);
    }

    private void HandleIntent(Intent? intent)
    {
        if (intent?.Action == Intent.ActionView && intent.Data is { Scheme: "content" } uri) _ = OpenAsync(uri);
    }

    private async Task OpenAsync(Uri uri, string? page = null)
    {
        int generation = ++_generation;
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
                return ReadDocument(file);
            });
            if (generation != _generation)
            {
                document.Fixed?.Dispose();
                return;
            }
            _opened = uri;
            _fixed?.Dispose();
            _fixed = document.Fixed;
            _fixedZoom = 1;
            _publication = document.Interactive;
            _history.Clear();
            if (_fixed is not null)
                ShowFixedPage(int.TryParse(page, out int number) ? number : 1);
            else
            {
                Document definition = _publication!.Definition;
                _session = new ReaderSession(definition);
                ShowPage(definition.Pages.FirstOrDefault(entry => entry.Id == page) ?? definition.Pages[0]);
            }
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
            or Java.IO.IOException or Java.Lang.SecurityException or ArgumentException or JsonException)
        {
            if (generation == _generation && !IsFinishing)
                new AlertDialog.Builder(this).SetTitle(UiText.Get("OpenError"))!
                    .SetMessage(error.Message)!.SetPositiveButton(UiText.Get("Close"), (_, _) => { })!.Show();
        }
        finally { File.Delete(file); }
    }

    private static (PublishedDocument? Interactive, FixedPackage? Fixed) ReadDocument(string file)
    {
        if (!Package.IsFixedLayout(file)) return (Package.Open(file), null);
        return (null, new FixedPackage(new FileStream(file, FileMode.Open, FileAccess.Read,
            FileShare.Read | FileShare.Delete, 4096, FileOptions.DeleteOnClose)));
    }

    private void ShowPage(Page page, int position = 0)
    {
        StopVideos();
        _page = page.Id;
        _refresh.Clear();
        _navigation.RemoveAllViews();
        _content.RemoveAllViews();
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
        bar.AddView(Action(UiText.Get("Search"), SearchDocument),
            new LinearLayout.LayoutParams(-2, -2) { MarginStart = Dp(6) });
        _navigation.AddView(bar);
        LinearLayout body = Column();
        if (!page.HideTitle) body.AddView(Label(page.Title, 27, true));
        AddBlocks(body, page.Blocks);
        _content.AddView(Styled(body, page.Style));
        _scroll.Post(() => _scroll.ScrollTo(0, position));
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

    private void StopVideos()
    {
        foreach (VideoView video in _videos) video.StopPlayback();
        _videos.Clear();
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
