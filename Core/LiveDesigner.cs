using System.Globalization;
using System.Text.Json;

namespace Documentos;

public static class LiveDesigner
{
    public static PresentationInspector Inspect(Document doc,string page,int index)
    {
        var block = AuthoringEditorSession.BlocksForEditing(doc.Pages.Single(p=>p.Id==page)).ElementAt(index);
        var live = doc.Live ?? new();
        string id = block.Id ?? "view-" + Guid.NewGuid().ToString("N")[..10];
        var old = live.Bindings?.GetValueOrDefault(id) ?? new();
        string[] refs = ["",..live.Rules?.Keys ?? Enumerable.Empty<string>()];
        var options = new List<InspectorField> {
            new("LiveVariant",old.Variant ?? "",["","hero","accent","card","warning","caption"]),
            new("LiveWhen",old.When ?? "",refs)
        };
        if (block.Type=="input" && block.InputKind=="range")
            options.Add(new("RuleStep",old.Step?.ToString(CultureInfo.InvariantCulture) ?? ""));
        if (block.Type=="chart")
            options.Add(new("LiveView",old.View ?? "",["",..doc.AllBlocks().Where(b=>b.Type=="table" &&
                b.Dataset==block.Dataset).Select(b=>b.Id!)]));
        if (block.Type=="progress") options.Add(new("LiveProgress",old.Progress ?? "",refs));
        if (block.Type=="table" && block.Compare) options.Add(new("LiveDifferences",old.Differences ?? "",refs));
        if (block.Type=="text")
        {
            options.Add(new("LiveInsert","",refs));
            options.Add(new("LiveExport",old.Export ?? "",["","text"]));
        }
        bool pageAudio = block.Type == "audio" && doc.Pages.Single(p => p.Id == page).Blocks.Any(b => ReferenceEquals(b, block));
        if (pageAudio)
        {
            options.Add(new("LiveSound", old.Sound ?? "", ["", "once", "loop"]));
            options.Add(new("SoundAnchor", old.SoundAt ?? "", ["", ..doc.Pages.Single(p => p.Id == page)
                .Blocks.Where(b => b.Type == "text" && b.Id != null).Select(b => b.Id!)]));
        }
        int citation=options.Count;
        if(live.Evidence is { } evidence && block.Type is "text" or "chart" or "progress")
        {
            options.Add(new("SourcePage",old.Cite?.Page.ToString() ?? "",["",..Enumerable.Range(1,evidence.Pages.Length).Select(i=>i.ToString())]));
            options.Add(new("SourceQuote",old.Cite?.Quote ?? "",Multiline:true));
        }
        return new(options.ToArray(),values=>
        {
            string? Option(int i) => string.IsNullOrWhiteSpace(values[i]) ? null : values[i];
            var binding = old with { Variant=Option(0), When=Option(1) };
            if(options.Count>citation)
                binding=binding with {Cite=Option(citation)==null ? null : new Citation(int.Parse(values[citation]),values[citation+1])};
            if (block.Type=="input" && block.InputKind=="range")
            {
                Contract.Need(Option(2)==null || int.TryParse(values[2],out int amount) && amount>0,UiText.Get("RuleStep"));
                binding=binding with { Step=Option(2)==null ? null : int.Parse(values[2]) };
            }
            binding = block.Type switch
            {
                "audio" when pageAudio => binding with { Sound=Option(2), SoundAt=Option(2)==null || values.Length<4 ? null : Option(3) },
                "text" => binding with { Export=Option(3) },
                "progress" => binding with { Progress=Option(2) },
                "chart" => binding with { View=Option(2) },
                "table" when block.Compare => binding with { Differences=Option(2) },
                _ => binding
            };
            string? addition = block.Type=="text" && Option(2) is { } rule ? " {{"+rule+"}}" : null;
            var revised = AuthoringPresentation.Replace(doc,page,index,b=> b with
            {
                Id=id, Text=addition==null ? b.Text : b.Text+addition
            });
            var bindings = new Dictionary<string,BindingSpec>(live.Bindings ?? []) { [id]=binding };
            return Check(revised,live with { Bindings=bindings });
        });
    }

    public static PresentationInspector Calculator(Document doc)
    {
        var sources = doc.AllBlocks().Where(b=>b.Type=="input" && b.InputKind is "number" or "range")
            .Select(b=>b.Id!).ToArray();
        return new([
            new("LiveName",""),
            new("LiveInput",sources.FirstOrDefault() ?? "",sources.Length==0 ? [""] : sources),
            new("LiveOperation","mul",["mul","add","sub","div","min","max","gt","lt","eq","ge","le"]),
            new("LiveOperand","1"),new("LiveUnit",""),new("LiveSource","")
        ],values=>
        {
            string id = values[0].Trim();
            var live = doc.Live ?? new();
            var rules = new Dictionary<string,Formula>(live.Rules ?? []);
            Contract.Need(Contract.ValidId(id) && !rules.ContainsKey(id),UiText.Get("LiveName"));
            Contract.Need(values[1].Length > 0,UiText.Get("LiveInput"));
            Contract.Need(decimal.TryParse(values[3].Trim().Replace(',','.'),NumberStyles.AllowDecimalPoint |
                NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out var number),UiText.Get("LiveOperand"));
            var expr = JsonSerializer.SerializeToElement(new object[]{values[2],new[]{"input",values[1]},number});
            rules[id] = new(expr,values[4].Length>0 ? values[4] : null,values[5]);
            return Check(doc,live with {Rules=rules});
        });
    }
    private static Document Check(Document doc,LiveModel live)
    {
        var revised = doc with {Version=3,Live=live};
        Contract.Validate(revised);
        return revised;
    }
}
