namespace Documentos;

public sealed record TableColumnLayout(string Heading, double MinimumWidth, double Weight);

public static class TableLayout
{
    public static TableColumnLayout[] Columns(IReadOnlyList<Field> fields, bool compare) =>
        [.. fields.Select(field => field.Type switch
        {
            "number" or "boolean" => new TableColumnLayout(field.Label, 95, 1),
            _ => new TableColumnLayout(field.Label, 145, 1.6)
        }),
        .. compare ? new[] { new TableColumnLayout(UiText.Get("Compare"), 82, 0) } : [],
        new(UiText.Get("Details"), 72, 0)];

    public static double[] Widths(IReadOnlyList<TableColumnLayout> columns, double available)
    {
        double extra = Math.Max(0, available - columns.Sum(column => column.MinimumWidth));
        double weight = columns.Sum(column => column.Weight);
        return columns.Select(column => column.MinimumWidth + extra * column.Weight / weight).ToArray();
    }
}
