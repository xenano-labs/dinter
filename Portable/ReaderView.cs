using System.IO.Compression;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Documentos;
using Dinter.Faithful;

namespace Dinter.Portable;

public sealed partial class ReaderView : UserControl, IDisposable
{
    private const string Ink = "#17352E";
    private const string Green = "#215747";
    private const string Paper = "#F5F7F6";
    private readonly StackPanel _body = new() { Spacing = 11, Margin = new Thickness(18), MaxWidth = 1150 };
    private readonly WrapPanel _navigation = new() { Margin = new Thickness(16, 8) };
    private readonly TextBlock _notice = Text("", 14, "#A32F35");
    private readonly ScrollViewer _scroll = new() { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
    private readonly List<Action> _refresh = [];
    private readonly Stack<Page> _history = new();
    private readonly List<Bitmap> _bitmaps = [];
    private PublishedDocument? _interactive;
    private ReaderSession? _session;
    private FixedPackage? _fixed;
    private Page? _page;
    private bool _busy;
    private bool _disposed;

    public ReaderView()
    {
        var header = new DockPanel { LastChildFill = true };
        var open = Button("Abrir documento", async () => await PickAsync());
        open.Background = Brush("#F0F6F1");
        DockPanel.SetDock(open, Dock.Right);
        header.Children.Add(open);
        var brand = Text("Dinter", 25, "#FFFFFF", true);
        brand.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(brand);
        var banner = new Border { Background = Brush("#14382F"), Padding = new Thickness(18, 12), Child = header };
        _notice.Margin = new Thickness(18, 0, 18, 9);
        _notice.IsVisible = false;
        _scroll.Content = _body;
        var root = new DockPanel { Background = Brush(Paper) };
        foreach (Control strip in new Control[] { banner, _navigation, _notice })
        {
            DockPanel.SetDock(strip, Dock.Top);
            root.Children.Add(strip);
        }
        root.Children.Add(_scroll);
        Content = root;
        _body.Children.Add(Text("Abre un documento interactivo", 29, bold: true));
        _body.Children.Add(Text("Selecciona un archivo .dinter de tu dispositivo.", 16));
    }

    private async Task PickAsync()
    {
        if (_busy || TopLevel.GetTopLevel(this)?.StorageProvider is not { CanOpen: true } picker) return;
        var type = new FilePickerFileType("Documento Dinter")
        {
            Patterns = ["*.dinter"], MimeTypes = ["application/vnd.dinter.document", "application/zip"],
            AppleUniformTypeIdentifiers = ["app.dinter.document"]
        };
        try
        {
            var files = await picker.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Abrir documento", FileTypeFilter = [type, FilePickerFileTypes.All], AllowMultiple = false
            });
            if (files.FirstOrDefault() is { } file) await OpenFileAsync(file);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
        { Notice(error.Message); }
    }

    public async Task OpenFileAsync(IStorageFile file)
    {
        using (file) await OpenAsync(file.Name, file.OpenReadAsync);
    }

    public Task OpenPathAsync(string path) => OpenAsync(Path.GetFileName(path),
        () => Task.FromResult<Stream>(File.OpenRead(path)));

    private async Task OpenAsync(string name, Func<Task<Stream>> getStream)
    {
        if (_busy || _disposed) return;
        if (!name.EndsWith(".dinter", StringComparison.OrdinalIgnoreCase))
        { Notice("Elige un archivo con extensión .dinter."); return; }
        _busy = true;
        _notice.IsVisible = false;
        var local = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.dinter");
        try
        {
            using (Stream input = await getStream())
            await using (var output = File.Create(local))
            {
                byte[] buffer = new byte[65536];
                while (await input.ReadAsync(buffer) is > 0 and var count)
                {
                    if (output.Length + count > 256L * 1024 * 1024)
                        throw new InvalidDataException("El archivo supera el límite de 256 MiB.");
                    await output.WriteAsync(buffer.AsMemory(0, count));
                }
            }
            var result = await Task.Run(() => ReadDocument(local));
            if (_disposed) { result.Fixed?.Dispose(); return; }
            _fixed?.Dispose();
            _fixed = result.Fixed;
            _interactive = result.Interactive;
            _history.Clear();
            _zoom = 1;
            if (_fixed is not null) ShowFixedPage(1);
            else
            {
                _session = new ReaderSession(_interactive!.Definition);
                ShowPage(_interactive.Definition.Pages[0]);
            }
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or ArgumentException)
        { Notice(error.Message); }
        finally
        {
            File.Delete(local);
            _busy = false;
        }
    }

