namespace Documentos;

/// <summary>Authoring requests only. Readers never interpret commands in document text.</summary>
public static class AgentComposition
{
    public static IReadOnlyList<string> Commands { get; } = Array.AsReadOnly(new[] { "/infographic", "/mindmap", "/interactive" });

    public static string? Command(string message)
    {
        string start = message.TrimStart();
        return Commands.FirstOrDefault(c=>start.StartsWith(c,StringComparison.OrdinalIgnoreCase) &&
            (start.Length==c.Length || char.IsWhiteSpace(start[c.Length])));
    }

    public static string Prefix(string command,string text)
    {
        text=text.TrimStart();
        if (Command(text) is { } previous) text=text[previous.Length..].TrimStart();
        return command+" "+text;
    }

    internal static string Instructions(string command) => """
        La petición es una orden de creación del usuario. Devuelve message y manifest v3 autocontenido, solo con las
        nuevas páginas. El editor las agregará sin cambiar las existentes. Usa identificadores nuevos con el prefijo
        suministrado para páginas, bloques, conjuntos y reglas. No copies el borrador ni sus recursos. Emplea datos
        de las fuentes o del mensaje, indica incertidumbres y no inventes cifras. No incluyas scripts, HTML ni URL.
        """ + "\n" + (command switch
        {
            "/mindmap" => "Mapa mental. Usa una raíz visible, ramas en grupos adaptables y secciones plegables con título y subtemas. Usa enlaces internos para explorar las ramas largas.",
            "/infographic" => "Infografía. Titular y jerarquía visual. Usa live.bindings con variant hero, accent o card, artwork vectorial o gráficos respaldados por datos. Incluye la conclusión en texto accesible.",
            _ => "Simulador. Usa input o selector, live.rules y live.bindings. Enlaza un resultado visible a una entrada con {{regla}}, explica hipótesis y unidades. Usa if, min, max y round cuando corresponda."
        });

    public static Document Append(Document? original,Document addition,string command)
    {
        Contract.Validate(addition);
        var blocks = addition.AllBlocks().ToArray();
        Contract.Need(addition.Version==3 && blocks.All(b=>b.Url==null && b.Spans?.Any(s=>s.Url!=null)!=true) &&
            addition.Live?.SourcePdf==null,"Se requiere una propuesta nativa v3 sin destinos externos.");
        bool suitable = command switch
        {
            "/mindmap" => blocks.Count(b=>b.Type=="section")>=2,
            "/infographic" => blocks.Any(b=>b.Type is "chart" or "image" or "metric") ||
                addition.Live?.Bindings?.Values.Any(b=>b.Artwork!=null || b.Variant is "hero" or "accent")==true,
            "/interactive" => blocks.Any(b=>b.Type is "input" or "selector") &&
                addition.Live?.Rules?.Values.Any(f=>UsesInput(f.Expr))==true &&
                blocks.Any(b=>b.Id!=null && addition.Live.Bindings?.ContainsKey(b.Id)==true &&
                    (b.Text?.Contains("{{",StringComparison.Ordinal)==true || b.Type=="progress")),
            _=>false
        };
        Contract.Need(suitable,UiText.Get("AgentIncomplete"));
        if (original==null || original.Pages.Length==1 && original.Pages[0].Blocks is [var first] &&
            first==AuthoringEditorSession.EmptyParagraph && original.Live==null && original.Datasets.Count==0 &&
            original.Title==UiText.Get("AuthoringNewDocument") && original.Theme==null) return addition;
        // Providers can reuse names like "total" on every request. Remap references together.
        addition=Isolate(addition);
        var live=original.Live ?? new();
        var result=original with
        {
            Version=3, Pages=[..original.Pages,..addition.Pages],
            Data=Combine(original.Data,addition.Data),
            Live=live with { Rules=Combine(live.Rules,addition.Live?.Rules),
                Datasets=Combine(live.Datasets,addition.Live?.Datasets),
                Bindings=Combine(live.Bindings,addition.Live?.Bindings) }
        };
        Contract.Validate(result);
        return result;
    }

