using System.Globalization;
using System.Text;
using System.Text.Json;
using ExcelDataReader;

namespace Documentos;

public static class AuthoringSpreadsheet
{
    public static string[] Sheets(string path, CancellationToken token)
    {
        using var reader = Open(path);
        var names = new List<string>();
        do
        {
            token.ThrowIfCancellationRequested();
            names.Add(reader.Name);
        } while (reader.NextResult());
        return names.ToArray();
    }

    public static Dataset Read(string path, int sheet, CancellationToken token)
    {
        using var reader = Open(path);
        for (int index = 0; index < sheet; index++)
        {
            token.ThrowIfCancellationRequested();
            Contract.Need(reader.NextResult(), UiText.Get("AuthoringSpreadsheetEmpty"));
        }

        string?[]? header = null;
        var cells = new List<string?[]>();
        while (reader.Read())
        {
            token.ThrowIfCancellationRequested();
            var row = Enumerable.Range(0, reader.FieldCount).Select(index => FormatCell(reader.GetValue(index))).ToArray();
            if (row.All(string.IsNullOrWhiteSpace)) continue;
            if (header is null) header = row;
            else cells.Add(row);
        }
        if (header is null) throw new InvalidDataException(UiText.Get("AuthoringSpreadsheetEmpty"));

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var fields = new Field[header.Length];
        for (int column = 0; column < fields.Length; column++)
        {
            string label = string.IsNullOrWhiteSpace(header[column]) ? UiText.Format("AuthoringSpreadsheetColumn", column + 1) : header[column]!.Trim();
            string unique = label;
            for (int duplicate = 2; !names.Add(unique); duplicate++) unique = $"{label} ({duplicate})";
            var values = cells.Select(row => row[column]).Where(value => !string.IsNullOrWhiteSpace(value)).Cast<string>().ToArray();
            string type = values.Length == 0 ? "text" : values.All(IsNumber) ? "number" :
                values.All(value => bool.TryParse(value, out _)) ? "boolean" : "text";
            fields[column] = new($"column-{column + 1}", unique, type);
        }
        return new(fields, cells.Select(row => fields.Select((field, column) => (field.Id, Value: row[column] is { } value
                ? AuthoringTable.ParseCell(field, value) : JsonSerializer.SerializeToElement<object?>(null)))
            .ToDictionary(item => item.Id, item => item.Value, StringComparer.Ordinal)).ToArray());
    }

    public static Dataset Append(Dataset current, Dataset incoming, IReadOnlyList<int> columns) => current with
    {
        Rows = [..current.Rows, ..incoming.Rows.Select((_, row) => current.Fields.Select((field, column) =>
            (field.Id, Value: AuthoringTable.ParseCell(field, AuthoringTable.Value(incoming, row, columns[column]))))
            .ToDictionary(item => item.Id, item => item.Value, StringComparer.Ordinal))]
    };

    private static IExcelDataReader Open(string path)
    {
        var file = new FileInfo(path);
        Contract.Need(file.Length <= AuthoringAttachment.MaxFileBytes, UiText.Format("AuthoringAttachmentSize", file.Name));
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var stream = file.OpenRead();
        try
        {
            if (file.Extension.Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
                AuthoringDocumentText.ValidateOfficePackage(stream, file.Name);
            return file.Extension.Equals(".csv", StringComparison.OrdinalIgnoreCase)
                ? ExcelReaderFactory.CreateCsvReader(stream)
                : ExcelReaderFactory.CreateReader(stream);
        }
        catch { stream.Dispose(); throw; }
    }

    private static string? FormatCell(object? value) => value switch
    {
        null => null,
        DateTime date when date.TimeOfDay == TimeSpan.Zero => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTime date => date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        IFormattable formatted => formatted.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString()
    };

    private static bool IsNumber(string value)
    {
        var unsigned = value.Trim().TrimStart('+', '-');
        if (unsigned.Length > 1 && unsigned[0] == '0' && char.IsDigit(unsigned[1])) return false;
        return decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _) ||
            decimal.TryParse(value, NumberStyles.Float, CultureInfo.GetCultureInfo(ReaderLanguage.Current.Code), out _);
    }
}