    private static (PublishedDocument? Interactive, FixedPackage? Fixed) ReadDocument(string path)
    {
        bool fixedLayout;
        using (var zip = ZipFile.OpenRead(path))
        {
            if (zip.GetEntry("manifest.json") is not { Length: > 0 and <= 12582912 } manifest)
                throw new InvalidDataException("Falta la definición del documento o supera el tamaño admitido.");
            using Stream manifestStream = manifest.Open();
            using var json = JsonDocument.Parse(manifestStream);
            fixedLayout = json.RootElement.ValueKind == JsonValueKind.Object &&
                json.RootElement.TryGetProperty("mode", out var mode) && mode.ValueKind == JsonValueKind.String &&
                mode.GetString() == "fixed-layout";
        }
        if (!fixedLayout) return (Package.Open(path), null);
        return (null, new FixedPackage(new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.Read | FileShare.Delete, 4096, FileOptions.DeleteOnClose)));
    }

    private void Notice(string text)
    {
        _notice.Text = text;
        _notice.IsVisible = true;
    }

    private void ResetBody(bool horizontal = false)
    {
        _body.Children.Clear();
        foreach (Bitmap bitmap in _bitmaps) bitmap.Dispose();
        _bitmaps.Clear();
        _refresh.Clear();
        _scroll.HorizontalScrollBarVisibility = horizontal ? Avalonia.Controls.Primitives.ScrollBarVisibility.Auto :
            Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled;
        _scroll.Offset = default;
        _notice.IsVisible = false;
    }

    private void ShowPage(Page page)
    {
        ResetBody();
        _page = page;
        _navigation.Children.Clear();
        if (_history.Count > 0) _navigation.Children.Add(Button("Volver", () => ShowPage(_history.Pop())));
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
        _navigation.Children.Add(Button("Buscar", () => ShowSearch(false)));
        var blocks = new StackPanel { Spacing = 10 };
        if (!page.HideTitle) blocks.Children.Add(Text(page.Title, 29, bold: true));
        foreach (Block block in page.Blocks) blocks.Children.Add(Render(block));
        _body.Children.Add(Styled(blocks, page.Style));
    }

    private void Navigate(string id)
    {
        if (_page is not null) _history.Push(_page);
        ShowPage(_interactive!.Definition.Pages.Single(page => page.Id == id));
    }

    private void ShowSearch(bool fixedLayout)
    {
        ResetBody();
        var query = new TextBox { Watermark = "Texto que quieres encontrar" };
        var results = new StackPanel { Spacing = 6 };
        void Find()
        {
            results.Children.Clear();
            if (fixedLayout)
                foreach (SearchHit hit in _fixed!.Find(query.Text ?? ""))
                    results.Children.Add(Button(hit.ToString(), () => ShowFixedPage(hit.Page, hit.Box)));
            else
                foreach (Match hit in _session!.Search(query.Text ?? "").Take(200))
                    results.Children.Add(Button($"{hit.PageTitle} · {hit.Excerpt}", () => Navigate(hit.PageId)));
            if (results.Children.Count == 0) results.Children.Add(Text("Sin coincidencias."));
        }
        query.KeyDown += (_, args) => { if (args.Key == Key.Enter) Find(); };
        _body.Children.Add(Text("Buscar en el documento", 24, bold: true));
        _body.Children.Add(query);
        _body.Children.Add(Button("Buscar", Find));
        _body.Children.Add(results);
        query.Focus();
    }

    public void Dispose()
    {
        _disposed = true;
        _fixed?.Dispose();
        ResetBody();
    }
}
