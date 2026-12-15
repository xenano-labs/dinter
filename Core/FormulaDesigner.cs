using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Documentos;

// Each screen owns a private candidate. Only Apply returns a new document to the editor.
public sealed class FormulaDesigner
{
    private readonly Document document;
    private readonly LiveModel live;
    private readonly Dictionary<string,Formula> targets = [];
    private readonly Dictionary<string,(string Table,string? Column)> scoped = [];
    private string target="", unit="", source="";
    private JsonNode root=JsonValue.Create(0);
    private string? Dataset => scoped.TryGetValue(target,out var scope) ? scope.Column==null
        ? document.AllBlocks().First(b=>b.Id==scope.Table).Dataset : scope.Table : null;
    private static readonly string[] Functions=["add","sub","mul","div","min","max","round","percent","abs",
        "if","eq","lt","le","gt","ge","and","or","not","concat","date","days"];
    private static string[] Names => UiText.Culture.TwoLetterISOLanguageName=="es"
        ? ["Sumar","Restar","Multiplicar","Dividir","Mínimo","Máximo","Redondear","Porcentaje","Valor absoluto",
            "Si / entonces / en otro caso","Igual","Menor","Menor o igual","Mayor","Mayor o igual","Y","O","Negar",
            "Unir textos","Fecha","Días entre fechas","Número","Texto","Sí","No","Referencia"]
        : ["Add","Subtract","Multiply","Divide","Minimum","Maximum","Round","Percent","Absolute value",
            "If / then / otherwise","Equal","Less","At most","Greater","At least","And","Or","Not",
            "Join text","Date","Days between dates","Number","Text","Yes","No","Reference"];

    private FormulaDesigner(Document doc)
    {
        document=doc;
        live=doc.Live ?? new();
        foreach(var (id,rule) in live.Rules ?? []) targets[id]=rule;
        foreach(var (name,data) in live.Datasets ?? [])
            foreach(var (field,formula) in data.Columns ?? [])
            {
                string key=name+" · "+field;
                targets[key]=formula;
                scoped[key]=(name,field);
            }
        foreach(var (name,binding) in live.Bindings ?? [])
            if(binding.Where is { } predicate)
            {
                string key="⌕ "+name;
                targets[key]=new(predicate);
                scoped[key]=(name,null);
            }
    }

    private static Document Pending(string[] _) => throw new InvalidDataException(UiText.Get("RuleNext"));
    public static PresentationInspector Start(Document doc)
    {
        var builder=new FormulaDesigner(doc);
        return new([new("RuleWhich","",["",..builder.targets.Keys],[UiText.Get("RuleCreate"),..builder.targets.Keys]),
            new("RuleCreate","")],Pending,builder.Select,CanApply:false);
    }

    internal static PresentationInspector Column(Document doc,string dataset,Field field)
    {
        var builder=new FormulaDesigner(doc);
        string name=dataset+" · "+field.Id;
        if(builder.targets.ContainsKey(name)) return builder.Select([name,""]);
        builder.target=name;
        builder.scoped[name]=(dataset,field.Id);
        builder.unit=field.Unit ?? "";
        builder.root=field.Type switch { "boolean"=>JsonValue.Create(false), "text"=>JsonValue.Create(""), _=>JsonValue.Create(0) };
        return builder.Tree();
    }

    private PresentationInspector Select(string[] values)
    {
        target=values[0];
        if(targets.TryGetValue(target,out var original))
        {
            root=JsonNode.Parse(original.Expr.GetRawText())!;
            unit=original.Unit ?? "";
            source=original.Source ?? "";
        }
        else
        {
            target=values[1].Trim();
            Contract.Need(Contract.ValidId(target) && !targets.ContainsKey(target),UiText.Get("LiveName"));
        }
        return Tree();
    }

    private static string Operation(JsonNode node) => node is JsonArray array
        ? array[0]!.GetValue<string>() : node.GetValueKind() switch
        {
            JsonValueKind.Number=>"number", JsonValueKind.True=>"true", JsonValueKind.False=>"false", _=>"text"
        };

    private static string Caption(JsonNode node)
    {
        string op=Operation(node);
        int i=Array.IndexOf(Functions,op);
        if(i>=0) return Names[i];
        if(node is JsonArray reference) return string.Join(" · ",reference.Select(n=>n!.ToString()));
        return AuthoringEditorSession.ShortCaption(node.ToString());
    }

