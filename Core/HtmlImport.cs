using System.Text.Json;
using System.Text.RegularExpressions;
using System.Globalization;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace Documentos;

public sealed record ImportedHtml(Document Definition, IReadOnlyDictionary<string, byte[]> Resources,
    IReadOnlyList<string> Notices)
{
    public void Publish(string destination) => Package.Pack(Definition, Resources, destination);
}

public static partial class HtmlImport
{
    public static ImportedHtml Read(string source)
    {
        var input = new FileInfo(source);
        Contract.Need(input.Length <= 4 * 1024 * 1024, "El HTML supera el límite de 4 MiB.");
        using FileStream stream = input.OpenRead();
        using var html = new HtmlParser().ParseDocument(stream);
        var styles = new HtmlStyles(html, input.DirectoryName!);
        var conversion = new Conversion(input.DirectoryName!, styles);
        conversion.DiscoverTabs(html);
        if (html.QuerySelector("style,link[rel~=stylesheet],[style]") is not null)
            conversion.Notices.Add("Se trasladaron los estilos compatibles. Las hojas remotas, animaciones y diseños que dependen del navegador pueden cambiar.");
        if (html.QuerySelector("script,[onclick],[onload],form,input,button,select,iframe,canvas,audio,object,embed,svg") is not null)
            conversion.Notices.Add("Se omitieron scripts, controles HTML y elementos incrustados sin equivalente.");

        var title = Clean(html.Title ?? "");
        if (title.Length == 0) title = Clean(html.Body?.QuerySelector("h1")?.TextContent ?? "");
        if (title.Length == 0) title = Path.GetFileNameWithoutExtension(source);
        Block[] blocks = html.Body is null ? [] : conversion.Blocks(html.Body).ToArray();
        Contract.Need(blocks.Length != 0, "El HTML no contiene elementos que Dinter pueda importar.");
        string? background = styles.For(html.Body)?.Background ?? styles.For(html.DocumentElement)?.Background;
        var document = new Document(Contract.Format, Contract.Version, title,
            [new Page("contenido", title, blocks, background is null ? null : new BlockStyle(Background: background),
                HideTitle: html.Body?.QuerySelector("h1") is not null)],
            conversion.Data.Count == 0 ? null : conversion.Data);
        return new ImportedHtml(document, conversion.Assets, conversion.Notices.Order(StringComparer.Ordinal).ToArray());
    }

    private sealed class Conversion(string root, HtmlStyles styles)
    {
        internal Dictionary<string, Dataset> Data { get; } = new(StringComparer.Ordinal);
        internal Dictionary<string, byte[]> Assets { get; } = new(StringComparer.Ordinal);
        internal HashSet<string> Notices { get; } = new(StringComparer.Ordinal);
        private int _imageBytes;
        private readonly HashSet<IElement> _tabPanels = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<IElement, (IElement Tab, IElement Panel)[]> _tabLists = new(ReferenceEqualityComparer.Instance);

        internal void DiscoverTabs(IDocument document)
        {
            foreach (IElement list in document.QuerySelectorAll("[role=tablist]"))
            {
                var tabs = new List<(IElement, IElement)>();
                foreach (IElement tab in list.QuerySelectorAll("[role=tab][aria-controls]"))
                {
                    if (document.GetElementById(tab.GetAttribute("aria-controls")!) is not { } panel ||
                        panel.GetAttribute("role") != "tabpanel" || !_tabPanels.Add(panel)) continue;
                    tabs.Add((tab, panel));
                }
                if (tabs.Count > 0) _tabLists.Add(list, tabs.ToArray());
            }
        }

        internal IEnumerable<Block> Blocks(IElement parent) =>
            parent.ChildNodes.SelectMany(Convert);

        private IEnumerable<Block> Convert(INode node)
        {
            if (node is IText text)
            {
                string value = Clean(text.Data);
                return value.Length > 0 ? [new Block("text", Text: value)] : [];
            }
            if (node is not IElement element || element.HasAttribute("hidden") || _tabPanels.Contains(element)) return [];
            BlockStyle? style = styles.For(element);
            return ConvertElement(element).Select(block => block.Style is null ? block with { Style = style } : block);
        }

