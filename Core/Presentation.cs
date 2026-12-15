using System.Text.Json;

namespace Documentos;

public sealed record DocumentTheme(BlockStyle? Page = null, BlockStyle? Text = null, BlockStyle? Group = null);

public sealed record ChartSpec(string Category, string Value, int Limit = 12,
    string? PositiveColor = null, string? NegativeColor = null);

public sealed record ChartPoint(string Label, string Value, double Start, double End, int Sign);

public sealed record ChartDisplay(double Zero, string PositiveColor, string NegativeColor,
    IReadOnlyList<ChartPoint> Points, int HiddenRows);

public static class DocumentPresentation
{
    // Keep tables, authored grids and short utility pages at their original measure.
    public static bool ReadingColumn(Page page) =>
        page.Blocks.All(b => b.Type is "text" or "image" or "audio" or "video" or "link") &&
        page.Blocks.Where(b => b.Type == "text").Sum(b => (long)(b.Text?.Length ?? 0)) >= 600;

    public static Page? NextPage(Document document, Page page)
    {
        int i = Array.IndexOf(document.Pages, page);
        if (i < 0 || i + 1 >= document.Pages.Length || !ReadingColumn(page) ||
            page.Blocks.Any(b => b.Page != null || b.Spans?.Any(s => s.Page != null) == true)) return null;
        return document.Pages[i + 1];
    }

    internal static string ShortCaption(string text)
    {
        var elements = new System.Globalization.StringInfo(text);
        return elements.LengthInTextElements > 60 ? elements.SubstringByTextElements(0, 57) + "…" : text;
    }

    public static IReadOnlyList<string> Version1Losses(Document document)
    {
        var losses = new List<string>();
        if (document.Live is not null) losses.Add("live");
        if (document.Theme is not null) losses.Add("theme");
        foreach (var page in document.Pages)
        {
            int index = 0;
            foreach (var block in Document.Walk(page.Blocks))
            {
                index++;
                string path = $"{page.Id}/{block.Id ?? index.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
                if (block.Type == "chart" || block.Chart is not null) losses.Add($"{path}: chart");
                if (block is { Type: "video", Resource: not null }) losses.Add($"{path}: vídeo incrustado");
                if (block.Spans?.Any(span => span is not null && (span.Url is not null || span.Page is not null || span.Note is not null)) == true)
                    losses.Add($"{path}: enlaces en texto");
                if (block.Type == "text" && string.IsNullOrWhiteSpace(block.Text))
                    losses.Add($"{path}: texto vacío");
            }
        }
        return losses;
    }

    public static Document ToVersion1(Document document)
    {
        Contract.Validate(document);
        RequireVersion1(document);
        return document with { Version = Contract.Version };
    }

    public static Document Upgrade(Document document) => document.Version >= Contract.PresentationVersion ? document :
        document with { Version = Contract.PresentationVersion, Pages = document.Pages.Select(page => page with
        {
            Blocks = page.Blocks.Select(UpgradeBlock).ToArray()
        }).ToArray() };

    private static Block UpgradeBlock(Block block) => block.Type == "text" ? RichTextEditing.Canonicalize(block) :
        block with { Spans = null, Blocks = block.Blocks?.Select(UpgradeBlock).ToArray() };

    private static void RequireVersion1(Document document)
    {
        var losses = Version1Losses(document);
        Contract.Need(losses.Count == 0, "Incompatible con v1: " + string.Join(", ", losses));
    }

    internal static void Validate(Document document, HashSet<string> pages)
    {
        if (document.Version == Contract.Version)
        {
            RequireVersion1(document);
            return;
        }

        if (document.Theme is { } theme)
        {
            Contract.ValidateStyle(theme.Page);
            Contract.ValidateStyle(theme.Text);
            Contract.ValidateStyle(theme.Group);
        }
        foreach (var block in document.AllBlocks())
        {
            if (block.Spans is { } spans)
            {
                Contract.Need(block.Type == "text" && string.Concat(spans.Select(span => span?.Text)) == block.Text,
                    "Los fragmentos v2 deben reproducir exactamente el contenido del bloque de texto.");
                foreach (var span in spans)
                {
                    Contract.Need(span is not null && (span.Page is null || span.Url is null),
                        "Un enlace de texto admite un solo destino.");
                    if (span.Note is { } note)
                        Contract.Need(document.Version == 3 && !string.IsNullOrWhiteSpace(note) && note.Length <= 2000 &&
                            span.Page == null && span.Url == null, "Nota de texto no válida.");
                    if (span.Page is { } page)
                        Contract.Need(pages.Contains(page), $"El fragmento enlaza a una página inexistente: {page}.");
                    if (span.Url is { } url)
                        Contract.Need(Contract.TryWebLink(url, out _), "Los enlaces de texto usan HTTP o HTTPS sin credenciales.");
                }
            }
            if (block.Type == "chart") ValidateChart(document, block);
            else Contract.Need(block.Chart is null, "Solo los gráficos admiten configuración chart.");
        }
    }

    private static void ValidateChart(Document document, Block block, Dataset? view = null, string? startField = null)
    {
        Contract.Need(!string.IsNullOrWhiteSpace(block.Title) && block.Chart is { Limit: >= 1 and <= 60 } &&
            Contract.IsColor(block.Chart.PositiveColor) && Contract.IsColor(block.Chart.NegativeColor),
            "El gráfico requiere título, límite de 1 a 60 filas y colores #RRGGBB.");
        Contract.Need(block.Dataset is not null && document.Datasets.TryGetValue(block.Dataset, out _),
            $"Origen de datos inexistente en el gráfico {block.Title}.");
        var data = document.Datasets[block.Dataset];
        var chart = block.Chart!;
        Contract.Need(data.Fields.Any(field => field.Id == chart.Category && field.Type == "text") &&
            data.Fields.Any(field => field.Id == chart.Value && field.Type == "number"),
            $"El gráfico {block.Title} requiere una categoría de texto y una medida numérica.");
    }

