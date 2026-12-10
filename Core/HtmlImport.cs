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
    private const int MaxDepth = 64;

    public static ImportedHtml Read(string source) => Read(source, preserveNavigation: false);

    internal static ImportedHtml ReadForAuthoring(string source) => Read(source, preserveNavigation: true);

    private static ImportedHtml Read(string source, bool preserveNavigation)
    {
        var input = new FileInfo(source);
        Contract.Need(input.Length <= 4 * 1024 * 1024, UiText.Get("HtmlTooLarge"));
        using FileStream stream = input.OpenRead();
        using var html = new HtmlParser(new HtmlParserOptions { IsScripting = false }).ParseDocument(stream);
        CheckTreeDepth(html);
        var styles = new HtmlStyles(html, input.DirectoryName!);
        var conversion = new Conversion(input.DirectoryName!, styles);
        conversion.DiscoverTabs(html);
        if (preserveNavigation) conversion.DiscoverPages(html);
        if (html.QuerySelector("style,link[rel~=stylesheet],[style]") is not null)
            conversion.Notices.Add(UiText.Get("ImportStyles"));
        if (html.QuerySelector("script,[onclick],[onload],form,input,button,select,iframe,canvas,audio,object,embed,svg") is not null)
            conversion.Notices.Add(UiText.Get("SkippedScripts"));

        var title = Clean(html.Title ?? "");
        if (title.Length == 0) title = Clean(html.Body?.QuerySelector("h1")?.TextContent ?? "");
        if (title.Length == 0) title = Path.GetFileNameWithoutExtension(source);
        Block[] blocks = html.Body is null ? [] : conversion.Blocks(html.Body).ToArray();
        Contract.Need(blocks.Length != 0, UiText.Get("NoImportableElements"));
        var document = new Document(Contract.Format, Contract.Version, title,
            conversion.FinishPages(new Page("contenido", title, blocks, conversion.PageBackground(html.Body ?? html.DocumentElement),
                HideTitle: html.Body?.QuerySelector("h1") is not null)),
            conversion.Data.Count == 0 ? null : conversion.Data);
        return new ImportedHtml(document, conversion.Assets, conversion.Notices.Order(StringComparer.Ordinal).ToArray());
    }

    private static void CheckTreeDepth(INode root)
    {
        var pending = new Stack<(INode Node, int Depth)>();
        pending.Push((root, 0));
        while (pending.TryPop(out var entry))
        {
            Contract.Need(entry.Depth <= MaxDepth, UiText.Get("HtmlStructureTooLarge"));
            foreach (INode child in entry.Node.ChildNodes)
                pending.Push((child, entry.Depth + 1));
        }
    }

    private sealed class Conversion(string root, HtmlStyles styles)
    {
        internal Dictionary<string, Dataset> Data { get; } = new(StringComparer.Ordinal);
        internal Dictionary<string, byte[]> Assets { get; } = new(StringComparer.Ordinal);
        internal HashSet<string> Notices { get; } = new(StringComparer.Ordinal);
        private int _imageBytes;
        private readonly HashSet<IElement> _tabPanels = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<IElement, (IElement Tab, IElement Panel)[]> _tabLists = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<string, IElement> _targets = new(StringComparer.Ordinal);
        private readonly Dictionary<IElement, string> _pageIds = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<IElement, Page> _pages = new(ReferenceEqualityComparer.Instance);

        internal void DiscoverPages(IDocument document)
        {
            var anchors = document.QuerySelectorAll("a[href^='#']");
            if (anchors.Length == 0) return;
            var elements = new Dictionary<string, IElement>(StringComparer.Ordinal);
            foreach (IElement element in document.QuerySelectorAll("[id]"))
                if (!string.IsNullOrEmpty(element.Id)) elements.TryAdd(element.Id, element);
            var ids = new HashSet<string>(StringComparer.Ordinal) { "contenido" };
            var nextSuffix = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (IElement anchor in anchors)
            {
                string fragment = Uri.UnescapeDataString(anchor.GetAttribute("href")!.Trim()[1..]);
                if (_targets.ContainsKey(fragment) || !elements.TryGetValue(fragment, out var target) ||
                    target.ParentElement is null || target.Closest("[hidden], [role=tabpanel], details, table, ul, ol") is not null ||
                    !(HeadingLevel(target) < 7 || target.LocalName is "section" or "article" or "div")) continue;
                string baseId = new(fragment.Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '-').ToArray());
                string id = baseId;
                if (!ids.Add(id))
                {
                    int suffix = nextSuffix.GetValueOrDefault(baseId, 2);
                    do { id = $"{baseId}-{suffix++}"; } while (!ids.Add(id));
                    nextSuffix[baseId] = suffix;
                }
                _targets.Add(fragment, target);
                _pageIds.Add(target, id);
            }
        }

        internal BlockStyle? PageBackground(IElement? element)
        {
            for (; element is not null; element = element.ParentElement)
                if (styles.For(element)?.Background is { } color) return new BlockStyle(Background: color);
            return null;
        }

        internal Page[] FinishPages(Page index)
        {
            if (_targets.Count == 0) return [index];
            var pages = new[] { index }.Concat(_targets.Values.Where(_pages.ContainsKey).Select(target => _pages[target])).ToArray();
            var ids = pages.Select(page => page.Id).ToHashSet(StringComparer.Ordinal);
            Block Resolve(Block block)
            {
                if (block.Page is { } id && !ids.Contains(id))
                {
                    Notices.Add(UiText.Get("SkippedLink"));
                    return new Block("text", Text: block.Title, Style: block.Style);
                }
                return block.Blocks is { } children ? block with { Blocks = children.Select(Resolve).ToArray() } : block;
            }
            return pages.Select(page => page with { Blocks = page.Blocks.Select(Resolve).ToArray() }).ToArray();
        }

        private static int HeadingLevel(IElement element) => element.LocalName is "h1" or "h2" or "h3" or "h4" or "h5" or "h6"
            ? element.LocalName[1] - '0' : 7;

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

        internal IEnumerable<Block> Blocks(IElement parent, int depth = 0)
        {
            Contract.Need(depth <= MaxDepth, UiText.Get("HtmlStructureTooLarge"));
            INode[] nodes = parent.ChildNodes.ToArray();
            return Flow(nodes, 0, nodes.Length, depth);
        }

        private IEnumerable<Block> Flow(INode[] nodes, int start, int end, int depth)
        {
            for (int i = start; i < end; i++)
            {
                if (nodes[i] is not IElement element || !_pageIds.TryGetValue(element, out string? id))
                {
                    foreach (Block block in Convert(nodes[i], depth)) yield return block;
                    continue;
                }

                int level = HeadingLevel(element);
                int next = i + 1;
                if (level < 7)
                    while (next < end && (nodes[next] is not IElement sibling ||
                        (HeadingLevel(sibling) > level && !(HeadingLevel(sibling) == 7 && _pageIds.ContainsKey(sibling))))) next++;
                Block[] content = Convert(element, depth).Concat(Flow(nodes, i + 1, next, depth)).ToArray();
                i = next - 1;
                if (content.Length == 0) continue;
                string title = level < 7 ? Plain(element) : Clean(element.QuerySelector("h1,h2,h3,h4,h5,h6")?.TextContent ?? "");
                if (title.Length == 0) title = element.Id ?? id;
                var background = PageBackground(level < 7 ? element.ParentElement : element);
                _pages[element] = new Page(id, title, content, background, HideTitle: true);
                yield return new Block("link", Title: title, Page: id);
            }
        }

        private IEnumerable<Block> Convert(INode node, int depth)
        {
            if (node is IText text)
            {
                string value = Clean(text.Data);
                return value.Length > 0 ? [new Block("text", Text: value)] : [];
            }
            if (node is not IElement element || element.HasAttribute("hidden") || _tabPanels.Contains(element)) return [];
            BlockStyle? style = styles.For(element);
            return ConvertElement(element, depth + 1).Select(block => block.Style is null ? block with { Style = style } : block);
        }

        private IEnumerable<Block> ConvertElement(IElement element, int depth)
        {
            if (_tabLists.TryGetValue(element, out var tabs))
            {
                var groups = tabs.Select((tab, index) =>
                {
                    string label = Plain(tab.Tab);
                    Block[] content = Blocks(tab.Panel, depth).ToArray();
                    return new Block("group", Title: label.Length == 0 ? UiText.Format("TabNumber", index + 1) : label,
                        Blocks: content.Length > 0 ? content : [new Block("text", Text: UiText.Get("EmptyContent"))],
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
                    Block[] group = Blocks(element, depth).ToArray();
                    return group.Length == 0 ? [] : [new Block("group", Blocks: group)];
                case "video":
                    return Video(element) is { } video ? [video] : Links(element);
                case "details":
                    var children = Blocks(element, depth).ToArray();
                    string summary = Clean(element.Children.FirstOrDefault(e => e.LocalName == "summary")?.TextContent ?? "");
                    return children.Length == 0 ? [] :
                        [new Block("section", Title: summary.Length == 0 ? UiText.Get("MoreInformation") : summary, Blocks: children,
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
                    if (_targets.Count > 0 && element.QuerySelectorAll("a[href^='#']").Any(anchor => PageLink(anchor) is not null))
                        return LinkedList(element, items, ordered, depth);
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
                    return Blocks(element, depth);
            }
        }

        private IEnumerable<Block> LinkedList(IElement list, IElement[] items, bool ordered, int depth)
        {
            bool reversed = ordered && list.HasAttribute("reversed");
            long number = int.TryParse(list.GetAttribute("start"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int start)
                ? start : reversed ? items.Length : 1;
            foreach (IElement item in items)
            {
                if (int.TryParse(item.GetAttribute("value"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)) number = value;
                string marker = ordered ? FormattableString.Invariant($"{number}. ") : "• ";
                number += reversed ? -1 : 1;
                Block[] content = Blocks(item, depth).ToArray();
                if (content.Length == 0) continue;
                if (content[0] is { Type: "link", Title: { } title } link)
                    content[0] = link with { Title = marker + title };
                else if (content[0] is { Type: "text", Title: null, Text: { } text } prose)
                    content[0] = prose with { Text = marker + text, Spans = prose.Spans is { } spans ? [new TextSpan(marker), .. spans] : null };
                else
                    yield return new Block("text", Text: marker.TrimEnd());
                foreach (Block block in content) yield return block;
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
            return new Block("progress", Title: title.Length == 0 ? (meter ? UiText.Get("Measurement") : UiText.Get("Progress")) : title,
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
                return new Block("video", Title: title.Length == 0 ? UiText.Get("Video") : title, Url: url.AbsoluteUri);
            }
            Notices.Add(UiText.Get("SkippedVideo"));
            return null;
        }

        private IEnumerable<Block> Links(IElement element) =>
            element.QuerySelectorAll("a[href]:not([hidden])").Select(Link).OfType<Block>();

        private Block? Link(IElement anchor)
        {
            if (PageLink(anchor) is { } pageLink) return pageLink;
            string target = anchor.GetAttribute("href")?.Trim() ?? "";
            if (Contract.TryWebLink(target, out var url))
            {
                string label = Plain(anchor);
                return new Block("link", Title: label.Length == 0 ? url.Host : label, Url: url.AbsoluteUri, Style: styles.For(anchor));
            }
            if (target.Length > 0) Notices.Add(UiText.Get("SkippedLink"));
            return null;
        }

        private Block? PageLink(IElement anchor)
        {
            string href = anchor.GetAttribute("href")?.Trim() ?? "";
            if (!href.StartsWith('#') || !_targets.TryGetValue(Uri.UnescapeDataString(href[1..]), out var target)) return null;
            string title = Plain(anchor);
            return new Block("link", Title: title.Length == 0 ? target.Id : title, Page: _pageIds[target], Style: styles.For(anchor));
        }

        private Block[] Table(IElement element)
        {
            var rows = element.QuerySelectorAll("tr").Where(row => ReferenceEquals(row.Closest("table"), element))
                .Select(row => row.Children.Where(c => c.LocalName is "th" or "td").ToArray())
                .Where(cells => cells.Length > 0).ToArray();
            if (rows.Length == 0) return [new Block("text", Text: UiText.Get("EmptyTable"))];
            if (rows.SelectMany(row => row).Any(cell => cell.HasAttribute("rowspan") || cell.HasAttribute("colspan")))
            {
                Notices.Add(UiText.Get("MergedCells"));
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
                return new Field($"c{index + 1}", label.Length == 0 ? UiText.Format("ColumnNumber", index + 1) : label,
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
                    controls.Add(new Block("metric", Title: UiText.Get("VisibleRows"), Table: id, Operation: "count"));
                foreach (IElement output in scope.QuerySelectorAll("output[data-dinter-sum]"))
                {
                    Field? field = fields.FirstOrDefault(field => field.Type == "number" && Same(field.Label, output.GetAttribute("data-dinter-sum")));
                    if (field is not null)
                        controls.Add(new Block("metric", Title: $"{field.Label} total", Table: id, Operation: "sum", Field: field.Id));
                }
            }
            BlockStyle style = styles.For(element) ?? new BlockStyle();
            string? tableHeader = styles.For(element.QuerySelector("thead"))?.Background;
            controls.Add(new Block("table", Id: id, Title: caption.Length > 0 ? caption : UiText.Format("TableNumber", Data.Count),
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
                        return new Block("image", Text: label.Length == 0 ? UiText.Get("OriginalImage") : label,
                            Resource: name);
                    }
                }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
                    or ArgumentException) { }
            }
            Notices.Add(UiText.Get("SkippedImages"));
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
