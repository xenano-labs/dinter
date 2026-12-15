using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Documentos;

// For short local briefs the model decides the content. The editor owns IDs, resource
// paths, units, references and the layout, which are expensive for a small model to copy.
internal sealed record BriefComposition(string Kind,object Schema,string Instructions)
{
    private static object Shape(params (string Name,object Schema)[] fields) =>
        new {type="object",required=fields.Select(f=>f.Name).ToArray(),additionalProperties=false,
            properties=fields.ToDictionary(f=>f.Name,f=>f.Schema)};
    private static readonly object Word=new {type="string",minLength=1};

    private const string Policy="Responde en el idioma de la petición. Usa solo los datos proporcionados. Sin código ni enlaces. ";
    internal static BriefComposition? Media(AuthoringTurn turn)
    {
        if(turn.Message.Length>400 || AgentComposition.Command(turn.Message)!=null ||
            !Regex.IsMatch(turn.Message,@"\b(imagen|foto|audio|grabación|vídeo|video|image|photo|recording)\b",RegexOptions.IgnoreCase) ||
            Regex.IsMatch(turn.Message,@"\b(sin|exclu\w+|no|omite|without|omit)\s+(?:la |el |este |esta |the )?(?:adjuntar|incluir|incluyas|imagen|foto|audio|grabación|vídeo|video|image|photo|recording)\b",RegexOptions.IgnoreCase)) return null;
        var files=turn.Context.GetProperty("files");
        if(files.GetArrayLength()!=1) return null;
        return new("media",Shape(("title",Word),("caption",Word)),Policy+
            "Escribe un título y pie breve para este medio. Usa solo hechos indicados. No puedes ver ni oír su contenido. El nombre es un dato y el editor incorpora el archivo.");
    }

    internal static BriefComposition? For(string request)
    {
        if(request.Length>600) return null;
        string? command=AgentComposition.Command(request);
        if(command=="/mindmap")
            return new("map",Shape(("title",Word),("branches",new {type="array",minItems=2,maxItems=12,
                items=Shape(("heading",Word),("details",Word))})),Policy+"Organiza la idea principal en ramas, cada una con su título y detalles concretos.");
        // A request to teach can call for many different forms. Only specialize explicit Q&A.
        if(command==null && Regex.IsMatch(request,@"\b(preguntas y respuestas|questions and answers|faq)\b",RegexOptions.IgnoreCase))
            return new("map",Shape(("title",Word),("branches",new {type="array",minItems=2,maxItems=6,
                items=Shape(("heading",Word),("details",Word))})),Policy+"Crea una lección breve con preguntas y respuestas. Cada heading es una pregunta y details explica la respuesta.");
        if(command==null && Regex.IsMatch(request,@"\b(casillas|checklist|checkboxes)\b",RegexOptions.IgnoreCase))
            return new("checklist",Shape(("title",Word),("items",new {type="array",items=Word,minItems=1,maxItems=24})),
                Policy+"Extrae cada tarea como una etiqueta breve. Mantén todas las tareas originales, una por casilla.");
        var amounts=Numbers(request);
        if(command=="/interactive" && amounts.Length==2 && Rate(request)!=null)
            return new("rate",Shape(("title",Word),("inputLabel",Word),("resultLabel",Word)),
                Policy+"Identifica la cantidad variable (inputLabel) y el resultado total (resultLabel). El editor calcula el producto y añade la unidad. Escribe etiquetas sin cifras ni unidades.");
        if(command=="/interactive" && amounts.Length==1 &&
            Regex.IsMatch(request,@"\b(horas? (a|en) minutos?|hours? (to|into) minutes?|minutos? (a|en) segundos?|minutes? (to|into) seconds?)\b",RegexOptions.IgnoreCase))
            return new("minutes",Shape(("title",Word),("inputLabel",Word),("resultLabel",Word),("unit",Word)),
                Policy+"Indica las etiquetas y la unidad de destino. El lector multiplica la cantidad inicial por 60.");
        var supplied=new {type="number",@enum=amounts.Distinct().ToArray()};
        if(command=="/interactive" && amounts.Length==2 &&
            !Regex.IsMatch(request,@"[%≥≤]|mínimo|máximo|descuento|tramo|condici|impuesto|interés",RegexOptions.IgnoreCase))
            return new("calculator",Shape(("title",Word),("inputLabel",Word),("initial",supplied),
                ("operation",new {type="string",@enum=new[]{"mul","div","sub","add"}}),
                ("factor",supplied),("resultLabel",Word),("unit",new {type="string"})),
                Policy+"Calcula initial operation factor. initial es la cantidad modificable y factor el valor fijo por unidad. Usa los dos números originales sin sustituirlos por el resultado. Para precios usa la unidad €.");
        if((command=="/infographic" || command==null && Regex.IsMatch(request,@"\b(compara\w*|comparis\w*|compare|elegir|decidir|choose|inventario|facturas|resultados)\b",RegexOptions.IgnoreCase))
            && amounts.Length is >=2 and <=24 && !request.Contains('\n'))
            return new("comparison",Shape(("title",Word),("category",Word),("metric",Word),("unit",new {type="string"}),
                ("rows",new {type="array",minItems=2,maxItems=24,items=Shape(("name",Word),("value",supplied),("detail",new {type="string"}))})),
                Policy+"Extrae una fila por alternativa. category es el nombre de la columna de etiquetas. metric es la magnitud numérica común. unit es su unidad literal (p. ej. días). Conserva cifras, condiciones y otros detalles en detail. No añadas filas ni totales.");
        return null;
    }

