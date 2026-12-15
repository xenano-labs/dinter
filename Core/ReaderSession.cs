using System.Globalization;
using System.Text.Json;

namespace Documentos;

public sealed record VisibleRow(int Index, IReadOnlyDictionary<string, JsonElement> Values)
{
    public JsonElement Value(string field) => Values.TryGetValue(field, out JsonElement value) ? value : default;
}

public sealed record Match(string PageId, string PageTitle, string? Section, string Excerpt, int? Row = null, string? TableId = null);

public sealed partial class ReaderSession(Document document)
{
    // Only the app persists reading state. SDK sessions remain in memory.
    partial void NoteChanged(Block block);
    partial void SelectionChanged();

    private readonly HashSet<string> _visited = new(StringComparer.Ordinal);
    public bool Visited(string page) => _visited.Contains(page);
    public string? PageId { get; private set; }
    partial void OnVisit(bool moved);

    public void Visit(string page)
    {
        Contract.Need(document.Pages.Any(p => p.Id == page), "Página desconocida.");
        bool moved = PageId != page;
        PageId = page;
        if (_visited.Add(page)) _engine?.Invalidate("@visited");
        OnVisit(moved);
    }

    private static CultureInfo Culture => UiText.Culture;
    private const CompareOptions SearchOptions = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
    private readonly Dictionary<string, Block> _blocks = document.AllBlocks().Where(block => block.Id is not null)
        .ToDictionary(block => block.Id!, StringComparer.Ordinal);
    private readonly Dictionary<string, int> _choices = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _inputs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (Field Field, bool Descending)> _sort = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<int>> _selection = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _tableQueries = new(StringComparer.Ordinal);

