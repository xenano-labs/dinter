using System.Globalization;
using System.Text.Json;

namespace Documentos;

public sealed record DesignerTool(string Kind, string Label);
public sealed record DesignerToolGroup(string Label, DesignerTool[] Tools);

public static class AuthoringDesigner
{
    public static (Page Page, IReadOnlyDictionary<Block, int> Indices) IndexPage(Page page)
    {
        var indices = new Dictionary<Block, int>(ReferenceEqualityComparer.Instance);
        int next = 0;
        return (page with { Blocks = Copy(page.Blocks) }, indices);

        Block[] Copy(Block[] blocks) => blocks.Select(block =>
        {
            int index = next++;
            var copy = block with { Blocks = block.Blocks is { } children ? Copy(children) : null };
            indices.Add(copy, index);
            return copy;
        }).ToArray();
    }

    public static async Task<byte[]> ReadMediaAsync(Stream source, string name, CancellationToken token)
    {
        using var buffer = new MemoryStream();
        await CopyLimitedAsync(source, buffer, Package.MaxResource, name, token).ConfigureAwait(false);
        return buffer.ToArray();
    }

    public static async Task<T> ReadSpreadsheetAsync<T>(Stream source, string name, Func<string, Task<T>> read,
        CancellationToken token)
    {
        string extension = Path.GetExtension(name).ToLowerInvariant();
        Contract.Need(extension is ".csv" or ".xlsx" or ".xls", UiText.Get("AuthoringImportTable"));
        var directory = Directory.CreateTempSubdirectory("dinter-sheet-");
        string file = Path.Combine(directory.FullName, "data" + extension);
        try
        {
            await using (var destination = File.Create(file))
                await CopyLimitedAsync(source, destination, AuthoringAttachment.MaxFileBytes, name, token);
            return await read(file);
        }
        finally
        {
            File.Delete(file);
            directory.Delete();
        }
    }

    private static async Task CopyLimitedAsync(Stream source, Stream destination, long limit, string name, CancellationToken token)
    {
        byte[] buffer = new byte[81920];
        long length = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
        {
            length += read;
            Contract.Need(length <= limit, UiText.Format("AuthoringAttachmentSize", name));
            await destination.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
        }
    }

    public static IReadOnlyList<DesignerToolGroup> Toolbox { get; } =
    [
        new("AuthoringInsertStructure", [new("page", "AuthoringToolPage"), new("section", "AuthoringToolSection"),
            new("group", "AuthoringToolGroup"), new("heading", "AuthoringToolHeading"), new("text", "AuthoringToolText")]),
        new("AuthoringInsertData", [new("table", "AuthoringToolTable"), new("chart", "AuthoringToolChart"),
            new("spreadsheet", "AuthoringToolSpreadsheet")]),
        new("AuthoringInsertInteractive", [new("input", "AuthoringToolInput"), new("selector", "AuthoringToolSelector"),
            new("progress", "AuthoringToolProgress"), new("metric", "AuthoringToolMetric"), new("tabs", "AuthoringToolTabs")]),
        new("AuthoringInsertMedia", [new("image", "AuthoringToolImage"), new("video", "AuthoringToolVideo"),
            new("audio", "AuthoringToolAudio"), new("youtube", "AuthoringToolYouTube"), new("link", "AuthoringToolLink")])
    ];

