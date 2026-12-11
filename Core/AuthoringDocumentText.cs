using System.Globalization;
using System.IO.Compression;
using System.Text;
using DocumentFormat.OpenXml.Packaging;
using ExcelDataReader;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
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

    private static void ValidateOfficePackage(Stream stream, string name)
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
        foreach (var page in pdf.GetPages())
        {
            token.ThrowIfCancellationRequested();
            AppendLine(ContentOrderTextExtractor.GetText(page));
        }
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
