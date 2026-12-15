using System.Globalization;

namespace Documentos;

public sealed record InspectorField(string Label, string Value, string[]? Choices = null, string[]? ChoiceLabels = null,
    bool UseLabelAsWritten = false, bool Multiline = false);

public sealed record PresentationInspector(InspectorField[] Fields, Func<string[], Document> Apply,
    Func<string[],PresentationInspector>? Next = null, string? Hint = null, bool CanApply = true);

public static class AuthoringPresentation
{
    public static IReadOnlyList<int> PreviewWidths { get; } = Array.AsReadOnly(new[]{0,320,390,768,1024,1440});
    public static string[] PreviewLabels => PreviewWidths.Select(n=>n==0 ? UiText.Get("PreviewFit") : n.ToString()).ToArray();
    public static PresentationInspector InlineNote(Document document, string pageId, int index, int start, int end)
    {
        var page = document.Pages.Single(p => p.Id == pageId);
        var block = AuthoringEditorSession.BlocksForEditing(page).ElementAt(index);
        int position = 0;
        var existing = RichTextEditing.RenderSpans(block).FirstOrDefault(s => (position += s.Text.Length) > start);
        return new([new("ReadingNote", existing?.Note ?? "", Multiline:true)], values =>
        {
            string note = values[0].Trim();
            var updated = Format(document, pageId, index, start, end, note.Length == 0 ? "clearNote" : "note", note);
            Contract.Validate(updated);
            return updated;
        });
    }

    public static Document Format(Document document, string pageId, int index, int start, int end,
        string command, string? target = null)
    {
        if (command == "link")
        {
            target = target?.Trim();
            if (string.IsNullOrEmpty(target)) command = "unlink";
            else if (document.Pages.Any(page => page.Id == target)) command = "page";
            else command = "url";
        }
        var formatted = Replace(document, pageId, index, block => RichTextEditing.Format(block, start, end, command, target));
        if (command == "note") return DocumentPresentation.Upgrade(formatted) with { Version=3 };
        return target is not null && command is ("page" or "url") ? DocumentPresentation.Upgrade(formatted) : formatted;
    }

    public static Document Replace(Document document, string pageId, int index, Func<Block, Block> update) =>
        ChangeSiblings(document, pageId, index, (items, position, _) =>
        {
            var copy = (Block[])items.Clone();
            copy[position] = update(copy[position]);
            return copy;
        });

    public static Document Move(Document document, string pageId, int index, int offset) =>
        ChangeSiblings(document, pageId, index, (items, position, _) =>
        {
            int other = position + offset;
            if (other < 0 || other >= items.Length) return items;
            var copy = (Block[])items.Clone();
            (copy[position], copy[other]) = (copy[other], copy[position]);
            return copy;
        });

    public static Document MoveTo(Document document, string pageId, int index, int target) =>
        ChangeSiblings(document, pageId, index, (items, position, _) =>
        {
            if (target == position || target < 0 || target >= items.Length) return items;
            var ordered = items.ToList();
            ordered.RemoveAt(position);
            ordered.Insert(target, items[position]);
            return ordered.ToArray();
        });

    public static Document GroupWithNext(Document document, string pageId, int index) =>
        ChangeSiblings(document, pageId, index, (items, position, parent) =>
        {
            Contract.Need(parent?.Type != "tabs" && position + 1 < items.Length, UiText.Get("PresentationGroupNeedsNext"));
            Block group = new("group", Blocks: items[position..(position + 2)],
                Style: new(Layout: new FlowLayout(Columns: 2, MinimumWidth: 250, Gap: 12)));
            return [..items[..position], group, ..items[(position + 2)..]];
        });

    internal static Document ChangeSiblings(Document document, string pageId, int index,
        Func<Block[], int, Block?, Block[]> change)
    {
        int visited = 0;
        bool applied = false;
        Block[] Visit(Block[] blocks, Block? parent = null)
        {
            for (int position = 0; position < blocks.Length; position++)
            {
                var block = blocks[position];
                if (visited++ == index) { applied = true; return change(blocks, position, parent); }
                if (block.Blocks is not { } children) continue;
                var revised = Visit(children, block);
                if (!applied) continue;
                var copy = (Block[])blocks.Clone();
                int selected = block.Type == "tabs" ? Array.IndexOf(revised, children[block.Default]) : -1;
                copy[position] = block with { Blocks = revised, Default = block.Type == "tabs" && selected >= 0 ? selected : block.Default };
                return copy;
            }
            return blocks;
        }

        var result = UpdatePage(document, pageId, page => page with { Blocks = Visit(page.Blocks) });
        Contract.Need(applied, UiText.Get("AuthoringSelectedBlock"));
        return result;
    }