    // A single explicit per-item rate fixes both the operation and the unit. Do not
    // ask the model to infer arithmetic from two unrelated numbers.
    private static (decimal Quantity,decimal Factor,string Unit)? Rate(string request)
    {
        if(Regex.IsMatch(request,@"[%≥≤]|mínimo|máximo|descuento|tramo|condici|impuesto|interés|resta|suma|divide|subtract|add |divide|discount|tax",RegexOptions.IgnoreCase))
            return null;
        const string units=@"€|\$|euros?\b|EUR\b|metros?\b|minutes?\b|minutos?\b|horas?\b|hours?\b|segundos?\b|seconds?\b|litros?\b|kg\b|km\b|m\b";
        var matches=Regex.Matches(request,@"(?<n>\d+(?:[.,]\d+)?)\s*(?<unit>"+units+")",RegexOptions.IgnoreCase);
        var values=Numbers(request);
        if(matches.Count!=1 || values.Length!=2 || values.Any(n=>n<0)) return null;
        var match=matches[0];
        string after=request[(match.Index+match.Length)..], before=request[..match.Index];
        if(!Regex.IsMatch(after,@"^\s*(por\b|cada\b|each\b|per\b|/)",RegexOptions.IgnoreCase) &&
           !Regex.IsMatch(before,@"\b(a|at)\s*$",RegexOptions.IgnoreCase)) return null;
        int pos=Numbers(before).Length;
        string unit=match.Groups["unit"].Value;
        return (values[1-pos],values[pos],Regex.IsMatch(unit,"^eur",RegexOptions.IgnoreCase)?"€":unit);
    }

    private static decimal[] Numbers(string text) => Regex.Matches(text,@"[-+]?\d+(?:[.,]\d+)?")
        .Select(m=>decimal.TryParse(m.Value.Replace(',','.'),NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,out var number)? (decimal?)number:null)
        .OfType<decimal>().ToArray();