    internal static (Document Document, Block Block) Create(Document document, string kind)
    {
        string title = UiText.Get(Toolbox.SelectMany(group => group.Tools).Single(tool => tool.Kind == kind).Label);
        if (kind is "table" or "chart")
        {
            var (withData, block) = AuthoringPresentation.CreateDataBlock(document, kind == "chart");
            return (AuthoringPresentation.ChangeRow(withData, block.Dataset!, 0, add: true), block);
        }
        return (document, kind switch
        {
            "text" => new("text", Text: ""),
            "heading" => new("text", Title: title, Text: title),
            "section" => new("section", Title: title, Default: 1, Blocks: [AuthoringEditorSession.EmptyParagraph]),
            "group" => new("group", Blocks: [AuthoringEditorSession.EmptyParagraph]),
            "tabs" => new("tabs", Blocks: [Panel(1), Panel(2)]),
            "progress" => new("progress", Title: title, Minimum: 0, Maximum: 100, Value: 50),
            "input" => new("input", Id: "input-" + Guid.NewGuid().ToString("N"), Title: title, InputKind: "text", Clearable: true),
            "selector" => new("selector", Id: "selector-" + Guid.NewGuid().ToString("N"), Title: title,
                Options: [new(UiText.Get("AuthoringOptionAll"), JsonSerializer.SerializeToElement<object?>(null)),
                    new(UiText.Format("AuthoringOptionNumber", 1), JsonSerializer.SerializeToElement(UiText.Format("AuthoringOptionNumber", 1)))]),
            "metric" => new("metric", Title: title,
                Table: document.AllBlocks().FirstOrDefault(block => block.Type == "table")?.Id ??
                    throw new InvalidDataException(UiText.Get("AuthoringMetricNeedsTable")), Operation: "count"),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        });
    }

    internal static Block Panel(int index) => new("group", Title: UiText.Format("AuthoringTabNumber", index),
        Blocks: [AuthoringEditorSession.EmptyParagraph]);

    private static readonly string[] InputKinds =
        ["text", "multiline", "number", "range", "date", "time", "email", "tel", "url", "color", "checkbox", "switch"];
    private static readonly string[] MetricOperations = ["count", "sum", "min", "max", "average"];

    public static string? SettingsLabel(string kind) => kind switch
    {
        "input" => "AuthoringInputSettings",
        "selector" => "AuthoringSelectorSettings",
        "progress" => "AuthoringProgressSettings",
        "metric" => "AuthoringMetricSettings",
        "tabs" => "AuthoringTabSettings",
        "table" => "AuthoringTableSettings",
        _ => null
    };

    public static PresentationInspector Settings(Document document, string page, int index)
    {
        var block = BlockAt(document, page, index);
        var (fields, update) = block.Type switch
        {
            "input" => InputOptions(block),
            "selector" => SelectorOptions(block),
            "progress" => ProgressOptions(block),
            "metric" => MetricOptions(document, block),
            "tabs" => TabOptions(block),
            "table" => TableOptions(document, block),
            _ => throw new ArgumentException(nameof(index))
        };
        return new(fields, values => AuthoringPresentation.Replace(document, page, index, item => update(item, values)));
    }

    public static Document AddTab(Document document, string page, int index) =>
        AuthoringPresentation.Replace(document, page, index, tabs => tabs with
        {
            Blocks = [..tabs.Blocks!, Panel(tabs.Blocks!.Length + 1)]
        });

    private static Block BlockAt(Document document, string page, int index) =>
        AuthoringEditorSession.BlocksForEditing(document.Pages.Single(item => item.Id == page)).ElementAt(index);

    private static string Dimension(double? value) => value?.ToString(CultureInfo.CurrentCulture) ?? "";
    private static string? Optional(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static double? ReadDimension(string value) => Optional(value) is not { } text ? null :
        double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out double result) && double.IsFinite(result)
            ? result : throw new InvalidDataException(UiText.Format("PresentationInvalidNumber", value));

    private static (InspectorField[], Func<Block, string[], Block>) InputOptions(Block block) =>
        ([
            new("AuthoringInputKind", block.InputKind!, InputKinds,
                InputKinds.Select(kind => UiText.Get("AuthoringInputKind_" + kind)).ToArray()),
            new("AuthoringInputHint", block.Placeholder ?? ""),
            new("AuthoringInputInitial", block.InputKind is "number" or "range" &&
                double.TryParse(block.Initial, NumberStyles.Float, CultureInfo.InvariantCulture, out double initial)
                    ? Dimension(initial) : block.Initial ?? ""),
            Toggle("AuthoringClearable", block.Clearable),
            new("AuthoringMinimum", Dimension(block.Minimum)),
            new("AuthoringMaximum", Dimension(block.Maximum))
        ], (item, values) => item with
        {
            InputKind = values[0], Placeholder = Optional(values[1]),
            Initial = values[0] is "number" or "range"
                ? ReadDimension(values[2])?.ToString(CultureInfo.InvariantCulture) : Optional(values[2]),
            Clearable = Enabled(values[3]), Minimum = values[0] == "range" ? ReadDimension(values[4]) ?? 0 : null,
            Maximum = values[0] == "range" ? ReadDimension(values[5]) ?? 100 : null
        });

