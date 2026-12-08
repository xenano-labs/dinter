using Documentos;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace Dinter.Faithful;

internal sealed record IndexedRow(string Text, double[] Box);
internal sealed record FixedPage(string Image, int Width, int Height, IndexedRow[] Rows);
internal sealed record IndexItem(string Title, int Page, int? SourcePage = null, double[]? SourceBox = null, double[]? TargetBox = null)
{
    public override string ToString() => Title + "  ·  " + UiText.Format("PageShort", Page);
}
internal sealed record FixedDocument(string Format, int Version, string Mode, string Title, string SourceSha256,
    FixedPage[] Pages, IndexItem[] Index);
internal sealed record SearchHit(int Page, string Text, double[] Box)
{
    public override string ToString() => UiText.Format("PageSearch", Page) + " · " + Text;
}

internal sealed partial class FixedPackage : IDisposable
{
    private readonly Stream _stream;
    private readonly DintContainer _archive;
    internal FixedDocument Document { get; }
    private static readonly CompareInfo Spanish = CultureInfo.GetCultureInfo("es-ES").CompareInfo;
    private const CompareOptions SearchOptions = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

    internal FixedPackage(string path) : this(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read)) { }

    internal FixedPackage(Stream stream)
    {
        _stream = stream;
        try
        {
            if (_stream.Length > Package.MaxArchiveBytes) throw new InvalidDataException("El archivo excede el tamaño admitido.");
            _archive = new DintContainer(_stream);
            Document = JsonSerializer.Deserialize<FixedDocument>(Package.ReadRoutingManifest(_archive),
                new JsonSerializerOptions(JsonSerializerDefaults.Web) { MaxDepth = 48 })
                ?? throw new InvalidDataException("El documento está vacío.");
            if (Document is not { Format: "interactive-document", Version: 2, Mode: "fixed-layout" })
                throw new InvalidDataException("Abre este documento con la edición de Dinter que corresponda a su formato.");
            Validate();
        }
        catch
        {
            _archive?.Dispose();
            _stream.Dispose();
            throw;
        }
    }

    internal IEnumerable<(string Name, byte[] Bytes)> NativeEntries()
    {
        yield return (Package.Manifest, Package.ReadRoutingManifest(_archive));
        for (int i = 0; i < Document.Pages.Length; i++)
            yield return (Document.Pages[i].Image, ReadPageImage(i + 1));
    }

    private void Validate()
    {
        if (string.IsNullOrWhiteSpace(Document.Title) || Document.Pages is not { Length: > 0 and <= 2000 } || Document.Index is null)
            throw new InvalidDataException("La estructura de páginas o del índice es incorrecta.");
        var expected = new HashSet<string>(StringComparer.Ordinal) { Package.Manifest };
        for (int i = 0; i < Document.Pages.Length; i++)
        {
            FixedPage page = Document.Pages[i];
            if (page is null || page.Image != $"paginas/{i + 1:000}.png" ||
                page.Width is < 1 or > 4500 || page.Height is < 1 or > 6000 || page.Rows is null ||
                page.Rows.Any(row => row is null || row.Text is null || !ValidBox(row.Box)) ||
                (!_archive.Entries.TryGetValue(page.Image, out long length) || length is <= 0 or > 24000000))
                throw new InvalidDataException($"Página {i + 1} incorrecta.");
            expected.Add(page.Image);
        }
        long total = 0;
        foreach ((string name, long length) in _archive.Entries)
        {
            if (!expected.Remove(name) || length > 512L * 1024 * 1024 - total)
                throw new InvalidDataException("El paquete contiene entradas inesperadas, duplicadas o demasiado grandes.");
            total += length;
        }
        if (expected.Count != 0) throw new InvalidDataException("Faltan entradas en el paquete.");
        foreach (IndexItem item in Document.Index)
            if (item is null || string.IsNullOrWhiteSpace(item.Title) || !PageNumber(item.Page) ||
                (item.TargetBox is not null && !ValidBox(item.TargetBox)) ||
                (item.SourcePage is { } source && (!PageNumber(source) || !ValidBox(item.SourceBox))))
                throw new InvalidDataException("Una entrada del índice es incorrecta.");
    }

    private bool PageNumber(int number) => number > 0 && number <= Document.Pages.Length;
    private static bool ValidBox(double[]? box) => box is { Length: 4 } && box.All(value => value is >= 0 and <= 1)
        && box[0] < box[2] && box[1] < box[3];

    internal byte[] ReadPageImage(int pageNumber)
    {
        FixedPage page = Document.Pages[pageNumber - 1];
        byte[] image = _archive.ReadEntry(page.Image, 24_000_000);
        var (width, height) = Package.ReadPngDimensions(image);
        if (width != page.Width || height != page.Height)
            throw new InvalidDataException($"Las dimensiones de la página {pageNumber} no coinciden.");
        return image;
    }

    internal IReadOnlyList<SearchHit> Find(string query)
    {
        string sought = string.Join(' ', query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (sought.Length == 0) return [];
        var hits = new List<SearchHit>();
        for (int p = 0; p < Document.Pages.Length; p++)
        {
            IndexedRow[] rows = Document.Pages[p].Rows;
            for (int r = 0; r < rows.Length; r++)
            {
                var row = rows[r];
                if (Spanish.IndexOf(row.Text, sought, SearchOptions) >= 0)
                    hits.Add(new SearchHit(p + 1, row.Text, row.Box));
                else if (r + 1 < rows.Length && rows[r + 1].Box[1] - row.Box[3] is >= 0 and < .022)
                {
                    IndexedRow next = rows[r + 1];
                    string joined = row.Text + " " + next.Text;
                    int match = Spanish.IndexOf(joined, sought, SearchOptions);
                    if (match >= 0 && match < row.Text.Length && match + sought.Length > row.Text.Length)
                        hits.Add(new SearchHit(p + 1, joined,
                            [Math.Min(row.Box[0], next.Box[0]), row.Box[1], Math.Max(row.Box[2], next.Box[2]), next.Box[3]]));
                }
            }
        }
        return hits.OrderBy(hit => hit.Page is 3 or 4).ThenBy(hit => hit.Page).ThenBy(hit => hit.Box[1]).Take(200).ToArray();
    }

    public void Dispose()
    {
        _archive.Dispose();
        _stream.Dispose();
    }
}
