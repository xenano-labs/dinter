using System.Text.RegularExpressions;

namespace Documentos;

public sealed record Citation(int Page,string Quote);
public sealed partial record SourceIndex(string Sha256,string[] Pages)
{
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
