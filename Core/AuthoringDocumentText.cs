using System.Globalization;
using System.IO.Compression;
using System.Text;
using DocumentFormat.OpenXml.Packaging;
using ExcelDataReader;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using UglyToad.PdfPig.DocumentLayoutAnalysis.WordExtractor;
using PdfPage = UglyToad.PdfPig.Content.Page;
using PdfWord = UglyToad.PdfPig.Content.Word;
using Drawing = DocumentFormat.OpenXml.Drawing;
using Presentation = DocumentFormat.OpenXml.Presentation;
using Word = DocumentFormat.OpenXml.Wordprocessing;

namespace Documentos;

internal sealed class AuthoringDocumentText(string name, CancellationToken token)
{
    private const long OfficePackageLimit = 64 * 1024 * 1024;
    private readonly StringBuilder _text = new();

    public static string Read(FileInfo file, string extension, CancellationToken token)
    {
        var reader = new AuthoringDocumentText(file.Name, token);
        using var stream = file.OpenRead();
        try
        {
            if (extension is ".docx" or ".xlsx" or ".pptx") ValidateOfficePackage(stream, file.Name);
            switch (extension)
            {
                case ".pdf": reader.ReadPdf(stream); break;
                case ".docx": reader.ReadWord(stream); break;
                case ".pptx": reader.ReadSlides(stream); break;
                default: reader.ReadSpreadsheet(stream); break;
            }
        }
        catch (Exception error) when (error is not (OperationCanceledException or OutOfMemoryException or InvalidDataException))
        {
            throw new InvalidDataException(UiText.Format("AuthoringAttachmentUnreadable", file.Name), error);
        }
        string text = reader._text.ToString().Trim();
        string empty = extension == ".pdf" ? "AuthoringPdfNoText" : "AuthoringAttachmentNoText";
        Contract.Need(text.Length > 0, UiText.Format(empty, file.Name));
        Contract.Need(Encoding.UTF8.GetByteCount(text) <= AuthoringDraft.ContextLimit,
            UiText.Format("AuthoringAttachmentTextLimit", file.Name));
        return text;
    }

    internal static void ValidateOfficePackage(Stream stream, string name)
    {
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
        {
            long total = 0;
            foreach (var entry in zip.Entries)
            {
                Contract.Need(entry.Length >= 0 && entry.Length <= OfficePackageLimit - total,
                    UiText.Format("AuthoringAttachmentSize", name));
                total += entry.Length;
            }
        }
        stream.Position = 0;
    }

    private void ReadPdf(Stream stream)
    {
        using var pdf = PdfDocument.Open(stream);
        var layout = new StringBuilder();
        var links = new StringBuilder();
        foreach (var page in pdf.GetPages())
        {
            token.ThrowIfCancellationRequested();
            string text = ContentOrderTextExtractor.GetText(page);
            if (string.IsNullOrWhiteSpace(text)) continue;
            AppendLine(UiText.Format("AuthoringPdfPage", page.Number));
            AppendLine(text);

            if (links.Length < ContextBudget)
            {
                foreach (var link in page.GetHyperlinks())
                {
                    token.ThrowIfCancellationRequested();
                    if (Contract.TryWebLink(link.Uri, out var address))
                        links.AppendLine($"{UiText.Format("AuthoringPdfPage", page.Number)} · {link.Text} · {address.AbsoluteUri}");
                    if (links.Length >= ContextBudget) break;
                }
            }
            if (layout.Length < ContextBudget && PdfRows(page) is { Length: > 0 } rows)
            {
                layout.AppendLine(UiText.Format("AuthoringPdfPage", page.Number));
                foreach (string row in rows) layout.AppendLine(row);
            }
        }
        AddPdfNotes("AuthoringPdfLinks", links);
        AddPdfNotes("AuthoringPdfColumns", layout);
    }

    private const int ContextBudget = AuthoringDraft.ContextLimit / 5;

    private void AddPdfNotes(string heading, StringBuilder notes)
    {
        if (notes.Length == 0) return;
        string supplement = $"\n{UiText.Get(heading)}\n{notes}";
        if (Encoding.UTF8.GetByteCount(_text.ToString()) + Encoding.UTF8.GetByteCount(supplement) <= AuthoringDraft.ContextLimit)
            Append(supplement);
    }