    private static Document UpdatePage(Document document, string id, Func<Page, Page> update) =>
        document with { Pages = document.Pages.Select(page => page.Id == id ? update(page) : page).ToArray() };

    public static Document AddDataBlock(Document document, string pageId, int parentIndex, bool chart)
    {
        var (withData, block) = CreateDataBlock(document, chart);
        if (parentIndex >= 0)
        {
            var parent = Document.Walk(withData.Pages.First(page => page.Id == pageId).Blocks).ElementAt(parentIndex);
            if (parent.Type is "group" or "section")
                return Replace(withData, pageId, parentIndex, item => item with { Blocks = AddTo(item.Blocks!) });
        }
        return UpdatePage(withData, pageId, page => page with { Blocks = AddTo(page.Blocks) });

        Block[] AddTo(Block[] siblings) => siblings is [var first] && first == AuthoringEditorSession.EmptyParagraph
            ? [block] : [..siblings, block];
    }

    public static (Document Document, Block Block) CreateDataBlock(Document document, bool chart)
    {
        if (chart) document = DocumentPresentation.Upgrade(document);
        string suffix = Guid.NewGuid().ToString("N");
        string id = "data-" + suffix;
        var dataset = new Dataset([new("category", UiText.Get("PresentationCategory"), "text"),
            new("value", UiText.Get("PresentationMeasure"), "number")], []);
        var withData = ChangeData(document, id, dataset);
        var block = chart
            ? new Block("chart", Id: "chart-" + suffix, Title: UiText.Get("PresentationChart"), Dataset: id,
                Chart: new("category", "value"))
            : new Block("table", Id: "table-" + suffix, Title: UiText.Get("AuthoringSelectedTable"), Dataset: id, Sort: true);
        return (withData, block);
    }

    public static Document ChangeRow(Document document, string dataset, int index, bool add)
    {
        var data = document.Datasets[dataset];
        var rows = data.Rows.ToList();
        if (add)
        {
            var row=new Dictionary<string,System.Text.Json.JsonElement>(StringComparer.Ordinal);
            if (document.Live?.Datasets?.GetValueOrDefault(dataset) is { } spec)
                row[spec.Key]=System.Text.Json.JsonSerializer.SerializeToElement("row-"+Guid.NewGuid().ToString("N")[..8]);
            rows.Add(row);
        }
        else rows.RemoveAt(index);
        return ChangeData(document, dataset, data with { Rows = rows.ToArray() });
    }

    private static Document ChangeData(Document document, string id, Dataset value) =>
        document with { Data = new(document.Datasets, StringComparer.Ordinal) { [id] = value } };

    public static PresentationInspector Dataset(Document document, string dataset)
    {
        var data = document.Datasets[dataset];
        return new(data.Fields.SelectMany(field => new InspectorField[]
        {
            new("PresentationFieldLabel", field.Label),
            new("PresentationUnit", field.Unit ?? ""),
            new("PresentationType", field.Type, ["text", "number", "boolean"])
        }).Concat([
            new("PresentationNewField", ""), new("PresentationUnit", ""), new("PresentationType", "text", ["text", "number", "boolean"])
        ]).ToArray(), values =>
        {
            var fields = data.Fields.Select((field, index) => field with
            {
                Label = values[index * 3].Trim(), Unit = Optional(values[index * 3 + 1]), Type = values[index * 3 + 2]
            }).ToList();
            if (Optional(values[^3]) is { } label)
                fields.Add(new("field-" + Guid.NewGuid().ToString("N"), label, values[^1], Optional(values[^2])));
            return ChangeData(document, dataset, data with { Fields = fields.ToArray() });
        });
    }

