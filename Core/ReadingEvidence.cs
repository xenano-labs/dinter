using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Documentos;

public sealed record Citation(int Page,string Quote);
public sealed record SourceIndex(string Sha256,string[] Pages)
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

    internal void Validate()
    {
        Contract.Need(Sha256 is {Length:64} && Sha256.All(char.IsAsciiHexDigit) &&
            Pages is {Length:>0 and <=512} && Pages.All(s=>s!=null && s.Length<=65536) &&
            Pages.Sum(s=>s.Length)<=1000000,UiText.Get("SourceInvalid"));
    }

    public string Label(int page) => UiText.Format("AuthoringPdfPage",page);
    public string Content(int page)
    {
        Contract.Need(page>=1 && page<=Pages.Length,UiText.Get("SourceInvalid"));
        return string.IsNullOrWhiteSpace(Pages[page-1]) ? UiText.Get("SourceScan") : Pages[page-1];
    }
    public static string Normalize(string s)=>Regex.Replace(s.Trim(),@"\s+"," ");
}

public sealed partial class ReaderSession
{
    public string Evidence(Citation cite)
    {
        var index=document.Live!.Evidence!;
        return cite.Quote+"\n\n"+index.Label(cite.Page)+"\n"+index.Content(cite.Page);
    }
}