    private PresentationInspector Tree(string? result=null)
    {
        var parts=new List<JsonNode>();
        var paths=new List<string>();
        void Visit(JsonNode n,string path,int depth)
        {
            Contract.Need(depth<=32 && parts.Count<10000, UiText.Get("LiveTooMany"));
            parts.Add(n);
            paths.Add(path+"   "+Caption(n));
            if(n is JsonArray array && Functions.Contains(Operation(n)))
                for(int i=1;i<array.Count;i++) Visit(array[i]!,path+"."+i,depth+1);
        }
        Visit(root,"1",0);
        string hint=target+"\n"+string.Join("\n",paths.Take(32))+(paths.Count>32 ? "\n…" : "");
        if(result!=null) hint=result+"\n\n"+hint;
        string[] ids=[..Enumerable.Range(0,parts.Count).Select(i=>i.ToString())];
        List<InspectorField> fields=[new("RulePart","0",[..ids,"test"],[..paths,UiText.Get("RuleTest")])];
        if(!scoped.TryGetValue(target,out var scope) || scope.Column!=null)
        {
            fields.Add(new("LiveUnit",unit));
            fields.Add(new("LiveSource",source,Multiline:false));
        }
        void Read(string[] values)
        {
            if(fields.Count>1) { unit=values[1].Trim(); source=values[2].Trim(); }
        }
        return new(fields.ToArray(),values=>{ Read(values); return Candidate(); },values=>{
            Read(values);
            if(values[0]=="test") return Sample();
            return Edit(parts[int.Parse(values[0])]);
        },hint);
    }

    private PresentationInspector Edit(JsonNode current)
    {
        string op=Operation(current);
        string[] types=[..Functions,"number","text","true","false","ref"];
        string type=types.Contains(op) ? op : "ref";
        return new([new("RuleAction",type,types,Names)],Pending,values=>{
            string choice=values[0];
            if(choice=="ref") return References(current);
            if(choice is "number" or "text")
                return new([new("RuleLiteral",type==choice ? current.ToString() : "")],Pending,v=>{
                    if(choice=="text") return Replace(current,JsonValue.Create(v[0]));
                    Contract.Need(decimal.TryParse(v[0].Trim().Replace(',','.'),NumberStyles.Float,
                        CultureInfo.InvariantCulture,out var number),UiText.Get("LiveOperand"));
                    return Replace(current,JsonValue.Create(number));
                },UiText.Get("RuleLiteral"),false);
            if(choice is "true" or "false") return Replace(current,JsonValue.Create(choice=="true"));
            int count=choice switch { "if"=>3,"abs" or "percent" or "not" or "date"=>1,
                "concat" when op==choice=>current.AsArray().Count-1,_=>2 };
            var updated=new JsonArray(choice);
            for(int i=1;i<=count;i++)
            {
                if(current is JsonArray old && Functions.Contains(op) && i<old.Count)
                    updated.Add(old[i]!.DeepClone());
                else if(choice is "and" or "or" or "not" || choice=="if" && i==1) updated.Add(true);
                else if(choice is "date" or "concat") updated.Add("");
                else if(choice=="round" && i==2) updated.Add(2);
                else updated.Add(0);
            }
            return Replace(current,updated);
        },Caption(current),false);
    }