        private IEnumerable<Block> ConvertElement(IElement element)
        {
            if (_tabLists.TryGetValue(element, out var tabs))
            {
                var groups = tabs.Select((tab, index) =>
                {
                    string label = Plain(tab.Tab);
                    Block[] content = Blocks(tab.Panel).ToArray();
                    return new Block("group", Title: label.Length == 0 ? $"Pestaña {index + 1}" : label,
                        Blocks: content.Length > 0 ? content : [new Block("text", Text: "Sin contenido.")],
                        Style: styles.For(tab.Panel));
                }).ToArray();
                int active = Array.FindIndex(tabs, tab => tab.Tab.GetAttribute("aria-selected") == "true");
                return [new Block("tabs", Blocks: groups, Default: Math.Max(active, 0))];
            }
            switch (element.LocalName)
            {
                case "script": case "style": case "template": case "noscript": case "iframe":
                case "canvas": case "audio": case "object": case "embed": case "svg":
                case "button": case "input": case "select": case "textarea": case "summary": case "form":
                    return [];
                case "output" when element.HasAttribute("data-dinter-sum") || element.HasAttribute("data-dinter-count"):
                    return [];
                case "header": case "main": case "section": case "article": case "aside": case "footer": case "div":
                    Block[] group = Blocks(element).ToArray();
                    return group.Length == 0 ? [] : [new Block("group", Blocks: group)];
                case "video":
                    return Video(element) is { } video ? [video] : Links(element);
                case "details":
                    var children = Blocks(element).ToArray();
                    string summary = Clean(element.Children.FirstOrDefault(e => e.LocalName == "summary")?.TextContent ?? "");
                    return children.Length == 0 ? [] :
                        [new Block("section", Title: summary.Length == 0 ? "Más información" : summary, Blocks: children,
                            Default: element.HasAttribute("open") ? 1 : 0)];
                case "progress": case "meter":
                    return [Progress(element)];
                case "table":
                    return Table(element);
                case "img":
                    return [Image(element)];
                case "a":
                    return Link(element) is { } link ? [link] : Prose(element, false);
                case "ul": case "ol":
                    bool ordered = element.LocalName == "ol";
                    var items = element.Children.Where(e => e.LocalName == "li").ToArray();
                    var list = string.Join("\n", items.Select((item, index) =>
                        (ordered ? $"{index + 1}. " : "• ") + Plain(item)));
                    return list.Length == 0 ? [] :
                        new[] { new Block("text", Text: list) }.Concat(items.SelectMany(Links));
                case "pre":
                    string pre = string.Concat(element.ChildNodes.Select(PlainNode)).Trim('\r', '\n');
                    return pre.Length == 0 ? [] : [new Block("text", Text: pre)];
                case "p": case "blockquote": case "figcaption":
                    return Prose(element, true);
                case "h1": case "h2": case "h3": case "h4": case "h5": case "h6":
                    string heading = Plain(element);
                    return heading.Length == 0 ? [] : [new Block("text", Title: heading, Text: heading)];
                default:
                    return Blocks(element);
            }
        }

        private IEnumerable<Block> Prose(IElement element, bool includeLinks)
        {
            string value = Plain(element);
            Block[] links = includeLinks ? Links(element).ToArray() : [];
            if (value.Length > 0 && !(links.Length == 1 && element.Children.Length == 1
                && element.Children[0].LocalName == "a" && value == links[0].Title))
                yield return new Block("text", Text: value, Spans: RichText(element));
            foreach (Block link in links) yield return link;
            foreach (IElement image in element.QuerySelectorAll("img:not([hidden])")) yield return Image(image);
            foreach (IElement item in element.QuerySelectorAll("video:not([hidden])"))
                if (Video(item) is { } video) yield return video with { Style = styles.For(item) };
        }

        private static Block Progress(IElement element)
        {
            double Read(string name, double fallback) => double.TryParse(element.GetAttribute(name), NumberStyles.Float,
                CultureInfo.InvariantCulture, out double value) && double.IsFinite(value) && Math.Abs(value) <= 1e12 ? value : fallback;
            bool meter = element.LocalName == "meter";
            double minimum = meter ? Read("min", 0) : 0;
            double maximum = Read("max", 1);
            if (maximum <= minimum) maximum = minimum + 1;
            double? position = element.HasAttribute("value") || meter ? Math.Clamp(Read("value", minimum), minimum, maximum) : null;
            string title = Clean(element.GetAttribute("aria-label") ?? element.GetAttribute("title") ?? Plain(element));
            return new Block("progress", Title: title.Length == 0 ? (meter ? "Medición" : "Progreso") : title,
                Minimum: minimum, Maximum: maximum, Value: position);
        }

        private static TextSpan[]? RichText(IElement element)
        {
            if (element.QuerySelector("strong,b,em,i,code,kbd,mark,br") is null) return null;
            return Fragments(element, null, null, null, null).Where(span => span.Text.Length > 0).ToArray();
        }

