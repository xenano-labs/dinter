using System.Text.Json;

namespace Documentos;

public static class AuthoringTable
{
    public static Block UseAvailableWidth(Block table) => table.Style is { MaxWidth: not null } style
        ? table with { Style = style with { MaxWidth = null } } : table;

    public static string RowLabel(int index, Dataset data)
    {
        string value = Value(data, index, 0);
        return value.Length > 0 ? $"{index + 1}. {value}" : UiText.Format("AuthoringRowNumber", index + 1);
    }

    public static string Value(Dataset data, int row, int field) =>
        data.Rows[row].TryGetValue(data.Fields[field].Id, out var value) && value.ValueKind != JsonValueKind.Null
            ? value.ToString() : "";

    public static Document Edit(Document document, string dataset, int row, IReadOnlyList<string> values)
    {
        Dataset data = document.Datasets[dataset];
        Contract.Need(values.Count == data.Fields.Length && row >= 0 && row < data.Rows.Length,
            UiText.Get("AuthoringSelectTableRow"));
        var updates = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        for (int index = 0; index < data.Fields.Length; index++)
        {
            Field field = data.Fields[index];
            string value = values[index];
            if (value == Value(data, row, index)) continue;
            updates[field.Id] = ParseCell(field, value);
        }
        if (updates.Count == 0) return document;
        var rows = data.Rows.ToArray();
        var revised = new Dictionary<string, JsonElement>(rows[row], StringComparer.Ordinal);
        foreach (var (id, value) in updates) revised[id] = value;
        rows[row] = revised;
        var datasets = new Dictionary<string, Dataset>(document.Datasets, StringComparer.Ordinal)
        {
            [dataset] = data with { Rows = rows }
        };
        return document with { Data = datasets };
    }

    internal static JsonElement ParseCell(Field field, string value) => field.Type switch
    {
        "text" => JsonSerializer.SerializeToElement(value),
        _ when string.IsNullOrWhiteSpace(value) => JsonSerializer.SerializeToElement<object?>(null),
        "number" when TryNumber(value, out var number) => JsonSerializer.SerializeToElement(number),
        "boolean" when bool.TryParse(value, out bool flag) => JsonSerializer.SerializeToElement(flag),
        _ => throw new InvalidDataException(UiText.Format("AuthoringInvalidTableValue", field.Label, field.Type))
    };

    private static bool TryNumber(string value, out decimal number) =>
        decimal.TryParse(value, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.GetCultureInfo(ReaderLanguage.Current.Code), out number) ||
        decimal.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out number);
}
