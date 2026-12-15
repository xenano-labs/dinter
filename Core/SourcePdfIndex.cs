using System.Security.Cryptography;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Documentos;

public sealed partial record SourceIndex
{
    // Only the explicit authoring command parses the PDF. Opening a document reads inert page text.
    public static SourceIndex Create(byte[] bytes,CancellationToken cancel)
    {
        Package.ValidateResource("recursos/reference.pdf",bytes);
        try
        {
            using var pdf=PdfDocument.Open(bytes);
            Contract.Need(pdf.NumberOfPages is >0 and <=512,UiText.Get("LiveTooMany"));
            List<string> pages=[];
            int total=0;
            foreach(var page in pdf.GetPages())
            {
                cancel.ThrowIfCancellationRequested();
                string text=ContentOrderTextExtractor.GetText(page).ReplaceLineEndings("\n").Trim();
                total+=text.Length;
                Contract.Need(text.Length<=65536 && total<=1000000,UiText.Get("LiveTooMany"));
                pages.Add(text);
            }
            return new(Convert.ToHexStringLower(SHA256.HashData(bytes)),pages.ToArray());
        }
        catch(Exception ex) when (ex is not (OperationCanceledException or OutOfMemoryException or InvalidDataException))
        { throw new InvalidDataException(UiText.Get("SourceInvalid"),ex); }
    }
}