        private static IEnumerable<TextSpan> Fragments(INode node, bool? bold, bool? italic, bool? code, bool? highlight)
        {
            if (node is IText text)
            {
                yield return new TextSpan(Whitespace().Replace(text.Data, " "), bold, italic, code, highlight);
                yield break;
            }
            if (node is not IElement element || element.HasAttribute("hidden") ||
                element.LocalName is "script" or "style" or "template") yield break;
            if (element.LocalName == "br")
            {
                yield return new TextSpan("\n");
                yield break;
            }
            foreach (INode child in element.ChildNodes)
                foreach (TextSpan fragment in Fragments(child,
                    element.LocalName is "b" or "strong" ? true : bold,
                    element.LocalName is "i" or "em" ? true : italic,
                    element.LocalName is "code" or "kbd" ? true : code,
                    element.LocalName == "mark" ? true : highlight))
                    yield return fragment;
        }

        private Block? Video(IElement element)
        {
            IEnumerable<string?> urls = new[] { element.GetAttribute("src") }
                .Concat(element.Children.Where(child => child.LocalName == "source").Select(child => child.GetAttribute("src")));
            foreach (string? source in urls)
            {
                if (!Contract.TryVideoUrl(source, out Uri? url)) continue;
                string title = Clean(element.GetAttribute("aria-label") ?? element.GetAttribute("title") ?? "");
                return new Block("video", Title: title.Length == 0 ? "Vídeo" : title, Url: url.AbsoluteUri);
            }
            Notices.Add("Se omitieron los reproductores que no ofrecían una fuente MP4 por HTTPS.");
            return null;
        }

        private IEnumerable<Block> Links(IElement element) =>
            element.QuerySelectorAll("a[href]:not([hidden])").Select(Link).OfType<Block>();

        private Block? Link(IElement anchor)
        {
            string target = anchor.GetAttribute("href")?.Trim() ?? "";
            if (Uri.TryCreate(target, UriKind.Absolute, out var url) && url.Scheme is "http" or "https")
            {
                string label = Plain(anchor);
                return new Block("link", Title: label.Length == 0 ? url.Host : label, Url: url.AbsoluteUri, Style: styles.For(anchor));
            }
            if (target.Length > 0) Notices.Add("Se omitieron destinos que no son enlaces HTTP o HTTPS absolutos.");
            return null;
        }

        private Block[] Table(IElement element)
        {
            var rows = element.QuerySelectorAll("tr").Where(row => ReferenceEquals(row.Closest("table"), element))
                .Select(row => row.Children.Where(c => c.LocalName is "th" or "td").ToArray())
                .Where(cells => cells.Length > 0).ToArray();
            if (rows.Length == 0) return [new Block("text", Text: "Tabla sin filas.")];
            if (rows.SelectMany(row => row).Any(cell => cell.HasAttribute("rowspan") || cell.HasAttribute("colspan")))
            {
                Notices.Add("Las tablas con celdas combinadas se conservaron como texto por filas.");
                return [new Block("text", Text: string.Join("\n", rows.Select(row => string.Join("  |  ", row.Select(Plain)))))];
            }
            int columns = rows.Max(row => row.Length);
            bool header = rows[0].All(cell => cell.LocalName == "th") && rows.Length > 1;
            string[][] values = rows.Skip(header ? 1 : 0).Select(row => row.Select(Plain).ToArray()).ToArray();
            var fields = Enumerable.Range(0, columns).Select(index =>
            {
                string label = header && index < rows[0].Length ? Plain(rows[0][index]) : "";
                string[] column = values.Where(row => index < row.Length && row[index].Length > 0).Select(row => row[index]).ToArray();
                var parsed = column.Select(value => NumberCell().Match(value)).ToArray();
                string[] units = parsed.Select(match => match.Groups[2].Value).Distinct().ToArray();
                bool numeric = units.Length == 1 && parsed.All(match => match.Success &&
                    decimal.TryParse(match.Groups[1].Value, CultureInfo.InvariantCulture, out _));
                return new Field($"c{index + 1}", label.Length == 0 ? $"Columna {index + 1}" : label,
                    numeric ? "number" : "text", numeric && units[0].Length > 0 ? units[0] : null);
            }).ToArray();
            string id = $"tabla-{Data.Count + 1}";
            var records = values.Select(cells => cells.Select((cell, index) =>
                (fields[index].Id, Value: fields[index].Type == "number"
                    ? JsonSerializer.SerializeToElement(cell.Length == 0 ? (decimal?)null :
                        decimal.Parse(NumberCell().Match(cell).Groups[1].Value, CultureInfo.InvariantCulture))
                    : JsonSerializer.SerializeToElement(cell)))
                .ToDictionary(item => item.Id, item => item.Value, StringComparer.Ordinal)).ToArray();
            Data.Add(id, new Dataset(fields, records));
            string caption = Clean(element.Children.FirstOrDefault(child => child.LocalName == "caption")?.TextContent ?? "");
            var controls = new List<Block>();
            var filters = new List<Filter>();
            IElement? scope = element.Closest("section,article") ?? element.ParentElement;
            if (scope is not null && scope.QuerySelectorAll("table").Length == 1)
            {
                foreach (IElement select in scope.QuerySelectorAll("form select[name]"))
                {
                    Field? field = fields.FirstOrDefault(field => field.Type == "text" && Same(field.Label, select.GetAttribute("name")));
                    if (field is null) continue;
                    string selectorId = $"{id}-filtro-{filters.Count + 1}";
                    var entries = select.QuerySelectorAll("option").Select(option =>
                    {
                        string label = Plain(option);
                        string value = option.GetAttribute("value") ?? label;
                        return new SelectionOption(label, JsonSerializer.SerializeToElement(value.Length == 0 ? null : value));
                    }).Where(option => option.Label.Length > 0).ToArray();
                    if (entries.Length == 0) continue;
                    controls.Add(new Block("selector", Id: selectorId, Title: field.Label, Options: entries,
                        Style: styles.For(select)));
                    filters.Add(new Filter(field.Id, selectorId));
                }
                if (scope.QuerySelector("output[data-dinter-count]") is not null)
                    controls.Add(new Block("metric", Title: "Filas visibles", Table: id, Operation: "count"));
                foreach (IElement output in scope.QuerySelectorAll("output[data-dinter-sum]"))
                {
                    Field? field = fields.FirstOrDefault(field => field.Type == "number" && Same(field.Label, output.GetAttribute("data-dinter-sum")));
                    if (field is not null)
                        controls.Add(new Block("metric", Title: $"{field.Label} total", Table: id, Operation: "sum", Field: field.Id));
                }
            }
            BlockStyle style = styles.For(element) ?? new BlockStyle();
            string? tableHeader = styles.For(element.QuerySelector("thead"))?.Background;
            controls.Add(new Block("table", Id: id, Title: caption.Length > 0 ? caption : $"Tabla {Data.Count}",
                Dataset: id, Sort: true, Compare: true, Search: true, Filters: filters.Count > 0 ? filters.ToArray() : null,
                Style: style with { TableHeaderBackground = tableHeader }));
            return controls.ToArray();
        }

