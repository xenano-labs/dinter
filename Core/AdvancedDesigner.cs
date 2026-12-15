using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Documentos;

public static class AdvancedDesigner
{
    private static string NewId() => "item-"+Guid.NewGuid().ToString("N")[..16];

    public static Document Duplicate(Document doc,string page,int index)
    {
        var root=Document.Walk(doc.Pages.Single(p=>p.Id==page).Blocks).ElementAt(index);
        var ids=Document.Walk([root]).Where(b=>b.Id!=null).ToDictionary(b=>b.Id!,_=>NewId());
        var live=doc.Live;
        var bindings=new Dictionary<string,BindingSpec>(live?.Bindings ?? []);
        var rules=new Dictionary<string,Formula>(live?.Rules ?? []);
        var mapped=new Dictionary<string,string>();
        string? Map(string? id) => id==null ? null : ids.GetValueOrDefault(id,id);
        string? Rule(string? id)
        {
            if (id==null) return null;
            if (mapped.TryGetValue(id,out var name)) return name;
            var formula=rules[id];
            var expr=Remap(formula.Expr);
            if (expr.Equals(formula.Expr)) return mapped[id]=id;
            name=NewId();
            rules.Add(name,formula with {Expr=expr});
            return mapped[id]=name;
        }
        JsonElement Remap(JsonElement original)
        {
            if (original.ValueKind!=JsonValueKind.Array) return original;
            var array=JsonNode.Parse(original.GetRawText())!.AsArray();
            bool changed=false;
            void Visit(JsonArray node)
            {
                string op=node[0]!.GetValue<string>();
                int at=op=="aggregate" ? 2 : 1;
                if (op is "input" or "rule" or "aggregate")
                {
                    var id=node[at]!.GetValue<string>();
                    string? replacement=op=="rule" ? Rule(id) : Map(id);
                    if (replacement!=id) { node[at]=replacement; changed=true; }
                }
                foreach (var child in node.OfType<JsonArray>()) Visit(child);
            }
            Visit(array);
            return changed ? JsonSerializer.SerializeToElement(array) : original;
        }
        string? Expand(string? text) => text==null ? null :
            Regex.Replace(text,@"\{\{([a-zA-Z0-9_-]+)\}\}",m=>"{{"+Rule(m.Groups[1].Value)+"}}");
        Block Copy(Block b)
        {
            string? id=Map(b.Id);
            if (b.Id!=null && live?.Bindings?.GetValueOrDefault(b.Id) is { } spec)
            {
                bindings[id!]=spec with { View=Map(spec.View),OptionsFrom=Map(spec.OptionsFrom),When=Rule(spec.When),
                    Progress=Rule(spec.Progress),Differences=Rule(spec.Differences),
                    Where=spec.Where is { } expr ? Remap(expr) : null };
                if (b.Type=="text") b=b with { Text=Expand(b.Text),Title=Expand(b.Title) };
            }
            return b with { Id=id, Table=Map(b.Table), Blocks=b.Blocks?.Select(Copy).ToArray(),
                Filters=b.Filters?.Select(f=>f with {Selector=Map(f.Selector)!}).ToArray() };
        }
        var copy=Copy(root);
        var result=AuthoringPresentation.ChangeSiblings(doc,page,index,(items,i,_)=>
            [..items[..(i+1)],copy,..items[(i+1)..]]);
        if (live!=null) result=result with { Live=live with { Bindings=bindings,Rules=rules } };
        Contract.Validate(result);
        return result;
    }

    public static PresentationInspector Condition(Document doc)
    {
        var live=doc.Live ?? new();
        string[] names=[..live.Rules?.Keys ?? Enumerable.Empty<string>()];
        var refs=doc.AllBlocks().Where(b=>b.Type is "input" or "selector")
            .Select(b=>"input:"+b.Id).Concat(names.Select(k=>"rule:"+k)).ToArray();
        string[] values=[..refs,"0","1","true","false","unknown","na","excluded","unquoted"];
        object Term(string value) => value.Split(':') switch
        {
            [var kind,var key] => new[]{kind,key},
            ["true"]=>true, ["false"]=>false, ["0"]=>0, ["1"]=>1,
            _=>new[]{"missing",value}
        };
        return new([new("LiveName",""),new("LiveCondition",refs.FirstOrDefault() ?? "true",[..refs,"true","false"]),
            new("LiveYesValue","1",values),new("LiveNoValue","0",values),new("LiveUnit",""),new("LiveSource","")],
            v=>{
                var id=v[0].Trim();
                Contract.Need(Contract.ValidId(id) && !names.Contains(id),UiText.Get("LiveName"));
                var expr=JsonSerializer.SerializeToElement(new object[]{"if",Term(v[1]),Term(v[2]),Term(v[3])});
                var revised=doc with { Version=3,Live=live with {Rules=new(live.Rules ?? [])
                    {[id]=new(expr,v[4].Length==0 ? null : v[4],v[5])}} };
                Contract.Validate(revised);
                return revised;
            });
    }

