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
        if(command==null && Regex.IsMatch(request,@"\b(aprender|explique|lección|enseña|learn|teach|explain)\b",RegexOptions.IgnoreCase))
            return new("map",Shape(("title",Word),("branches",new {type="array",minItems=2,maxItems=6,
                items=Shape(("heading",Word),("details",Word))})),Policy+"Crea una lección breve con preguntas y respuestas. Cada heading es una pregunta y details explica la respuesta.");
        var amounts=Numbers(request);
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
            if(Kind=="media")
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
            else if(Kind is "calculator" or "minutes")
            {
                if(Kind=="minutes") numbers=[..numbers,60m];
                decimal initial=Kind=="minutes"?numbers[0]:result.GetProperty("initial").GetDecimal();
                decimal factor=Kind=="minutes"?60m:result.GetProperty("factor").GetDecimal();
                Contract.Need(numbers.Order().SequenceEqual(new[]{initial,factor}.Order()),UiText.Get("AgentIncomplete"));
                string op=Kind=="minutes"?"mul":result.GetProperty("operation").GetString()!;
                Contract.Need(op is "mul" or "sub" or "add" or "div" && (op!="div" || factor!=0),UiText.Get("AgentIncomplete"));
                string unit=result.GetProperty("unit").GetString() ?? throw new InvalidDataException(UiText.Get("AgentIncomplete"));
                blocks.Add(new("input","quantity",result.GetProperty("inputLabel").GetString(),InputKind:"number",
                    Initial:initial.ToString(CultureInfo.InvariantCulture)));
                var expr=JsonSerializer.SerializeToElement(new object[]{op,new[]{"input","quantity"},factor});
                if(unit is "€" or "$" or "EUR") expr=JsonSerializer.SerializeToElement(new object[]{"round",expr,2});
                rules["total"]=new(expr,unit.Length==0?null:unit);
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
                datasets["items"]=new(fields.ToArray(),rows);
                blocks.Add(new("chart","bars",metric,Dataset:"items",Chart:new("name","value",rows.Length)));
                blocks.Add(new("table","choices",title,Dataset:"items",Sort:true,Compare:true,Search:true));
                bindings["bars"]=new(View:"choices");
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
