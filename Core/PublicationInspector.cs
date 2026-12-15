namespace Documentos;

public static partial class PublicationReview
{
    public static PresentationInspector Inspect(Document doc)
    {
        var issues=Issues(doc).Take(100).ToArray();
        return new([], _=>doc,Hint:issues.Length==0 ? UiText.Get("RuleNone") : string.Join("\n\n",issues),CanApply:false);
    }
}
