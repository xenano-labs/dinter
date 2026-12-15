using System.Globalization;
using System.Text.RegularExpressions;

namespace Documentos;

public static class PublicationReview
{
    private static double Luminance(string color)
    {
        double Channel(int offset)
        {
            double n=int.Parse(color.AsSpan(offset,2),NumberStyles.HexNumber,CultureInfo.InvariantCulture)/255d;
            return n<=0.04045 ? n/12.92 : Math.Pow((n+0.055)/1.055,2.4);
        }
        return .2126*Channel(1)+.7152*Channel(3)+.0722*Channel(5);
    }

    public static IEnumerable<string> Issues(Document doc)
    {
        var used=new HashSet<string>();
        var datasets=new HashSet<string>();
        void Visit(System.Text.Json.JsonElement expr)
        {
            if(expr.ValueKind!=System.Text.Json.JsonValueKind.Array) return;
            if(expr[0].GetString()=="rule") used.Add(expr[1].GetString()!);
            if(expr[0].GetString()=="cell") datasets.Add(expr[1].GetString()!);
            foreach(var item in expr.EnumerateArray().Skip(1)) Visit(item);
        }
        foreach(var rule in doc.Live?.Rules?.Values ?? Enumerable.Empty<Formula>()) Visit(rule.Expr);
        foreach(var table in doc.Live?.Datasets?.Values ?? Enumerable.Empty<LiveDataset>())
            foreach(var column in table.Columns?.Values ?? Enumerable.Empty<Formula>()) Visit(column.Expr);
        foreach(var link in doc.Live?.Bindings?.Values ?? Enumerable.Empty<BindingSpec>())
        {
            if(link.Where is { } expr) Visit(expr);
            foreach(var name in new[]{link.Progress,link.When,link.Differences}.OfType<string>()) used.Add(name);
        }
        IEnumerable<string> Walk(Block[] blocks,string page,string bg)
        {
            foreach(var block in blocks)
            {
                if(block.Dataset!=null) datasets.Add(block.Dataset);
                var style=DocumentPresentation.BlockStyle(doc,block);
                string background=style?.Background ?? bg;
                if(block.Type=="text")
                {
                    if(block.Id!=null && doc.Live?.Bindings?.ContainsKey(block.Id)==true)
                        foreach(System.Text.RegularExpressions.Match match in Regex.Matches(block.Title+" "+block.Text,@"\{\{([a-zA-Z0-9_-]+)\}\}"))
                            used.Add(match.Groups[1].Value);
                    double a=Luminance(background), b=Luminance(style?.Foreground ?? "#17352E");
                    double contrast=(Math.Max(a,b)+.05)/(Math.Min(a,b)+.05);
                    double limit=style?.FontSize>=24 || style is {FontWeight:>=700,FontSize:>=19} ? 3 : 4.5;
                    if(contrast<limit)
                        yield return UiText.Format("ReviewContrast",page,block.Id ?? AuthoringEditorSession.ShortCaption(block.Text!),contrast.ToString("F1",UiText.Culture));
                }
                if(block.Blocks!=null) foreach(string issue in Walk(block.Blocks,page,background)) yield return issue;
            }
        }
        foreach(var page in doc.Pages)
            foreach(string issue in Walk(page.Blocks,page.Title,DocumentPresentation.PageStyle(doc,page)?.Background ?? "#FFFFFF"))
                yield return issue;
        foreach(var (id,rule) in doc.Live?.Rules ?? [])
        {
            if(!used.Contains(id)) yield return UiText.Format("ReviewUnused",id);
            if(string.IsNullOrWhiteSpace(rule.Source)) yield return UiText.Format("ReviewSource",id);
        }
        foreach(var id in doc.Datasets.Keys.Except(datasets)) yield return UiText.Format("ReviewUnused",id);
        if(doc.Live is {SourcePdf:not null,Evidence:null}) yield return UiText.Get("ReviewIndex");
    }

    public static PresentationInspector Inspect(Document doc)
    {
        var issues=Issues(doc).Take(100).ToArray();
        return new([], _=>doc,Hint:issues.Length==0 ? UiText.Get("RuleNone") : string.Join("\n\n",issues),CanApply:false);
    }
}