    private static Document Isolate(Document fragment)
    {
        string prefix="part-"+Guid.NewGuid().ToString("N")[..12]+"-";
        string? Id(string? id) => id==null ? null : prefix+id;
        string? Expand(string? text) => text==null ? null : System.Text.RegularExpressions.Regex.Replace(
            text,@"\{\{([a-zA-Z0-9_-]+)\}\}",match=>"{{"+prefix+match.Groups[1].Value+"}}");
        System.Text.Json.JsonElement Rewrite(System.Text.Json.JsonElement expr)
        {
            if (expr.ValueKind!=System.Text.Json.JsonValueKind.Array) return expr;
            var array=System.Text.Json.Nodes.JsonNode.Parse(expr.GetRawText())!.AsArray();
            void Visit(System.Text.Json.Nodes.JsonArray node)
            {
                string op=node[0]!.GetValue<string>();
                if (op is "visited" or "input" or "rule" or "aggregate" or "cell")
                {
                    int at=op=="aggregate" ? 2 : 1;
                    node[at]=prefix+node[at]!.GetValue<string>();
                }
                foreach (var child in node.OfType<System.Text.Json.Nodes.JsonArray>()) Visit(child);
            }
            Visit(array);
            return System.Text.Json.JsonSerializer.SerializeToElement(array);
        }
        var live=fragment.Live;
        Block Copy(Block b)
        {
            bool bound=b.Type=="text" && b.Id!=null && live?.Bindings?.ContainsKey(b.Id)==true;
            return b with { Id=Id(b.Id),Page=Id(b.Page),Table=Id(b.Table),Dataset=Id(b.Dataset),
                Title=bound ? Expand(b.Title) : b.Title,Text=bound ? Expand(b.Text) : b.Text,
                Blocks=b.Blocks?.Select(Copy).ToArray(),
                Filters=b.Filters?.Select(f=>f with {Selector=prefix+f.Selector}).ToArray(),
                Spans=b.Spans?.Select(s=>s with {Page=Id(s.Page)}).ToArray() };
        }
        return fragment with
        {
            Pages=fragment.Pages.Select(p=>p with {Id=prefix+p.Id,Blocks=p.Blocks.Select(Copy).ToArray()}).ToArray(),
            Data=fragment.Data?.ToDictionary(p=>prefix+p.Key,p=>p.Value),
            Live=live==null ? null : live with
            {
                Rules=live.Rules?.ToDictionary(p=>prefix+p.Key,p=>p.Value with {Expr=Rewrite(p.Value.Expr)}),
                Datasets=live.Datasets?.ToDictionary(p=>prefix+p.Key,p=>p.Value with {
                    Columns=p.Value.Columns?.ToDictionary(c=>c.Key,c=>c.Value with {Expr=Rewrite(c.Value.Expr)}) }),
                Bindings=live.Bindings?.ToDictionary(p=>prefix+p.Key,p=>p.Value with {
                    SoundAt=Id(p.Value.SoundAt),When=Id(p.Value.When),View=Id(p.Value.View),Progress=Id(p.Value.Progress),
                    Differences=Id(p.Value.Differences),OptionsFrom=Id(p.Value.OptionsFrom),
                    Where=p.Value.Where is { } e ? Rewrite(e) : null })
            }
        };
    }

    private static bool UsesInput(System.Text.Json.JsonElement e) =>
        e.ValueKind==System.Text.Json.JsonValueKind.Array && e.GetArrayLength()>0 &&
        (e[0].ValueEquals("input") || e.EnumerateArray().Skip(1).Any(UsesInput));

    private static Dictionary<string,T>? Combine<T>(Dictionary<string,T>? source,Dictionary<string,T>? extra)
    {
        if (extra==null) return source;
        var copy=new Dictionary<string,T>(source ?? []);
        foreach (var pair in extra) Contract.Need(copy.TryAdd(pair.Key,pair.Value),"Identificador ya utilizado: "+pair.Key);
        return copy;
    }
}