    private static (InspectorField[], Func<Block, string[], Block>) SelectorOptions(Block block)
    {
        string[] types = ["null", "text", "number", "boolean"];
        string[] labels = ["AuthoringOptionAll", "AuthoringInputKind_text", "AuthoringInputKind_number", "AuthoringBoolean"];
        var fields = new List<InspectorField> { new("AuthoringInitialPosition", Dimension(block.Default + 1)) };
        foreach (var option in block.Options!.Append(new("", JsonSerializer.SerializeToElement(""))))
        {
            string type = option.Value.ValueKind switch
            {
                JsonValueKind.Null => "null",
                JsonValueKind.Number => "number",
                JsonValueKind.True or JsonValueKind.False => "boolean",
                _ => "text"
            };
            string value = type switch
            {
                "null" => "",
                "number" => option.Value.GetDecimal().ToString(CultureInfo.CurrentCulture),
                "boolean" => option.Value.GetRawText(),
                _ => option.Value.GetString() ?? ""
            };
            fields.Add(new("AuthoringOptionLabel", option.Label));
            fields.Add(new("PresentationType", type, types, labels.Select(UiText.Get).ToArray()));
            fields.Add(new("AuthoringOptionValue", value));
        }
        return (fields.ToArray(), (item, values) =>
        {
            var options = new List<SelectionOption>();
            for (int i = 1; i < values.Length; i += 3)
            {
                if (Optional(values[i]) is not { } label) continue;
                object? value = values[i + 1] switch
                {
                    "null" => null,
                    "number" when decimal.TryParse(values[i + 2], NumberStyles.Float, CultureInfo.CurrentCulture, out decimal number) => number,
                    "boolean" when bool.TryParse(values[i + 2], out bool flag) => flag,
                    "text" => values[i + 2],
                    _ => throw new InvalidDataException(UiText.Format("AuthoringInvalidOption", label))
                };
                options.Add(new(label, JsonSerializer.SerializeToElement(value)));
            }
            return item with { Options = options.ToArray(), Default = ReadPosition(values[0]) };
        });
    }

    private static (InspectorField[], Func<Block, string[], Block>) ProgressOptions(Block block) =>
        ([
            new("AuthoringMinimum", Dimension(block.Minimum)), new("AuthoringMaximum", Dimension(block.Maximum)),
            new("AuthoringProgressValue", Dimension(block.Value))
        ], (item, values) => item with
        {
            Minimum = ReadDimension(values[0]), Maximum = ReadDimension(values[1]), Value = ReadDimension(values[2])
        });

    private static (InspectorField[], Func<Block, string[], Block>) MetricOptions(Document document, Block block)
    {
        var tables = document.AllBlocks().Where(item => item.Type == "table").ToArray();
        var fields = tables.SelectMany(table => document.Datasets[table.Dataset!].Fields
            .Where(field => field.Type == "number").Select(field =>
                new KeyValuePair<string, string>(table.Id + "/" + field.Id, table.Title + " / " + field.Label))).ToArray();
        return ([
            new("AuthoringToolTable", block.Table!, tables.Select(table => table.Id!).ToArray(), tables.Select(table => table.Title!).ToArray()),
            new("AuthoringMetricOperation", block.Operation!, MetricOperations, MetricOperations.Select(
                operation => UiText.Get("AuthoringOperation_" + operation)).ToArray()),
            new("AuthoringMetricField", block.Field is null ? "" : block.Table + "/" + block.Field,
                ["", ..fields.Select(field => field.Key)], [UiText.Get("AuthoringNone"), ..fields.Select(field => field.Value)])
        ], (item, values) => item with
        {
            Table = values[0], Operation = values[1],
            Field = values[1] == "count" || !values[2].StartsWith(values[0] + "/", StringComparison.Ordinal)
                ? null : values[2][(values[0].Length + 1)..]
        });
    }