    public static BlockStyle? PageStyle(Document document, Page page) => Merge(document.Theme?.Page, page.Style);

    // A block can be resolved into a new record by the live engine. Index the source
    // instances, including anonymous paragraphs and nested tab panels.
    internal static Dictionary<Block, string> InheritedInk(Document document)
    {
        var colors = new Dictionary<Block, string>(ReferenceEqualityComparer.Instance);
        void Walk(Block[] blocks, string? foreground)
        {
            foreach (var block in blocks)
            {
                if (block.Type == "text" && foreground != null) colors[block] = foreground;
                if (block.Blocks is { } children)
                    Walk(children, BlockStyle(document, block)?.Foreground ?? foreground);
            }
        }
        foreach (var page in document.Pages) Walk(page.Blocks, PageStyle(document, page)?.Foreground);
        return colors;
    }

    public static BlockStyle? BlockStyle(Document document, Block block, string? inheritedInk = null)
    {
        string? variant = block.Id == null ? null : document.Live?.Bindings?.GetValueOrDefault(block.Id)?.Variant;
        BlockStyle? style = variant switch
        {
            "hero" => new("#FFFFFF","#103D40",Radius:18,FontSize:30,FontWeight:700,Padding:[24,24,24,24]),
            "warning" => new("#744010","#FFF2DA","#E5B865",1,12,16,Padding:[16,14,16,14]),
            "card" => new("#163937","#F0F7F5","#B7D6CF",1,14,18,Padding:[18,16,18,16]),
            "caption" => new("#49645B",FontSize:13),
            "accent" => new("#00634A",FontSize:24,FontWeight:700),
            _ => null
        };
        var resolved = Merge(block.Type switch
        {
            "text" => document.Theme?.Text,
            "group" => document.Theme?.Group,
            _ => null
        }, Merge(style,block.Style));
        return block.Type == "text" && resolved?.Foreground == null && inheritedInk != null
            ? (resolved ?? new()) with { Foreground = inheritedInk } : resolved;
    }

    private static BlockStyle? Merge(BlockStyle? defaults, BlockStyle? local)
    {
        if (defaults is null) return local;
        if (local is null) return defaults;
        return new(local.Foreground ?? defaults.Foreground, local.Background ?? defaults.Background,
            local.BorderColor ?? defaults.BorderColor, local.BorderWidth ?? defaults.BorderWidth,
            local.Radius ?? defaults.Radius, local.FontSize ?? defaults.FontSize,
            local.FontFamily ?? defaults.FontFamily, local.FontWeight ?? defaults.FontWeight,
            local.Italic ?? defaults.Italic, local.Alignment ?? defaults.Alignment, local.Padding ?? defaults.Padding,
            local.Margin ?? defaults.Margin, local.MaxWidth ?? defaults.MaxWidth,
            local.TableHeaderBackground ?? defaults.TableHeaderBackground, local.Layout ?? defaults.Layout);
    }

    public static ChartDisplay Chart(Document document, Block block, Dataset? view = null, string? startField = null)
    {
        var spec = block.Chart!;
        var data = view ?? document.Datasets[block.Dataset!];
        var labels = data.Fields.First(field => field.Id == spec.Category);
        var values = data.Fields.First(field => field.Id == spec.Value);
        var rows = data.Rows.Take(spec.Limit).Select((row, index) => new VisibleRow(index, row)).ToArray();
        var numbers = rows.Select(row => row.Value(values.Id))
            .Select(value => value.ValueKind == JsonValueKind.Number ? (double?)value.GetDouble() : null).ToArray();
        var starts = rows.Select(row => startField == null ? 0d :
            row.Value(startField) is {ValueKind:JsonValueKind.Number} v ? (double?)v.GetDouble() : null).ToArray();
        var minimum = numbers.Concat(starts).Min() ?? 0;
        var maximum = numbers.Concat(starts).Max() ?? 0;
        double Scale(double number) => minimum == maximum ? 0.5 : (number - minimum) / (maximum - minimum);
        double zero = Math.Clamp(Scale(0),0,1);
        var points = rows.Select((row, index) =>
        {
            var label = row.Value(labels.Id);
            var value = row.Value(values.Id);
            double from = starts[index] ?? 0;
            double end = numbers[index] ?? from;
            bool available = numbers[index] != null && starts[index] != null;
            double left = available ? Scale(from) : zero;
            double position = available ? Scale(end) : zero;
            string range = startField == null ? ReaderSession.Display(value,values) : available ?
                ReaderSession.Display(row.Value(startField),values)+" – "+ReaderSession.Display(value,values) : "—";
            return new ChartPoint(string.IsNullOrWhiteSpace(label.ValueKind == JsonValueKind.String ? label.GetString() : null)
                    ? $"#{index + 1}" : label.GetString()!, range,
                Math.Min(left, position), Math.Max(left, position), Math.Sign(end-from));
        }).ToArray();
        return new(zero, spec.PositiveColor ?? "#16715C", spec.NegativeColor ?? "#A43F33", points, data.Rows.Length - rows.Length);
    }
}
