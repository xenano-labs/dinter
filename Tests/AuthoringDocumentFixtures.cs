using System.IO;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using Drawing = DocumentFormat.OpenXml.Drawing;
using Presentation = DocumentFormat.OpenXml.Presentation;
using Sheet = DocumentFormat.OpenXml.Spreadsheet;
using Word = DocumentFormat.OpenXml.Wordprocessing;

internal static class AuthoringDocumentFixtures
{
    public const string PdfText = "Inspection report from PDF";
    public const string PdfLink = "https://www.iana.org/domains/reserved";
    public const string WordText = "Maintenance instructions from Word";
    public const string SheetText = "Pump, inspection";
    public const string SlideText = "Presentation checklist";

    public static string WritePdf(string path, bool includeText = true)
    {
        var builder = new PdfDocumentBuilder();
        var page = builder.AddPage(PageSize.A4);
        if (includeText)
        {
            var font = builder.AddStandard14Font(Standard14Font.Helvetica);
            page.AddText(PdfText, 12, new PdfPoint(50, 700), font);
            page.AddText("Company", 12, new PdfPoint(50, 650), font);
            page.AddText("Premium", 12, new PdfPoint(240, 650), font);
            page.AddText("First insurer", 12, new PdfPoint(50, 625), font);
            page.AddText("1482.32", 12, new PdfPoint(240, 625), font);
            page.AddText("Second insurer", 12, new PdfPoint(50, 600), font);
            page.AddText("1701.40", 12, new PdfPoint(240, 600), font);
            page.AddLink(PdfLink, new PdfRectangle(50, 698, 198, 713));
        }
        File.WriteAllBytes(path, builder.Build());
        return path;
    }

    public static string WriteWord(string path)
    {
        using var word = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);
        word.AddMainDocumentPart().Document = new Word.Document(new Word.Body(
            new Word.Paragraph(new Word.Run(new Word.Text(WordText))),
            new Word.Paragraph(new Word.Run(new Word.Text("Checklist"), new Word.TabChar(), new Word.Text("ready")))));
        return path;
    }

    public static string WriteSpreadsheet(string path)
    {
        using var workbook = SpreadsheetDocument.Create(path, SpreadsheetDocumentType.Workbook);
        var part = workbook.AddWorkbookPart();
        var sheet = part.AddNewPart<WorksheetPart>();
        part.Workbook = new Sheet.Workbook(new Sheet.Sheets(
            new Sheet.Sheet { Id = part.GetIdOfPart(sheet), Name = "Inspection", SheetId = 1 }));
        sheet.Worksheet = new Sheet.Worksheet(new Sheet.SheetData(new Sheet.Row(
            new Sheet.Cell { CellReference = "A1", DataType = Sheet.CellValues.InlineString,
                InlineString = new Sheet.InlineString(new Sheet.Text(SheetText)) },
            new Sheet.Cell { CellReference = "C1", DataType = Sheet.CellValues.Number, CellValue = new Sheet.CellValue("12") })));
        return path;
    }

    public static string WriteTableWorkbook(string path)
    {
        using var workbook = SpreadsheetDocument.Create(path, SpreadsheetDocumentType.Workbook);
        var part = workbook.AddWorkbookPart();
        var information = part.AddNewPart<WorksheetPart>();
        var data = part.AddNewPart<WorksheetPart>();
        part.Workbook = new Sheet.Workbook(new Sheet.Sheets(
            new Sheet.Sheet { Id = part.GetIdOfPart(information), Name = "Notes", SheetId = 1 },
            new Sheet.Sheet { Id = part.GetIdOfPart(data), Name = "Sales", SheetId = 2 }));
        information.Worksheet = new Sheet.Worksheet(new Sheet.SheetData(new Sheet.Row(Cell("Notes"))));
        data.Worksheet = new Sheet.Worksheet(new Sheet.SheetData(
            new Sheet.Row(Cell("Product"), Cell("Quantity"), Cell("Confirmed")),
            new Sheet.Row(Cell("Desk"), new Sheet.Cell { CellValue = new Sheet.CellValue("7.5"), DataType = Sheet.CellValues.Number },
                new Sheet.Cell { CellValue = new Sheet.CellValue("1"), DataType = Sheet.CellValues.Boolean })));
        return path;

        static Sheet.Cell Cell(string value) => new() { DataType = Sheet.CellValues.InlineString,
            InlineString = new Sheet.InlineString(new Sheet.Text(value)) };
    }

    public static string WritePresentation(string path)
    {
        using var presentation = PresentationDocument.Create(path, PresentationDocumentType.Presentation);
        var part = presentation.AddPresentationPart();
        var second = part.AddNewPart<SlidePart>();
        var first = part.AddNewPart<SlidePart>();
        second.Slide = Slide("Second slide");
        first.Slide = Slide(SlideText);
        part.Presentation = new Presentation.Presentation(new Presentation.SlideIdList(
            new Presentation.SlideId { Id = 256, RelationshipId = part.GetIdOfPart(first) },
            new Presentation.SlideId { Id = 257, RelationshipId = part.GetIdOfPart(second) }));
        return path;
    }

    private static Presentation.Slide Slide(string text) => new(new Presentation.CommonSlideData(
        new Presentation.ShapeTree(new Presentation.Shape(new Presentation.TextBody(
            new Drawing.Paragraph(new Drawing.Run(new Drawing.Text(text))))))));
}