    public SelectionOption[] Options(Block selector) => Engine?.Options(selector) ?? selector.Options!;
    public int Choice(Block selector) => _choices.GetValueOrDefault(selector.Id!, selector.Default);
    public void Choose(Block selector, int index)
    {
        if ((uint)index >= Options(selector).Length) throw new ArgumentOutOfRangeException(nameof(index));
        _choices[selector.Id!] = index;
        Invalidate(selector.Id!);
    }
    public string Input(Block block) => _inputs.GetValueOrDefault(block.Id!) ??
        (block.Initial is { Length: > 0 } initial ? initial : block.InputKind switch
        {
            "range" => block.Minimum!.Value.ToString(CultureInfo.InvariantCulture),
            "checkbox" or "switch" => "false",
            _ => ""
        });
    public void SetInput(Block block, string value)
    {
        if (Binding(block)?.Step is { } step)
        {
            Contract.Need(decimal.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out var number) &&
                number>=(decimal)block.Minimum!.Value && number<=(decimal)block.Maximum!.Value &&
                (number-(decimal)block.Minimum.Value)%step==0,"Valor fuera de los pasos del control.");
            value=number.ToString("0",CultureInfo.InvariantCulture);
        }
        NoteChanged(block);
        _inputs[block.Id!] = value.Length <= 4096 ? value : value[..4096];
        Invalidate(block.Id!);
    }

    private JsonElement FilterValue(Block block)
    {
        if (block.Type == "selector") return Options(block)[Choice(block)].Value;
        string value = Input(block).Trim();
        if (value.Length == 0) return default;
        return Contract.InputFieldType(block.InputKind) switch
        {
            "number" when decimal.TryParse(value, NumberStyles.Float, Culture, out var number) ||
                          decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) =>
                JsonSerializer.SerializeToElement(number),
            "boolean" when bool.TryParse(value, out var flag) => JsonSerializer.SerializeToElement(flag),
            "text" => JsonSerializer.SerializeToElement(value),
            _ => default
        };
    }
    public void Sort(Block table, Field field, bool descending) => _sort[table.Id!] = (field, descending);
    public void ClearSort(Block table) => _sort.Remove(table.Id!);
    public (Field Field, bool Descending)? CurrentSort(Block table) =>
        _sort.TryGetValue(table.Id!, out var value) ? value : null;
    public string TableQuery(Block table) => _tableQueries.GetValueOrDefault(table.Id!, "");
    public void SearchTable(Block table, string query)
    {
        _tableQueries[table.Id!] = query;
        Invalidate(table.Id!);
    }

    public void Select(Block table, int index, bool selected)
    {
        if (!_selection.TryGetValue(table.Id!, out var set))
            _selection[table.Id!] = set = [];
        if (selected) set.Add(index);
        else set.Remove(index);
        SelectionChanged();
    }
    public bool IsSelected(Block table, int index) =>
        _selection.TryGetValue(table.Id!, out var set) && set.Contains(index);
    public IReadOnlyList<VisibleRow> Selected(Block table) =>
        !_selection.TryGetValue(table.Id!, out var set) ? [] :
        document.Version >= 3 ? Visible(table).Where(r=>set.Contains(r.Index)).ToArray() :
        set.Order().Select(index => new VisibleRow(index, Data(table).Rows[index])).ToArray();
    public Dataset Data(Block table) => Engine?.Data(table.Dataset!) ?? document.Datasets[table.Dataset!];
    public IReadOnlyList<Field> Columns(Block table) => Fields(table, table.Columns);
    public IReadOnlyList<Field> DetailFields(Block table) => Fields(table, table.Details);
    private Field[] Fields(Block table, string[]? ids) =>
        ids is null ? Data(table).Fields : ids.Select(id => Data(table).Fields.First(field => field.Id == id)).ToArray();

    public IReadOnlyList<VisibleRow> Visible(Block table)
    {
        IEnumerable<VisibleRow> rows = Data(table).Rows.Select((row, index) => new VisibleRow(index, row));
        if (Binding(table)?.Where is { } test)
            rows = rows.Where(row => Engine!.Test(test, row));
        foreach (Filter filter in table.Filters ?? [])
        {
            Block selector = _blocks[filter.Selector];
            JsonElement value = FilterValue(selector);
            if (value.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined))
                rows = rows.Where(row => Equal(row.Value(filter.Field), value));
        }
        string[] words = TableQuery(table).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length > 0)
        {
            IReadOnlyList<Field> fields = Columns(table);
            rows = rows.Where(row => Contains(string.Join(" ", fields.Select(field => Display(row.Value(field.Id), field))), words));
        }
        if (_sort.TryGetValue(table.Id!, out var sort))
            rows = rows.OrderBy(row => row, Comparer<VisibleRow>.Create((left, right) =>
                CompareRows(left.Value(sort.Field.Id), right.Value(sort.Field.Id), sort.Field.Type, sort.Descending)));
        return rows.ToArray();
    }

    public string Measure(Block metric)
    {
        Block table = _blocks[metric.Table!];
        IReadOnlyList<VisibleRow> rows = Visible(table);
        if (metric.Operation == "count") return rows.Count.ToString(Culture);
        Field field = Data(table).Fields.First(field => field.Id == metric.Field);
        decimal[] values = rows.Select(row => row.Value(field.Id))
            .Where(value => value.ValueKind == JsonValueKind.Number).Select(value => value.GetDecimal()).ToArray();
        if (values.Length == 0) return "—";
        try
        {
            decimal result = metric.Operation switch
            {
                "min" => values.Min(),
                "max" => values.Max(),
                "average" => values.Average(),
                _ => values.Sum()
            };
            return Number(result, field.Unit);
        }
        catch (OverflowException)
        {
            return "Fuera de rango";
        }
    }

    public IReadOnlyList<Match> Search(string query)
    {
        string[] words = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length == 0) return [];
        var matches = new List<Match>();
        foreach (Page page in document.Pages)
        {
            if (Contains(page.Title, words))
                matches.Add(new Match(page.Id, page.Title, null, page.Title));
            SearchBlocks(page.Blocks, page, null, null, words, matches);
        }
        return matches;
    }

    private void SearchBlocks(IEnumerable<Block> blocks, Page page, string? section, string? sectionId, string[] words, List<Match> hits)
    {
        foreach (Block raw in blocks)
        {
            if (!Shown(raw)) continue;
            var block = Resolve(raw);
            if (block.Type == "section")
                SearchBlocks(block.Blocks!, page, block.Title, block.Id, words, hits);
            if (block.Type is "group" or "tabs")
                SearchBlocks(block.Blocks!, page, section, sectionId, words, hits);
            string content = string.Join(" ", new[] { block.Title, block.Text }.Where(text => !string.IsNullOrEmpty(text)));
            if (Contains(content, words))
                hits.Add(new Match(page.Id, page.Title, section ?? block.Title, Snippet(content, words), TableId: sectionId));
            if (block.Type != "table") continue;
            Dataset data = Data(block);
            for (int index = 0; index < data.Rows.Length; index++)
            {
                var row = new VisibleRow(index, data.Rows[index]);
                string text = string.Join(" · ", data.Fields.Select(field => Display(row.Value(field.Id), field)));
                if (Contains(text, words))
                    hits.Add(new Match(page.Id, page.Title, block.Title, Snippet(text, words), index, block.Id));
            }
        }
    }

    private static bool Contains(string text, string[] words) =>
        words.All(word => Culture.CompareInfo.IndexOf(text, word, SearchOptions) >= 0);

    private static string Snippet(string text, string[] words)
    {
        const int length = 200;
        if (text.Length <= length) return text;
        int match = words.Select(word => Culture.CompareInfo.IndexOf(text, word, SearchOptions))
            .Where(index => index >= 0).DefaultIfEmpty(0).Min();
        int start = Math.Clamp(match - 35, 0, text.Length - length);
        return (start > 0 ? "…" : "") + text.Substring(start, length).Trim()
            + (start + length < text.Length ? "…" : "");
    }

    public static string Display(JsonElement value, Field field) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString()!,
        JsonValueKind.Number => Number(value.GetDecimal(), field.Unit),
        JsonValueKind.True => "Sí",
        JsonValueKind.False => "No",
        _ => "—"
    };

    private static string Number(decimal value, string? unit) =>
        value.ToString(unit == "€" ? "#,##0.00" : "#,##0.################", Culture)
        + (string.IsNullOrWhiteSpace(unit) ? "" : $" {unit}");

    private static bool Equal(JsonElement left, JsonElement right) =>
        left.ValueKind == right.ValueKind &&
        (left.ValueKind == JsonValueKind.Number ? left.GetDecimal() == right.GetDecimal() :
            left.ValueKind == JsonValueKind.String ? left.GetString() == right.GetString() : true);

    private static int CompareRows(JsonElement left, JsonElement right, string type, bool descending)
    {
        bool leftMissing = left.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null;
        bool rightMissing = right.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null;
        if (leftMissing || rightMissing) return leftMissing.CompareTo(rightMissing);
        if (descending) (left, right) = (right, left);
        return type switch
        {
            "number" => left.GetDecimal().CompareTo(right.GetDecimal()),
            "boolean" => left.GetBoolean().CompareTo(right.GetBoolean()),
            _ => Culture.CompareInfo.Compare(left.GetString(), right.GetString(), SearchOptions)
        };
    }
}