        private static bool Same(string label, string? candidate) =>
            CultureInfo.InvariantCulture.CompareInfo.Compare(label, candidate, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) == 0;

        private Block Image(IElement element)
        {
            string label = Clean(element.GetAttribute("alt") ?? "");
            string source = Uri.UnescapeDataString(element.GetAttribute("src") ?? "");
            string extension = Path.GetExtension(source).ToLowerInvariant();
            string[] parts = source.Split('/');
            if (extension is ".png" or ".jpg" or ".jpeg" &&
                parts.All(part => part.Length > 0 && part is not "." and not ".." &&
                    part.IndexOfAny(['\\', ':', '?', '#']) < 0 && !part.EndsWith('.') && !part.EndsWith(' ')))
            {
                try
                {
                    string path = Package.SafeResourceFile(root, source);
                    long size = new FileInfo(path).Length;
                    if (size <= Package.MaxResource && size <= 60L * 1024 * 1024 - _imageBytes)
                    {
                        byte[] bytes = File.ReadAllBytes(path);
                        string name = $"recursos/imagen-{Assets.Count + 1}{extension}";
                        Package.ValidateImage(name, bytes);
                        Assets.Add(name, bytes);
                        _imageBytes += bytes.Length;
                        return new Block("image", Text: label.Length == 0 ? "Imagen del documento original" : label,
                            Resource: name);
                    }
                }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
                    or ArgumentException) { }
            }
            Notices.Add("Se omitieron imágenes remotas, inaccesibles o de un tipo no admitido.");
            return new Block("text", Text: label.Length == 0 ? "Imagen sin importar." : $"Imagen sin importar: {label}");
        }
    }

    private static string Plain(IElement element) =>
        Clean(string.Concat(element.ChildNodes.Select(PlainNode)));

    private static string PlainNode(INode node) => node switch
    {
        IText text => text.Data,
        IElement { LocalName: "br" } => " ",
        IElement element when !element.HasAttribute("hidden") &&
            element.LocalName is not ("script" or "style" or "template" or "iframe" or "svg") =>
            string.Concat(element.ChildNodes.Select(PlainNode)),
        _ => ""
    };

    private static string Clean(string text) => Whitespace().Replace(text, " ").Trim();
    [GeneratedRegex(@"\s+")] private static partial Regex Whitespace();
    [GeneratedRegex(@"^([+-]?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?)(?:\s*([%€A-Za-z]{1,6}))?$")]
    private static partial Regex NumberCell();
}