    private PresentationInspector References(JsonNode current)
    {
        List<JsonArray> options=[];
        List<string> labels=[];
        void Add(string caption,params string[] parts)
        {
            labels.Add(caption);
            options.Add(new JsonArray(parts.Select(p=>(JsonNode?)JsonValue.Create(p)).ToArray()));
        }
        foreach (var page in document.Pages)
            Add($"{UiText.Get("VisitedPage")} · {page.Title} · {page.Id}", "visited", page.Id);
        foreach(var block in document.AllBlocks().Where(b=>b.Type is "input" or "selector"))
            Add($"{block.Title} · {block.Id}","input",block.Id!);
        foreach(var name in live.Rules?.Keys ?? Enumerable.Empty<string>())
            if(name!=target) Add("ƒ "+name,"rule",name);
        if(Dataset is { } dataset)
        {
            foreach(var field in document.Datasets[dataset].Fields)
                if(scoped[target].Column==null || live.Datasets?.GetValueOrDefault(dataset)?.Columns?.ContainsKey(field.Id)!=true)
                    Add(dataset+" · "+field.Label,"row",field.Id);
        }
        else foreach(var b in document.AllBlocks().Where(b=>b.Type=="table" && b.Id!=null))
        {
            Add(b.Title+" · #","aggregate","count",b.Id!,"*");
            foreach(var field in document.Datasets[b.Dataset!].Fields.Where(f=>f.Type=="number"))
                foreach(string op in new[]{"sum","min","max","average","count"})
                    Add($"{b.Title} · {field.Label} · {op}","aggregate",op,b.Id!,field.Id);
        }
        foreach(var code in new[]{"unknown","na","excluded","unquoted"}) Add(code,"missing",code);
        string[] datasets=[..live.Datasets?.Keys.Where(k=>document.Datasets[k].Rows.Length>0) ?? Enumerable.Empty<string>()];
        string[] keys=[..Enumerable.Range(0,options.Count).Select(i=>i.ToString()),..datasets.Select(d=>"@"+d)];
        labels.AddRange(datasets.Select(d=>"▦ "+d));
        int pos=Math.Max(0,options.FindIndex(n=>JsonNode.DeepEquals(n,current)));
        return new([new("RuleTarget",pos.ToString(),keys,labels.ToArray())],Pending,v=>{
            if(!v[0].StartsWith('@')) return Replace(current,options[int.Parse(v[0])]);
            string name=v[0][1..];
            var data=document.Datasets[name];
            var spec=live.Datasets![name];
            var fields=data.Fields.Where(f=>spec.Columns?.ContainsKey(f.Id)!=true).ToArray();
            var rows=data.Rows.Select(row=>row[spec.Key].GetString()!).ToArray();
            return new([new("RuleTarget",rows[0],rows),new("LiveOperand",fields[0].Id,
                fields.Select(f=>f.Id).ToArray(),fields.Select(f=>f.Label).ToArray())],
                Pending,x=>Replace(current,new JsonArray("cell",name,x[0],x[1])),name,false);
        },Caption(current),false);
    }

    private PresentationInspector Replace(JsonNode current,JsonNode next)
    {
        if(current.Parent is JsonArray parent) parent[parent.IndexOf(current)]=next;
        else root=next;
        try { return Tree(); }
        catch(InvalidDataException)
        {
            if(next.Parent is JsonArray container) container[container.IndexOf(next)]=current;
            else root=current;
            throw;
        }
    }

    private Document Candidate()
    {
        var formula=new Formula(JsonSerializer.SerializeToElement(root),unit.Length==0?null:unit,source.Length==0?null:source);
        LiveModel updated;
        if(!scoped.TryGetValue(target,out var scope))
            updated=live with { Rules=new(live.Rules ?? []){[target]=formula} };
        else if(scope.Column is { } column)
        {
            var set=live.Datasets![scope.Table];
            updated=live with {Datasets=new(live.Datasets){[scope.Table]=set with {Columns=new(set.Columns ?? []){[column]=formula}}}};
        }
        else updated=live with {Bindings=new(live.Bindings!){[scope.Table]=live.Bindings![scope.Table] with {Where=formula.Expr}}};
        var candidate=document with {Version=3,Live=updated};
        Contract.Validate(candidate);
        return candidate;
    }

    private PresentationInspector Sample()
    {
        var doc=Candidate();
        var session=new ReaderSession(doc);
        var inputs=doc.AllBlocks().Where(b=>b.Type=="input" || b.Type=="selector").Take(32).ToArray();
        var fields=inputs.Select(b=>b.Type=="selector"
            ? new InspectorField("LiveInput",session.Choice(b).ToString(),
                Enumerable.Range(0,session.Options(b).Length).Select(i=>i.ToString()).ToArray(),
                session.Options(b).Select(o=>b.Title+" · "+o.Label).ToArray())
            : new InspectorField("LiveInput",session.Input(b))).ToArray();
        return new(fields,Pending,v=>{
            for(int i=0;i<inputs.Length;i++) session.SetValue(inputs[i].Id!,v[i]);
            string value;
            if(!scoped.TryGetValue(target,out var scope)) value=session.Calculate(target).Display;
            else
            {
                var table=doc.AllBlocks().FirstOrDefault(b=>b.Type=="table" &&
                    (scope.Column==null? b.Id==scope.Table : b.Dataset==scope.Table));
                value=table==null ? "—" : scope.Column==null ? session.Visible(table).Count.ToString() :
                    string.Join(", ",session.Visible(table).Take(5).Select(r=>r.Value(scope.Column).ToString()));
            }
            return Tree(UiText.Get("RulePreview")+" · "+value);
        },string.Join("\n",inputs.Select((b,i)=>(i+1)+" · "+b.Title)),false);
    }
}