    private static (InspectorField[], Func<Block, string[], Block>) TabOptions(Block block) =>
        ([new("AuthoringInitialPosition", Dimension(block.Default + 1))],
            (item, values) => item with { Default = ReadPosition(values[0]) });

    private static (InspectorField[], Func<Block, string[], Block>) TableOptions(Document document, Block block)
    {
        var columns = document.Datasets[block.Dataset!].Fields;
        var options = new List<InspectorField>
        {
            Toggle("AuthoringEnableSort", block.Sort),
            Toggle("AuthoringEnableSearch", block.Search),
            Toggle("AuthoringEnableCompare", block.Compare)
        };
        foreach (var column in columns)
        {
            options.Add(Toggle(UiText.Format("AuthoringShowColumn", column.Label),
                block.Columns?.Contains(column.Id) != false, useLabelAsWritten: true));
            options.Add(Toggle(UiText.Format("AuthoringShowInDetails", column.Label),
                block.Details?.Contains(column.Id) == true, useLabelAsWritten: true));
        }
        return (options.ToArray(), (item, values) =>
        {
            string[] visible = columns.Where((_, index) => Enabled(values[3 + index * 2])).Select(field => field.Id).ToArray();
            if (visible.Length == 0) throw new InvalidDataException(UiText.Get("AuthoringNeedVisibleColumn"));
            string[] details = columns.Where((_, index) => Enabled(values[4 + index * 2])).Select(field => field.Id).ToArray();
            bool columnsChanged = !visible.ToHashSet(StringComparer.Ordinal).SetEquals(item.Columns ?? columns.Select(field => field.Id));
            bool detailsChanged = !details.ToHashSet(StringComparer.Ordinal).SetEquals(item.Details ?? []);
            return item with
            {
                Sort = Enabled(values[0]), Search = Enabled(values[1]), Compare = Enabled(values[2]),
                Columns = columnsChanged ? visible : item.Columns, Details = detailsChanged ? details : item.Details
            };
        });
    }

    public static PresentationInspector TableFilters(Document doc, string page, int index)
    {
        var table = BlockAt(doc, page, index);
        var columns = doc.Datasets[table.Dataset!].Fields;
        var controls = doc.AllBlocks().Where(item => item.Type is "selector" or "input").ToArray();
        if (controls.Length == 0) throw new InvalidDataException(UiText.Get("AuthoringFilterNeedsControl"));
        var existing = table.Filters ?? [];
        return new(existing.Append(new("", "")).SelectMany(filter => new InspectorField[]
        {
            new("AuthoringFilterColumn", filter.Field, ["", ..columns.Select(column => column.Id)],
                [UiText.Get("AuthoringNone"), ..columns.Select(column => column.Label)]),
            new("AuthoringFilterControl", filter.Selector, ["", ..controls.Select(control => control.Id!)],
                [UiText.Get("AuthoringNone"), ..controls.Select(control => control.Title!)])
        }).ToArray(), values =>
        {
            var filters = new List<Filter>();
            for (int i = 0; i < values.Length; i += 2)
            {
                if (values[i].Length == 0 && values[i + 1].Length == 0) continue;
                if (values[i].Length == 0 || values[i + 1].Length == 0)
                    throw new InvalidDataException(UiText.Get("AuthoringFilterNeedsBoth"));
                filters.Add(new(values[i], values[i + 1]));
            }
            return AuthoringPresentation.Replace(doc, page, index, item => item with { Filters = filters.ToArray() });
        });
    }

    private static InspectorField Toggle(string label, bool enabled, bool useLabelAsWritten = false) =>
        new(label, enabled ? "true" : "false", ["false", "true"], [UiText.Get("AuthoringNo"), UiText.Get("AuthoringYes")], useLabelAsWritten);

    private static bool Enabled(string value) => value == "true";
    private static int ReadPosition(string text) => int.TryParse(text, out int position) && position >= 1
        ? position - 1 : throw new InvalidDataException(UiText.Format("PresentationInvalidNumber", text));
}
