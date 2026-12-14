using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Documentos;

public static class AuthoringPatch
{
    public static string Revision(Document doc) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(AuthoringDraft.Manifest(doc))));

    public static JsonElement Context(Document doc, string request, IEnumerable<string>? resources=null)
    {
        static string Clip(string? s) => s == null ? "" : s[..Math.Min(s.Length,180)];
        var words = request.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries)
            .Where(s=>s.Length>2).Take(20).ToArray();
        int Score(string text) => words.Count(w => text.Contains(w,StringComparison.OrdinalIgnoreCase));
        var blocks = doc.AllBlocks().Where(b=>b.Id!=null && b.Type=="text" && b.Spans==null)
            .Select(b=>new { id=b.Id, text=Clip(b.Text) }).OrderByDescending(b=>Score(b.text)).Take(32);
        var cells = doc.Datasets.SelectMany(pair=>pair.Value.Rows.Select((row,i)=>
            new { dataset=pair.Key,row=i, values=row.Take(10).ToDictionary(p=>p.Key,p=>Clip(p.Value.ToString())) }))
            .OrderByDescending(r=>Score(string.Join(" ",r.values.Values))).Take(8);
        var media=doc.AllBlocks().Where(b=>b.Id!=null && b.Resource!=null)
            .Select(b=>new {id=b.Id,resource=b.Resource}).Take(24);
        var rules=doc.Live?.Rules?.OrderByDescending(p=>Score(p.Key)).Take(20)
            .Select(p=>new {id=p.Key,expr=Clip(p.Value.Expr.GetRawText()),p.Value.Unit,p.Value.Source});
        var result = JsonSerializer.SerializeToElement(new
        {
            mode="patch",revision=Revision(doc),title=Clip(doc.Title),
            pages=doc.Pages.Take(60).Select(p=>new {id=p.Id,title=Clip(p.Title)}),
            blocks, cells, media,rules,resources=resources?.Take(48), note="Index only. Text excerpts may be truncated."
        });
        if (Encoding.UTF8.GetByteCount(result.GetRawText()) <= 64000) return result;
        return JsonSerializer.SerializeToElement(new {mode="patch",revision=Revision(doc),title=Clip(doc.Title)});
    }

    private static string Text(JsonElement obj,string key) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key,out var v) && v.ValueKind==JsonValueKind.String
            ? v.GetString()! : throw new InvalidDataException($"Falta {key} en la operación.");

    public static Document Apply(Document original, JsonElement patch, JsonElement context)
    {
        string revision = Text(patch,"revision");
        Contract.Need(revision == Text(context,"revision") && revision == Revision(original),"Revisión de edición obsoleta.");
        Contract.Need(patch.TryGetProperty("operations",out var ops) && ops.ValueKind==JsonValueKind.Array &&
            ops.GetArrayLength() is >=1 and <=32,"Operaciones de edición inválidas.");
        var doc = original;
        foreach (var op in ops.EnumerateArray())
        {
            string action = Text(op,"op");
            Contract.Need(op.TryGetProperty("value",out var value),"Falta el valor de edición.");
            if (action == "title") doc = doc with { Title = Text(op,"value") };
            else if (action is "pageTitle" or "text")
            {
                string id = Text(op,"id");
                string text = Text(op,"value");
                Contract.Need(context.TryGetProperty(action=="text"?"blocks":"pages",out var shown) &&
                    shown.EnumerateArray().Any(item=>Text(item,"id")==id),"Destino fuera de la selección.");
                Block Edit(Block b) => b.Id==id ? b with { Text=text } :
                    b.Blocks==null ? b : b with { Blocks=b.Blocks.Select(Edit).ToArray() };
                doc = doc with { Pages = doc.Pages.Select(p => action=="text" ?
                    p with { Blocks = p.Blocks.Select(Edit).ToArray() } : p.Id==id ? p with {Title=text} : p).ToArray() };
            }
            else if (action is "variant" or "rule" or "resource")
            {
                string id=Text(op,"id");
                string group=action=="rule" ? "rules" : action=="resource" ? "media" : "blocks";
                Contract.Need(context.TryGetProperty(group,out var scope) && scope.ValueKind==JsonValueKind.Array &&
                    scope.EnumerateArray().Any(item=>Text(item,"id")==id),"Objetivo fuera del índice.");
                var live=doc.Live ?? new();
                if (action=="rule")
                {
                    var old=live.Rules![id];
                    doc=doc with {Live=live with {Rules=new(live.Rules) {[id]=old with {Expr=value.Clone()}}}};
                }
                else if (action=="variant")
                {
                    var binding=live.Bindings?.GetValueOrDefault(id) ?? new();
                    doc=doc with {Version=3,Live=live with {Bindings=new(live.Bindings ?? [])
                        {[id]=binding with {Variant=Text(op,"value")}}}};
                }
                else
                {
                    string path=Text(op,"value");
                    Contract.Need(context.TryGetProperty("resources",out var allowed) && allowed.ValueKind==JsonValueKind.Array &&
                        allowed.EnumerateArray().Any(item=>item.ValueEquals(path)),"Recurso no autorizado.");
                    Block Replace(Block b) => b.Id==id ? b with { Resource=path } :
                        b.Blocks==null ? b : b with { Blocks=b.Blocks.Select(Replace).ToArray() };
                    doc=doc with { Pages=doc.Pages.Select(p=>p with {Blocks=p.Blocks.Select(Replace).ToArray()}).ToArray() };
                }
            }
            else if (action=="cell")
            {
                var name = Text(op,"dataset");
                var field = Text(op,"field");
                Contract.Need(op.TryGetProperty("row",out var index) && index.ValueKind==JsonValueKind.Number &&
                    index.TryGetInt32(out _),"Fila inválida.");
                int i = index.GetInt32();
                Contract.Need(context.TryGetProperty("cells",out var shown) && shown.EnumerateArray().Any(item=>
                    Text(item,"dataset")==name && item.GetProperty("row").GetInt32()==i &&
                    item.GetProperty("values").TryGetProperty(field,out _)),"Celda fuera de la selección.");
                doc = ChangeCell(doc,name,i,field,value);
            }
            else throw new InvalidDataException($"Operación no admitida: {action}.");
        }
        Contract.Validate(doc);
        return doc;
    }

    public static Document ChangeCell(Document doc,string dataset,int row,string field,JsonElement value)
    {
        if (!doc.Datasets.TryGetValue(dataset,out var data) || (uint)row >= data.Rows.Length ||
            !data.Fields.Any(f=>f.Id==field)) throw new InvalidDataException("Celda desconocida.");
        var rows = data.Rows.ToArray();
        rows[row] = new(rows[row]) { [field] = value.Clone() };
        var updated = doc with {Data = new(doc.Datasets) { [dataset]=data with { Rows=rows } }};
        Contract.Validate(updated);
        return updated;
    }
}