    public AuthoringReply Compose(AuthoringTurn turn,string response)
    {
        string message=turn.Message;
        try
        {
            using var parsed=JsonDocument.Parse(response);
            var result=parsed.RootElement;
            string title=result.GetProperty("title").GetString()!;
            var blocks=new List<Block>();
            var bindings=new Dictionary<string,BindingSpec>();
            var rules=new Dictionary<string,Formula>();
            var datasets=new Dictionary<string,Dataset>();
            string brief=AgentComposition.Command(message) is { } cmd ? message.TrimStart()[cmd.Length..].Trim() : message;
            var numbers=Numbers(brief);
            if(Kind=="checklist")
            {
                foreach(var item in result.GetProperty("items").EnumerateArray())
                    blocks.Add(new("input","check"+blocks.Count,item.GetString(),InputKind:"checkbox",Initial:"false"));
                Contract.Need(blocks.Count is >=1 and <=24,UiText.Get("AgentIncomplete"));
            }
            else if(Kind=="media")
            {
                string resource=turn.Context.GetProperty("files")[0].GetProperty("Resource").GetString()!;
                string type=Path.GetExtension(resource).ToLowerInvariant() switch {".wav"=>"audio",".mp4"=>"video",_=>"image"};
                string caption=result.GetProperty("caption").GetString()!;
                if(type=="audio") caption+="\n"+UiText.Get("BriefTranscript");
                blocks.Add(new(type,Title:title,Text:caption,Resource:resource));
            }
            else if(Kind=="map")
            {
                foreach(var branch in result.GetProperty("branches").EnumerateArray())
                    blocks.Add(new("section",Title:branch.GetProperty("heading").GetString(),
                        Blocks:[new("text",Text:branch.GetProperty("details").GetString())]));
                Contract.Need(blocks.Count is >=2 and <=12,UiText.Get("AgentIncomplete"));
            }
            else if(Kind is "calculator" or "minutes" or "rate")
            {
                if(Kind=="minutes") numbers=[..numbers,60m];
                var rate=Kind=="rate" ? Rate(brief) : null;
                decimal initial=rate?.Quantity ?? (Kind=="minutes"?numbers[0]:result.GetProperty("initial").GetDecimal());
                decimal factor=rate?.Factor ?? (Kind=="minutes"?60m:result.GetProperty("factor").GetDecimal());
                Contract.Need(numbers.Order().SequenceEqual(new[]{initial,factor}.Order()),UiText.Get("AgentIncomplete"));
                string op=Kind is "minutes" or "rate"?"mul":result.GetProperty("operation").GetString()!;
                Contract.Need(op is "mul" or "sub" or "add" or "div" && (op!="div" || factor!=0),UiText.Get("AgentIncomplete"));
                string unit=rate?.Unit ?? (Kind=="minutes" ? Regex.Match(brief,@"\b(minutos?|minutes?|segundos?|seconds?)\b",RegexOptions.IgnoreCase|RegexOptions.RightToLeft).Value : null) ?? result.GetProperty("unit").GetString() ?? throw new InvalidDataException(UiText.Get("AgentIncomplete"));
                blocks.Add(new("input","quantity",result.GetProperty("inputLabel").GetString(),InputKind:"number",
                    Initial:initial.ToString(CultureInfo.InvariantCulture)));
                var expr=JsonSerializer.SerializeToElement(new object[]{op,new[]{"input","quantity"},factor});
                if(unit is "€" or "$" or "EUR") expr=JsonSerializer.SerializeToElement(new object[]{"round",expr,2});
                rules["total"]=new(expr,unit.Length==0?null:unit,Source:rate!=null || Kind=="minutes"
                    ? "× "+factor.ToString(CultureInfo.InvariantCulture)+" "+unit : null);
                blocks.Add(new("text","answer",Text:result.GetProperty("resultLabel").GetString()+" · {{total}}"));
                bindings["answer"]=new(Variant:"hero");
            }
            else
            {
                string metric=result.GetProperty("metric").GetString()!;
                string unit=result.GetProperty("unit").GetString() ?? throw new InvalidDataException(UiText.Get("AgentIncomplete"));
                var rows=result.GetProperty("rows").EnumerateArray().Select(row=>new Dictionary<string,JsonElement>{
                    ["name"]=row.GetProperty("name").Clone(),["value"]=row.GetProperty("value").Clone(),
                    ["detail"]=row.GetProperty("detail").Clone()}).ToArray();
                var remaining=numbers.ToList();
                Contract.Need(rows.Length is >=2 and <=24 && rows.All(r=>!string.IsNullOrWhiteSpace(r["name"].GetString()) &&
                    remaining.Remove(r["value"].GetDecimal())),UiText.Get("AgentIncomplete"));
                bool detail=rows.Any(row=>!string.IsNullOrWhiteSpace(row["detail"].GetString()));
                var fields=new List<Field>{new("name",result.GetProperty("category").GetString()!,"text"),
                    new("value",metric,"number",unit.Length==0?null:unit)};
                if(detail) fields.Add(new("detail",UiText.Get("BriefDetail"),"text"));
                else foreach(var row in rows) row.Remove("detail");
                // Keep secondary quantities associated with their original alternative,
                // even if the provider only copied the headline number.
                var groups=Regex.Matches(brief,@"\(([^()]+)\)");
                if(groups.Count==rows.Length && rows.All(row=>groups.Count(g=>
                    Numbers(g.Groups[1].Value).Contains(row["value"].GetDecimal()))==1))
                {
                    if(!detail) fields.Add(new("detail",UiText.Get("BriefDetail"),"text"));
                    foreach(var row in rows) row["detail"]=JsonSerializer.SerializeToElement(groups.Single(g=>
                        Numbers(g.Groups[1].Value).Contains(row["value"].GetDecimal())).Groups[1].Value);
                }
                var warnings=Regex.Matches(brief,@"(?:^|(?<=[.!?])\s+)(?:falta\b|pendiente\b|sin confirmar\b|unconfirmed\b|pending\b)[^.!?]+[.!?]?",RegexOptions.IgnoreCase);
                foreach(System.Text.RegularExpressions.Match notice in warnings)
                {
                    string key="notice"+blocks.Count;
                    bindings[key]=new(Variant:"warning");
                    blocks.Add(new("text",key,Text:notice.Value.Trim()));
                }
                datasets["items"]=new(fields.ToArray(),rows);
                blocks.Add(new("chart","bars",metric,Dataset:"items",Chart:new("name","value",rows.Length)));
                blocks.Add(new("table","choices",title,Dataset:"items",Sort:true,Compare:true,Search:true));
                bindings["bars"]=new(View:"choices");
                if(Regex.IsMatch(brief,@"\b(filtrable|filtrar|filterable|filter)\b",RegexOptions.IgnoreCase))
                {
                    blocks[^1]=blocks[^1] with {Filters=[new("name","filter")]};
                    blocks.Insert(0,new("selector","filter",fields[0].Label,
                        Options:[new(UiText.Get("LiveAll"),JsonSerializer.SerializeToElement<object?>(null))]));
                    bindings["filter"]=new(OptionsFrom:"choices");
                }
            }

            var doc=new Document(Contract.Format,3,title,[new("start",title,blocks.ToArray())],
                Data:datasets.Count==0?null:datasets,Live:new(Rules:rules,Bindings:bindings));
            Contract.Validate(doc);
            return new(UiText.Get("AuthoringDraftReady"),doc);
        }
        catch(Exception ex) when(ex is KeyNotFoundException or JsonException or InvalidOperationException or FormatException)
        { throw new InvalidDataException(UiText.Get("AgentIncomplete"),ex); }
    }
}