    public static PresentationInspector Formulas(Document doc)
    {
        var live=doc.Live ?? new();
        var json=new JsonSerializerOptions(JsonSerializerDefaults.Web) {WriteIndented=true,MaxDepth=48,
            UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
            DefaultIgnoreCondition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull};
        return new([new("LiveAdvanced",JsonSerializer.Serialize(live.Rules ?? [],json),Multiline:true)],v=>
        {
            try
            {
                Contract.Need(v[0].Length<=1000000,UiText.Get("LiveTooMany"));
                var rules=JsonSerializer.Deserialize<Dictionary<string,Formula>>(v[0],json);
                Contract.Need(rules!=null,UiText.Get("LiveInvalidFormula"));
                var revised=doc with { Version=3,Live=live with {Rules=rules} };
                Contract.Validate(revised);
                return revised;
            }
            catch (JsonException ex) { throw new InvalidDataException(UiText.Get("LiveInvalidFormula"),ex); }
        });
    }

    public static PresentationInspector Filter(Document doc,string page,int index)
    {
        var table=Document.Walk(doc.Pages.Single(p=>p.Id==page).Blocks).ElementAt(index);
        var source=doc.Datasets[table.Dataset!].Fields.Where(f=>
            doc.Live?.Datasets?.GetValueOrDefault(table.Dataset!)?.Columns?.ContainsKey(f.Id)!=true).ToArray();
        Contract.Need(source.Length>0,UiText.Get("LiveAuto"));
        return new([new("LiveAuto",source[0].Id,source.Select(f=>f.Id).ToArray(),source.Select(f=>f.Label).ToArray())],v=>{
            var field=source.Single(f=>f.Id==v[0]);
            string id=NewId();
            var select=new Block("selector",id,field.Label,Options:[new(UiText.Get("LiveAll"),JsonSerializer.SerializeToElement<object?>(null))]);
            var live=doc.Live ?? new();
            var result=AuthoringPresentation.ChangeSiblings(doc,page,index,(items,i,_) =>
                [..items[..i],select,table with { Filters=[..table.Filters ?? [],new(field.Id,id)] },..items[(i+1)..]]);
            result=result with {Version=3,Live=live with {Bindings=new(live.Bindings ?? []) { [id]=new(OptionsFrom:table.Id) }}};
            Contract.Validate(result);
            return result;
        });
    }

    public static PresentationInspector Import(Document doc,string dataset)
    {
        var data=doc.Datasets[dataset];
        var columns=data.Fields.Where(f=>doc.Live?.Datasets?.GetValueOrDefault(dataset)?.Columns?.ContainsKey(f.Id)!=true)
            .ToDictionary(f=>f.Id);
        return new([new("LivePaste",string.Join(";",columns.Keys)+"\n",Multiline:true)],values=>{
            string input=values[0].Trim();
            Contract.Need(input.Length is >0 and <=2000000,UiText.Get("LiveTooMany"));
            var rows=data.Rows.ToList();
            if (input.StartsWith('['))
            {
                try
                {
                    using var json=JsonDocument.Parse(input,new() {MaxDepth=5});
                    foreach (var item in json.RootElement.EnumerateArray())
                    {
                        Contract.Need(item.ValueKind==JsonValueKind.Object,"JSON de filas inválido.");
                        var row=new Dictionary<string,JsonElement>();
                        foreach (var property in item.EnumerateObject())
                            Contract.Need(columns.ContainsKey(property.Name) && row.TryAdd(property.Name,property.Value.Clone()),
                                "Columna desconocida, calculada o repetida.");
                        Contract.Need(row.Count>0,"Fila sin datos.");
                        rows.Add(row);
                    }
                }
                catch (JsonException ex) { throw new InvalidDataException("JSON de filas inválido.",ex); }
            }
            else
            {
                using var csv=new Microsoft.VisualBasic.FileIO.TextFieldParser(new StringReader(input));
                var header=input.Split('\n',2)[0];
                csv.SetDelimiters(header.Contains('\t') ? "\t" : header.Contains(';') ? ";" : ",");
                try
                {
                    string[] keys=csv.ReadFields() ?? [];
                    Contract.Need(keys.Length>0 && keys.Distinct().Count()==keys.Length && keys.All(columns.ContainsKey),
                        "Cabecera repetida o desconocida.");
                    while (!csv.EndOfData)
                    {
                        var cells=csv.ReadFields() ?? [];
                        Contract.Need(cells.Length==keys.Length,"Fila incompleta.");
                        var row=new Dictionary<string,JsonElement>();
                        for(int i=0;i<keys.Length;i++)
                        {
                            Field f=columns[keys[i]];
                            string value=cells[i];
                            if(f.Type=="number") value=value.Replace(',','.');
                            row.Add(f.Id,AuthoringTable.ParseCell(f,value));
                        }
                        rows.Add(row);
                    }
                }
                catch (Microsoft.VisualBasic.FileIO.MalformedLineException ex) { throw new InvalidDataException("CSV inválido.",ex); }
            }
            Contract.Need(rows.Count>data.Rows.Length,"Faltan filas.");
            var revised=doc with {Data=new(doc.Datasets){[dataset]=data with {Rows=rows.ToArray()}}};
            Contract.Validate(revised);
            return revised;
        });
    }
}
