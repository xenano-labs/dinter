using System.Text.Json;

namespace Documentos;

public static class ColumnDesigner
{
    public static IEnumerable<string> Uses(Document doc,string dataset,string field)
    {
        var tables=doc.AllBlocks().Where(b=>b.Type=="table" && b.Dataset==dataset)
            .Select(t=>t.Id!).ToHashSet();
        bool References(JsonElement expr,bool local=false)
        {
            if(expr.ValueKind!=JsonValueKind.Array) return false;
            return expr[0].GetString() switch {
                "cell"=>expr[1].ValueEquals(dataset) && expr[3].ValueEquals(field),
                "row"=>local && expr[1].ValueEquals(field),
                "aggregate"=>tables.Contains(expr[2].GetString()!) && expr[3].ValueEquals(field),
                _=>expr.EnumerateArray().Skip(1).Any(e=>References(e,local))
            };
        }
        foreach(var (id,rule) in doc.Live?.Rules ?? [])
            if(References(rule.Expr)) yield return "ƒ "+id;
        foreach(var (name,set) in doc.Live?.Datasets ?? [])
        {
            if(name==dataset && set.Key==field) yield return UiText.Get("ColumnKey");
            foreach(var (id,formula) in set.Columns ?? [])
                if(References(formula.Expr,name==dataset)) yield return $"{name} · {id}";
        }
        foreach(var block in doc.AllBlocks())
        {
            var link=block.Id==null ? null : doc.Live?.Bindings?.GetValueOrDefault(block.Id);
            if(block.Dataset==dataset && (block.Chart?.Category==field || block.Chart?.Value==field ||
                link?.StartField==field || block.Filters?.Any(f=>f.Field==field)==true ||
                block.Columns?.Contains(field)==true || block.Details?.Contains(field)==true) ||
                block.Table!=null && tables.Contains(block.Table) && block.Field==field ||
                link?.Where is { } predicate && References(predicate,block.Dataset==dataset))
                yield return $"{block.Title} · {block.Id}";
        }
    }

    private static Document Pending(string[] _) => throw new InvalidDataException(UiText.Get("RuleNext"));
    public static PresentationInspector Start(Document doc,string dataset)
    {
        var data=doc.Datasets[dataset];
        return new([new("Field",data.Fields[0].Id,data.Fields.Select(f=>f.Id).ToArray(),
            data.Fields.Select(f=>f.Label).ToArray())],Pending,selection=>{
            string field=selection[0];
            var info=data.Fields.Single(f=>f.Id==field);
            var live=doc.Live ?? new();
            var spec=live.Datasets?.GetValueOrDefault(dataset);
            var uses=Uses(doc,dataset,field).Distinct().ToArray();
            string hint=dataset+" · "+info.Label+"\n"+UiText.Get("ColumnUses")+"\n"+
                (uses.Length==0 ? "—":string.Join("\n",uses));
            var actions=new List<string>{"keep"};
            var labels=new List<string>{UiText.Get("ColumnKeep")};
            void Add(string id,string label) { actions.Add(id); labels.Add(UiText.Get(label)); }
            if(info.Type=="text" && spec==null) Add("key","ColumnKey");
            if(spec!=null && spec.Key!=field && data.Rows.All(row=>!row.ContainsKey(field)))
                Add("formula","RuleBuilder");
            if(data.Fields.Length>1 && uses.Length==0) Add("remove","ColumnRemove");
            return new([new("Field","keep",actions.ToArray(),labels.ToArray())],Pending,option=>{
                if(!actions.Contains(option[0])) throw new InvalidDataException(UiText.Get("Field"));
                if(option[0]=="formula") return FormulaDesigner.Column(doc,dataset,info);
                if(option[0]=="keep") return Start(doc,dataset);
                if(option[0]=="key")
                {
                    var keyed=doc with { Version=3,Live=live with {Datasets=new(live.Datasets ?? []){[dataset]=new(field)}}};
                    Contract.Validate(keyed);
                    return new([], _=>keyed,Hint:UiText.Get("ColumnKey")+" · "+info.Label);
                }
                var rows=data.Rows.Select(row=>{
                    var copy=new Dictionary<string,JsonElement>(row);
                    copy.Remove(field);
                    return copy;
                }).ToArray();
                var revised=doc with {Data=new(doc.Datasets){[dataset]=new(data.Fields.Where(f=>f.Id!=field).ToArray(),rows)}};
                if(spec?.Columns?.ContainsKey(field)==true)
                {
                    var columns=new Dictionary<string,Formula>(spec.Columns);
                    columns.Remove(field);
                    revised=revised with {Live=live with {Datasets=new(live.Datasets!){[dataset]=spec with {Columns=columns}}}};
                }
                Contract.Validate(revised);
                return new([], _=>revised,Hint:UiText.Format("ColumnConfirm",info.Label,rows.Length));
            },hint,false);
        },CanApply:false);
    }
}