    private string[] PdfRows(PdfPage page)
    {
        var words = page.GetWords(NearestNeighbourWordExtractor.Instance)
            .Where(word => word.TextOrientation == UglyToad.PdfPig.Content.TextOrientation.Horizontal &&
                !string.IsNullOrWhiteSpace(word.Text))
            .OrderByDescending(word => word.Letters[0].StartBaseLine.Y);
        var lines = new List<List<PdfWord>>();
        foreach (var word in words)
        {
            token.ThrowIfCancellationRequested();
            if (lines.Count == 0 || lines[^1][0].Letters[0].StartBaseLine.Y - word.Letters[0].StartBaseLine.Y > 3)
                lines.Add([]);
            lines[^1].Add(word);
        }

        var rows = new List<string>();
        var consecutive = new List<string>();
        foreach (var line in lines)
        {
            var cells = new StringBuilder();
            PdfWord? previous = null;
            foreach (var word in line.OrderBy(word => word.BoundingBox.Left))
            {
                if (previous is not null)
                {
                    double gap = word.BoundingBox.Left - previous.BoundingBox.Right;
                    double wordHeight = Math.Max(previous.BoundingBox.Height, word.BoundingBox.Height);
                    cells.Append(gap >= Math.Max(12, wordHeight * 1.5) ? '\t' : ' ');
                }
                cells.Append(word.Text.Trim());
                previous = word;
            }
            string row = cells.ToString();
            if (row.Contains('\t')) consecutive.Add(row);
            else
            {
                if (consecutive.Count >= 2) rows.AddRange(consecutive);
                consecutive.Clear();
            }
        }
        if (consecutive.Count >= 2) rows.AddRange(consecutive);
        return rows.ToArray();
    }

    private void ReadWord(Stream stream)
    {
        using var word = WordprocessingDocument.Open(stream, false);
        var body = word.MainDocumentPart?.Document?.Body ?? throw new FormatException();
        foreach (var paragraph in body.Descendants<Word.Paragraph>())
        {
            foreach (var element in paragraph.Descendants())
            {
                if (!ReferenceEquals(element.Ancestors<Word.Paragraph>().FirstOrDefault(), paragraph)) continue;
                Append(element switch
                {
                    Word.Text text => text.Text,
                    Word.TabChar => "\t",
                    Word.Break or Word.CarriageReturn => "\n",
                    _ => ""
                });
            }
            AppendLine("");
        }
    }

    private void ReadSlides(Stream stream)
    {
        using var deck = PresentationDocument.Open(stream, false);
        var presentation = deck.PresentationPart ?? throw new FormatException();
        var slides = presentation.Presentation?.SlideIdList ?? throw new FormatException();
        int number = 0;
        foreach (var id in slides.Elements<Presentation.SlideId>())
        {
            number++;
            var slide = (SlidePart)presentation.GetPartById(id.RelationshipId?.Value ?? throw new FormatException());
            var data = slide.Slide?.CommonSlideData ?? throw new FormatException();
            var paragraphs = data.Descendants<Drawing.Paragraph>();
            bool heading = false;
            foreach (var paragraph in paragraphs)
            {
                string text = paragraph.InnerText;
                if (string.IsNullOrWhiteSpace(text)) continue;
                if (!heading)
                {
                    AppendLine(UiText.Format("AuthoringAttachmentSlide", number));
                    heading = true;
                }
                AppendLine(text);
            }
        }
    }

    private void ReadSpreadsheet(Stream stream)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        using var workbook = ExcelReaderFactory.CreateReader(stream);
        do
        {
            bool heading = false;
            while (workbook.Read())
            {
                token.ThrowIfCancellationRequested();
                int last = workbook.FieldCount - 1;
                while (last >= 0 && workbook.IsDBNull(last)) last--;
                if (last < 0) continue;
                if (!heading)
                {
                    AppendLine(UiText.Format("AuthoringAttachmentSheet", workbook.Name));
                    heading = true;
                }
                for (int column = 0; column <= last; column++)
                {
                    if (column > 0) Append(",");
                    string value = Convert.ToString(workbook.GetValue(column), CultureInfo.InvariantCulture) ?? "";
                    Append(value.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value);
                }
                AppendLine("");
            }
        } while (workbook.NextResult());
    }

    private void AppendLine(string value)
    {
        Append(value);
        Append("\n");
    }

    private void Append(string value)
    {
        token.ThrowIfCancellationRequested();
        if (value.Length > AuthoringDraft.ContextLimit - _text.Length)
            throw new InvalidDataException(UiText.Format("AuthoringAttachmentTextLimit", name));
        _text.Append(value);
    }
}