    public static PresentationInspector Chart(Document document, string pageId, int index, Block block)
    {
        var spec = block.Chart!;
        return new([
            new("PresentationDataset", block.Dataset!, document.Datasets.Keys.ToArray()),
            new("PresentationCategory", spec.Category, Fields("text")),
            new("PresentationMeasure", spec.Value, Fields("number")),
            new("PresentationLimit", Number(spec.Limit)),
            new("PresentationPositive", spec.PositiveColor ?? ""),
            new("PresentationNegative", spec.NegativeColor ?? "")
        ], values => Replace(document, pageId, index, item => item with
        {
            Dataset = values[0], Chart = new(values[1], values[2], Integer(values[3]) ?? 12,
                Optional(values[4]), Optional(values[5]))
        }));

        string[] Fields(string type) => document.Datasets.Values.SelectMany(data => data.Fields)
            .Where(field => field.Type == type).Select(field => field.Id).Distinct(StringComparer.Ordinal).ToArray();
    }

    public static PresentationInspector Style(Document document, string pageId, int index, string scope)
    {
        var page = document.Pages.First(page => page.Id == pageId);
        var block = index < 0 ? null : Document.Walk(page.Blocks).ElementAt(index);
        BlockStyle? current = scope switch
        {
            "themePage" => document.Theme?.Page,
            "themeText" => document.Theme?.Text,
            "themeGroup" => document.Theme?.Group,
            _ => block is null ? page.Style : block.Style
        };
        var style = current ?? new();
        bool group = scope == "themeGroup" || scope == "local" && block?.Type == "group";
        var fields = new List<InspectorField>
        {
            new("PresentationForeground", style.Foreground ?? ""), new("PresentationBackground", style.Background ?? ""),
            new("PresentationBorder", style.BorderColor ?? ""), new("PresentationBorderWidth", Number(style.BorderWidth)),
            new("PresentationRadius", Number(style.Radius)), new("PresentationFontSize", Number(style.FontSize)),
            new("PresentationFontFamily", style.FontFamily ?? ""), new("PresentationFontWeight", Number(style.FontWeight)),
            new("PresentationAlignment", style.Alignment ?? "", ["", "left", "center", "right", "justify"]),
            new("PresentationMaxWidth", Number(style.MaxWidth))
        };
        if (group)
        {
            fields.Add(new("PresentationColumns", Number(style.Layout?.Columns)));
            fields.Add(new("PresentationMinWidth", Number(style.Layout?.MinimumWidth)));
            fields.Add(new("PresentationGap", Number(style.Layout?.Gap)));
            fields.Add(new("PresentationReverse", style.Layout?.Reverse == true ? "true" : "false", ["false", "true"]));
        }
        return new(fields.ToArray(), values =>
        {
            BlockStyle? updated = style with
            {
                Foreground = Optional(values[0]), Background = Optional(values[1]), BorderColor = Optional(values[2]),
                BorderWidth = Decimal(values[3]), Radius = Decimal(values[4]), FontSize = Decimal(values[5]),
                FontFamily = Optional(values[6]), FontWeight = Integer(values[7]), Alignment = Optional(values[8]),
                MaxWidth = Decimal(values[9]),
                Layout = group ? values[10..13].All(string.IsNullOrWhiteSpace) && values[13] != "true" ? null :
                    new(Integer(values[10]) ?? 0, Decimal(values[11]) ?? 160, Decimal(values[12]) ?? 0, values[13] == "true") : style.Layout
            };
            if (updated == new BlockStyle()) updated = null;
            if (scope == "local") return block is null ? UpdatePage(document, pageId, item => item with { Style = updated }) :
                Replace(document, pageId, index, item => item with { Style = updated });
            var theme = document.Theme ?? new();
            theme = scope switch
            {
                "themePage" => theme with { Page = updated },
                "themeText" => theme with { Text = updated },
                _ => theme with { Group = updated }
            };
            if (theme == new DocumentTheme()) return document with { Theme = null };
            return DocumentPresentation.Upgrade(document) with { Theme = theme };
        });
    }

    private static string? Optional(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static string Number(double? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";
    private static double? Decimal(string value) => Optional(value) is not { } text ? null :
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double result) && double.IsFinite(result)
            ? result : throw new InvalidDataException(UiText.Format("PresentationInvalidNumber", value));
    private static int? Integer(string value) => Optional(value) is not { } text ? null :
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result)
            ? result : throw new InvalidDataException(UiText.Format("PresentationInvalidNumber", value));
}
