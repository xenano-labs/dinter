using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Documentos;

public sealed record LiveModel(Dictionary<string, Formula>? Rules = null,
    Dictionary<string, LiveDataset>? Datasets = null, Dictionary<string, BindingSpec>? Bindings = null,
    string? SourcePdf = null, SourceIndex? Evidence = null);
public sealed record Formula(JsonElement Expr, string? Unit = null, string? Source = null);
public sealed record LiveDataset(string Key, Dictionary<string, Formula>? Columns = null);
public sealed record BindingSpec(string? When = null, string? View = null, JsonElement? Where = null,
    string? Progress = null, string? Differences = null, string? Export = null, string? Variant = null,
    string? StartField = null, VectorBand[]? Artwork = null, string? OptionsFrom = null, int? Step = null, Citation? Cite = null, string? Sound = null, string? SoundAt = null);
public sealed record VectorBand(string Fill, double[] Points);
public sealed record Calculation(string Status, object? Value, string Display, string? Source);

internal sealed class LiveEngine
{
    private enum Kind { Number, Text, Flag, Date, Missing }
    private sealed record Missing(string Code);
    private sealed record Node(Kind Type, Func<VisibleRow?, object> Read, int Work, string? Unit = null, int Height = 1);
    private readonly Dictionary<string,Node> rules = [];
    private readonly Dictionary<string,object> values = [];
    private readonly Dictionary<string,HashSet<string>> dependencies = [];
    private readonly Dictionary<string,Dataset> tables = [];
    private readonly Dictionary<string,Dictionary<string,Node>> columns = [];
    private readonly Dictionary<JsonElement,Node> predicates = [];
    private readonly HashSet<string> compiling = [];
    private readonly LiveModel live;
    private readonly IReadOnlyDictionary<string,Block> blocks;
    private readonly Document doc;
    private readonly Func<Block,string> input;
    private readonly Func<Block,int> choice;
    private readonly Func<string,bool> visited;
    internal bool UsesVisits { get; private set; }
    private readonly HashSet<string> pageIds;
    private readonly Func<Block,IReadOnlyList<VisibleRow>> visible;
    private const string ViewChange = "@view";
    private readonly Dictionary<string,SelectionOption[]> choices = [];
    private readonly Dictionary<string,Kind> choiceTypes = [];
    public SelectionOption[] Options(Block b) => choices.GetValueOrDefault(b.Id!) ?? b.Options!;
    private int nodes;
    private long cost;
    private string target = "";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly Regex Placeholder = new(@"\{\{([a-zA-Z0-9_-]+)\}\}", RegexOptions.CultureInvariant);

    public static void Validate(Document doc, Dictionary<string,Block> ids, HashSet<string> resources)
    {
        if (doc.Live!.Evidence is { } index)
        {
            Contract.Need(doc.Live.SourcePdf!=null,UiText.Get("SourceInvalid"));
            index.Validate();
        }
        if (doc.Live.SourcePdf is { } path)
        {
            Contract.Need(path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) &&
                Contract.ResourcePath(path[..^4] + ".png"), "live.sourcePdf inválido.");
            resources.Add(path);
        }
        var session = new ReaderSession(doc);
        _ = new LiveEngine(doc, ids, session.Input, session.Choice, session.Visible, session.Visited);
    }

    public LiveEngine(Document document, IReadOnlyDictionary<string,Block> ids, Func<Block,string> read, Func<Block,int> select, Func<Block,IReadOnlyList<VisibleRow>> rows, Func<string,bool> hasVisited)
    {
        doc = document;
        visited = hasVisited;
        pageIds = doc.Pages.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        var audioTargets = new HashSet<string>(StringComparer.Ordinal);
        foreach (var page in doc.Pages)
        {
            int count = 0;
            foreach (var block in page.Blocks)
                if (block.Type == "audio" && block.Id is { } id && doc.Live!.Bindings?.GetValueOrDefault(id)?.Sound != null)
                {
                    audioTargets.Add(id);
                    if (doc.Live.Bindings[id].SoundAt is { } anchor)
                        Contract.Need(page.Blocks.Any(t => t.Type == "text" && t.Id == anchor), UiText.Get("SoundAnchor"));
                    count++;
                }
            Contract.Need(count <= 4, UiText.Get("SoundLimit"));
        }
        blocks = ids;
        live = doc.Live!;
        input = read;
        choice = select;
        visible = rows;
        foreach (var b in ids.Values.Where(b=>b.InputKind=="number"))
            Contract.Need(b.Minimum is null or >= -1e12 && b.Maximum is null or <= 1e12 &&
                (b.Minimum == null || b.Maximum == null || b.Maximum > b.Minimum) &&
                (string.IsNullOrEmpty(b.Initial) || double.TryParse(b.Initial, NumberStyles.Float, Inv, out var initial) &&
                    (b.Minimum == null || initial >= b.Minimum) && (b.Maximum == null || initial <= b.Maximum)),"Intervalo de entrada no válido.");
        foreach (var (name,spec) in live.Datasets ?? [])
        {
            var data = Lookup(doc.Datasets, name);
            Contract.Need(spec is not null && Field(data,spec.Key).Type == "text", $"live.datasets.{name}.key requiere texto.");
            var keys = new HashSet<string>();
            foreach (var row in data.Rows)
                Contract.Need(row.TryGetValue(spec.Key, out var key) && key.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrWhiteSpace(key.GetString()) && keys.Add(key.GetString()!), $"Clave ausente o repetida en {name}.");
        }
        foreach (var (id,binding) in live.Bindings ?? [])
        {
            if (binding?.OptionsFrom is not { } source) continue;
            var selector=Lookup(ids,id);
            var table=Lookup(ids,source);
            var filters=table.Filters?.Where(f=>f.Selector==id).ToArray() ?? [];
            Contract.Need(selector.Type=="selector" && table.Type=="table" && filters.Length==1 &&
                selector.Options is [{ Value.ValueKind: JsonValueKind.Null }],"Se requiere una opción inicial nula y un filtro de tabla.");
            string name=table.Dataset!;
            var data=doc.Datasets[name];
            var field=Field(data,filters[0].Field);
            Contract.Need(live.Datasets?.GetValueOrDefault(name)?.Columns?.ContainsKey(field.Id)!=true,
                "El selector requiere una columna de origen.");
            cost+=data.Rows.Length;
            Contract.Need(cost<=1000000,"Demasiadas opciones.");
            choiceTypes[id]=TypeOf(field.Type);
            var distinct=new HashSet<object>();
            var options=new List<SelectionOption>(selector.Options);
            foreach (var row in data.Rows)
            {
                var cell=row.GetValueOrDefault(field.Id);
                var value=Read(cell);
                if (value is Missing || value is string s && string.IsNullOrWhiteSpace(s) || !distinct.Add(value)) continue;
                Contract.Need(options.Count<=2048,"Demasiadas opciones.");
                options.Add(new(ReaderSession.Display(cell,field),cell));
            }
            choices.Add(id,options.ToArray());
        }
        foreach (var name in live.Rules?.Keys ?? Enumerable.Empty<string>())
        {
            var node = Rule(name, 0);
            Charge(node,1);
        }
        foreach (var (name,spec) in live.Datasets ?? [])
        {
            var data = doc.Datasets[name];
            var computed = columns[name] = [];
            target = "data:" + name;
            dependencies[target] = [];
            foreach (var (id,formula) in spec.Columns ?? [])
            {
                Contract.Need(formula != null && id != spec.Key && data.Rows.All(row => !row.ContainsKey(id)),
                    $"live.datasets.{name}.{id} sustituye datos originales.");
                var node = Compile(formula.Expr, name, 0);
                var field = Field(data,id);
                Require(node, TypeOf(field.Type));
                Contract.Need((formula.Unit == null || formula.Unit==field.Unit) &&
                    (node.Unit == null || field.Unit==node.Unit),$"Unidad de columna incompatible en {name}.{id}.");
                Charge(node, data.Rows.Length);
                computed.Add(id,node);
            }
        }
        var pageTexts=new Dictionary<int,string>();
        foreach (var (name,b) in live.Bindings ?? [])
        {
            var block = Lookup(ids,name);
            target = "block:" + name;
            dependencies[target] = [];
            Contract.Need(b != null, $"Falta el enlace de {name}.");
            Contract.Need(b.SoundAt == null || b.Sound != null, UiText.Get("SoundAnchor"));
            if (b.Sound != null)
                Contract.Need(b.Sound is "once" or "loop" && audioTargets.Contains(name), UiText.Get("SoundLimit"));
            if (b.Cite is { } cite)
            {
                Contract.Need(block.Type is "text" or "chart" or "progress" && live.Evidence!=null &&
                    cite.Page>=1 && cite.Page<=live.Evidence.Pages.Length &&
                    !string.IsNullOrWhiteSpace(cite.Quote) && cite.Quote.Length<=2000,UiText.Get("SourceInvalid"));
                if(!pageTexts.TryGetValue(cite.Page,out var text))
                    pageTexts[cite.Page]=text=SourceIndex.Normalize(live.Evidence.Pages[cite.Page-1]);
                cost+=text.Length;
                Contract.Need(cost<=1000000 && text.Contains(SourceIndex.Normalize(cite.Quote),StringComparison.Ordinal),
                    UiText.Get("SourceInvalid"));
            }
            if (b.Step is { } step)
            {
                Contract.Need(block.Type=="input" && block.InputKind=="range" && step>0 &&
                    block.Minimum is { } min && block.Maximum is { } max &&
                    min>=-1e12 && max<=1e12 && min==Math.Truncate(min) && max==Math.Truncate(max) &&
                    max>min && (max-min)%step==0 && (max-min)/step<=10000 &&
                    (string.IsNullOrEmpty(block.Initial) ||
                        decimal.TryParse(block.Initial,NumberStyles.Float,Inv,out var start) &&
                        start>=(decimal)min && start<=(decimal)max && (start-(decimal)min)%step==0),
                    $"Paso de control no válido en {name}.");
            }
            if (b.When != null) Require(Rule(b.When,0),Kind.Flag);
            if (b.Progress != null)
            {
                Contract.Need(block.Type == "progress","progress requiere un indicador.");
                Require(Rule(b.Progress,0),Kind.Number);
            }
            if (b.Differences != null)
            {
                Contract.Need(block.Type == "table" && block.Compare,"differences requiere una tabla comparable.");
                Require(Rule(b.Differences,0),Kind.Flag);
            }
            if (b.View != null)
                Contract.Need(block.Type == "chart" && Lookup(ids,b.View) is {Type:"table"} table &&
                    table.Dataset == block.Dataset, "view requiere una tabla con los mismos datos.");
            if (b.Where is { } test)
            {
                Contract.Need(block.Type == "table","where requiere una tabla.");
                var node = Compile(test,block.Dataset,0);
                Require(node,Kind.Flag);
                Charge(node,doc.Datasets[block.Dataset!].Rows.Length);
                predicates[test] = node;
            }
            if (b.StartField != null)
                Contract.Need(block.Type=="chart" && Field(doc.Datasets[block.Dataset!],b.StartField) is {Type:"number"} start &&
                    start.Unit == Field(doc.Datasets[block.Dataset!],block.Chart!.Value).Unit,"Intervalo de gráfico inválido.");
            if (b.Artwork != null)
            {
                Contract.Need(block.Type=="text" && b.Artwork.Length is >=1 and <=64,"La ilustración requiere un texto.");
                foreach (var band in b.Artwork)
                    Contract.Need(band is {Fill:not null, Points.Length: >=6 and <=256} && Contract.IsColor(band.Fill) &&
                        band.Points.Length%2==0 && band.Points.All(n=>n is >=0 and <=1),"Polígono inválido.");
            }
            Contract.Need(b.Variant is null or "hero" or "warning" or "card" or "caption" or "accent", "Variante visual inválida.");
            Contract.Need(b.Export is null || b.Export == "text" && block.Type == "text","export requiere texto.");
            if (block.Type == "text")
            {
                Contract.Need(block.Spans?.All(span => !span.Text.Contains("{{",StringComparison.Ordinal)) != false &&
                    (block.Spans == null || !block.Text!.Contains("{{",StringComparison.Ordinal)),"Los marcadores de cálculo requieren texto sencillo.");
                foreach (System.Text.RegularExpressions.Match match in Placeholder.Matches((block.Title ?? "") + " " + block.Text))
                {
                    Rule(match.Groups[1].Value,0);
                    cost += 32;
                }
            }
        }
        Contract.Need(cost <= 1_000_000, "Presupuesto de operaciones v3 superado.");
    }

    private void Charge(Node n,int count)
    {
        cost += (long)n.Work * Math.Max(1,count);
        Contract.Need(cost <= 1_000_000, "Presupuesto de operaciones v3 superado.");
    }

    private static T Lookup<T>(IReadOnlyDictionary<string,T>? map, string? key)
    {
        if (!Contract.ValidId(key) || map == null || !map.TryGetValue(key!,out var value) || value is null)
            throw new InvalidDataException($"Referencia v3 desconocida: {key}.");
        return value;
    }
    private static Field Field(Dataset data,string name) => data.Fields.FirstOrDefault(x => x.Id == name)
        ?? throw new InvalidDataException($"Campo desconocido: {name}.");
    private static Kind TypeOf(string type) => type switch
    {
        "number" => Kind.Number, "boolean" => Kind.Flag, "date" => Kind.Date, _ => Kind.Text
    };
    private static void Require(Node node,Kind type) =>
        Contract.Need(node.Type == type || node.Type == Kind.Missing, $"Se esperaba {type} y se obtuvo {node.Type}.");
    private Node Rule(string name, int depth)
    {
        if (rules.TryGetValue(name,out var existing)) return existing;
        var formula = Lookup(live.Rules,name);
        Contract.Need(depth <= 32 && compiling.Add(name), $"Ciclo o profundidad excesiva en {name}.");
        var parent = target;
        target = name;
        dependencies[name] = [];
        var node = Compile(formula.Expr,null,depth);
        if (formula.Unit != null)
        {
            Require(node,Kind.Number);
            Contract.Need(node.Unit == null || formula.Unit == node.Unit,$"Unidad incompatible en {name}.");
            node = node with { Unit = formula.Unit };
        }
        Contract.Need(node.Height<=32,$"Cadena de reglas demasiado profunda en {name}.");
        target = parent;
        compiling.Remove(name);
        return rules[name] = node;
    }

    private static object Read(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.String => e.GetString()!,
        JsonValueKind.True or JsonValueKind.False => e.GetBoolean(),
        JsonValueKind.Number when e.TryGetDecimal(out var d) => d,
        _ => new Missing("unknown")
    };
    private static Kind KindOf(object o) => o switch
    {
        decimal => Kind.Number, bool => Kind.Flag, string => Kind.Text, DateOnly => Kind.Date, _ => Kind.Missing
    };
    private static object Date(string s) => DateOnly.TryParseExact(s,["yyyy-MM-dd","dd/MM/yyyy"],Inv,
        DateTimeStyles.None,out var d) ? d : new Missing("invalid");
    public object? Answer(Block b) => InputValue(b) is { } value and not Missing ? value : null;
    private object InputValue(Block b)
    {
        if (b.Options is not null && b.Type == "selector") return Read(Options(b)[choice(b)].Value);
        string s = input(b);
        if (b.InputKind == "date") return Date(s);
        if (Contract.InputFieldType(b.InputKind) == "boolean")
            return bool.TryParse(s,out var flag) ? flag : new Missing("invalid");
        if (Contract.InputFieldType(b.InputKind) != "number") return s;
        const NumberStyles style = NumberStyles.Float;
        if (!decimal.TryParse(s.Trim().Replace(',','.'),style,Inv,out var d) ||
            b.Minimum is { } min && (double)d < min || b.Maximum is { } max && (double)d > max)
            return new Missing("invalid");
        return d;
    }

    private Node Compile(JsonElement e, string? dataset, int depth)
    {
        Contract.Need(++nodes <= 10000 && depth <= 32,$"Expresión demasiado grande en {target}.");
        if (e.ValueKind != JsonValueKind.Array)
        {
            var literal = Read(e);
            Contract.Need(literal is not Missing, $"Literal inválido en {target}.");
            return new(KindOf(literal),_ => literal,1);
        }
        Contract.Need(e.GetArrayLength() is >=1 and <=65 && e[0].ValueKind == JsonValueKind.String,
            $"Expresión inválida en {target}.");
        string op = e[0].GetString()!;
        int n = e.GetArrayLength()-1;
        void Count(int expected) => Contract.Need(n == expected,$"{op} requiere {expected} argumentos en {target}.");
        string Name(int i) => e[i].ValueKind == JsonValueKind.String ? e[i].GetString()! :
            throw new InvalidDataException($"Identificador inválido en {target}.");
        switch (op)
        {
            case "rule":
                Count(1);
                string id = Name(1);
                var rule = Rule(id,depth+1);
                Contract.Need(dataset == null || !dependencies[id].Contains(ViewChange),
                    "Una fila o filtro no puede depender de un agregado de vista.");
                dependencies[target].UnionWith(dependencies[id]);
                return new(rule.Type,_ => Value(id),1,rule.Unit,rule.Height+1);
            case "visited":
                Count(1);
                string pageId = Name(1);
                Contract.Need(pageIds.Contains(pageId), $"Página desconocida en {target}.");
                UsesVisits=true;
                dependencies[target].Add("@visited");
                return new(Kind.Flag, _ => visited(pageId), 1);
            case "input":
                Count(1);
                var b = Lookup(blocks,Name(1));
                Contract.Need(b.Type is "input" or "selector","Se esperaba un campo de entrada.");
                dependencies[target].Add(b.Id!);
                var kind = b.InputKind == "date" ? Kind.Date : TypeOf(Contract.InputFieldType(b.InputKind));
                if (choiceTypes.TryGetValue(b.Id!,out var dynamicKind)) kind=dynamicKind;
                else if (b.Type == "selector")
                {
                    var kinds = b.Options!.Select(o => KindOf(Read(o.Value))).Where(k=>k!=Kind.Missing).Distinct().ToArray();
                    Contract.Need(kinds.Length == 1,"El selector enlazado requiere un único tipo de dato.");
                    kind = kinds[0];
                }
                return new(kind,_ => InputValue(b),1);
            case "aggregate":
                Count(3);
                Contract.Need(dataset == null,"Un agregado solo puede aparecer en una regla.");
                string operation = Name(1), measure = Name(3);
                var table = Lookup(blocks,Name(2));
                Contract.Need(table.Type == "table" && operation is "sum" or "count" or "min" or "max" or "average",
                    "Operación o tabla de agregado incorrecta.");
                var source = doc.Datasets[table.Dataset!];
                Contract.Need(operation == "count" && measure == "*" || Field(source,measure).Type == "number",
                    "El agregado requiere una columna numérica.");
                dependencies[target].Add(ViewChange);
                return new(Kind.Number,_ =>
                {
                    var items = visible(table);
                    if (measure == "*") return (decimal)items.Count;
                    decimal[] amounts = items.Select(item=>item.Value(measure)).Where(cell=>cell.ValueKind==JsonValueKind.Number)
                        .Select(cell=>cell.GetDecimal()).ToArray();
                    if (operation=="count") return (decimal)amounts.Length;
                    if (amounts.Length==0) return new Missing("na");
                    return operation switch
                    {
                        "min" => amounts.Min(), "max" => amounts.Max(), "average" => amounts.Average(), _ => amounts.Sum()
                    };
                },1+source.Rows.Length,operation=="count" ? null : Field(source,measure).Unit);
            case "row":
            case "cell":
                Count(op == "row" ? 1 : 3);
                string name = op == "row" ? dataset ?? throw new InvalidDataException("row fuera de tabla.") : Name(1);
                string field = Name(n);
                var data = Lookup(doc.Datasets,name);
                var descriptor=Field(data,field);
                var type = TypeOf(descriptor.Type);
                if (op == "row" && target.StartsWith("block:",StringComparison.Ordinal))
                    return new(type,r => Read(r!.Value(field)),1,descriptor.Unit);
                Contract.Need(live.Datasets?.GetValueOrDefault(name)?.Columns?.ContainsKey(field)!=true,
                    "Use campos de origen en las fórmulas de columna.");
                if (op == "row") return new(type,r => Read(r!.Value(field)),1,descriptor.Unit);
                string key = Lookup(live.Datasets,name).Key;
                string wanted = Name(2);
                var row = data.Rows.FirstOrDefault(r=>r[key].GetString()==wanted);
                Contract.Need(row!=null,$"Clave inexistente en {name}.");
                var value = Read(row.GetValueOrDefault(field));
                return new(type,_=>value,1,descriptor.Unit);
            case "missing":
                Count(1);
                Contract.Need(Name(1) is "unknown" or "excluded" or "unquoted" or "na","Estado inválido.");
                var absent = new Missing(Name(1));
                return new(Kind.Missing,_=>absent,1);
        }
        var args = e.EnumerateArray().Skip(1).Select(a => Compile(a,dataset,depth+1)).ToArray();
        long workNeeded = 1L + args.Sum(a=>(long)a.Work);
        Contract.Need(workNeeded<=1_000_000,"Presupuesto de operaciones v3 superado.");
        int work=(int)workNeeded;
        int height = 1 + args.Select(a=>a.Height).DefaultIfEmpty().Max();
        Contract.Need(height<=32,"Cadena de expresiones demasiado profunda.");
        string? common = null;
        if (op is "add" or "sub" or "min" or "max" or "if" or "lt" or "le" or "gt" or "ge" or "eq")
        {
            var units = args.Skip(op=="if"?1:0).Select(a=>a.Unit).OfType<string>().Distinct().ToArray();
            Contract.Need(units.Length<=1,$"Unidades incompatibles en {target}.");
            common = units.FirstOrDefault();
        }
        void All(Kind k) { foreach (var a in args) Require(a,k); }
        if (op == "if")
        {
            Count(3);
            Require(args[0],Kind.Flag);
            var result = args[1].Type == Kind.Missing ? args[2].Type : args[1].Type;
            Require(args[2],result);
            return new(result,r => args[0].Read(r) switch
            {
                bool condition => args[condition ? 1 : 2].Read(r),
                var error => error
            },work,common,height);
        }
        Kind output;
        switch (op)
        {
            case "concat": All(Kind.Text); output = Kind.Text; break;
            case "date": Count(1); All(Kind.Text); output = Kind.Date; break;
            case "days": Count(2); All(Kind.Date); output = Kind.Number; break;
            case "and": case "or": Count(2); All(Kind.Flag); output = Kind.Flag; break;
            case "not": Count(1); All(Kind.Flag); output = Kind.Flag; break;
            case "eq": case "lt": case "gt": case "le": case "ge":
                Count(2);
                All(args[0].Type == Kind.Missing ? args[1].Type : args[0].Type);
                output = Kind.Flag;
                break;
            case "percent": case "abs": Count(1); All(Kind.Number); output=Kind.Number; break;
            case "add": case "sub": case "mul": case "div": case "min": case "max": case "round":
                Count(2); All(Kind.Number); output=Kind.Number; break;
            default: throw new InvalidDataException($"Operación no admitida en {target}: {op}.");
        }
        string? resultUnit = output != Kind.Number ? null : op switch
        {
            "round" or "abs" => args[0].Unit,
            "mul" when args.Count(a=>a.Unit!=null)==1 => args.First(a=>a.Unit!=null).Unit,
            "div" when args[1].Unit==null => args[0].Unit,
            _ => common
        };
        return new(output,r =>
        {
            var a = args.Select(x=>x.Read(r)).ToArray();
            if (a.OfType<Missing>().FirstOrDefault() is { } missing) return missing;
            decimal D(int i) => (decimal)a[i];
            int Compare() => a[0] is string s ? string.CompareOrdinal(s,(string)a[1]) : ((IComparable)a[0]).CompareTo(a[1]);
            return op switch
            {
                "date" => Date((string)a[0]),
                "days" => (decimal)(((DateOnly)a[0]).DayNumber-((DateOnly)a[1]).DayNumber),
                "concat" => a.Sum(x => ((string)x).Length) <= 16384 ? string.Concat(a) : new Missing("limit"),
                "eq" => Equals(a[0],a[1]), "lt" => Compare()<0, "le" => Compare()<=0,
                "gt" => Compare()>0, "ge" => Compare()>=0,
                "and" => (bool)a[0] && (bool)a[1], "or" => (bool)a[0] || (bool)a[1], "not" => !(bool)a[0],
                "percent" => D(0)/100,
                "add" => D(0)+D(1), "sub" => D(0)-D(1), "mul" => D(0)*D(1), "div" => D(0)/D(1),
                "min" => Math.Min(D(0),D(1)), "max" => Math.Max(D(0),D(1)), "abs" => Math.Abs(D(0)),
                "round" when D(1) is >=0 and <= 28 && decimal.Truncate(D(1)) == D(1) =>
                    decimal.Round(D(0),(int)D(1),MidpointRounding.AwayFromZero),
                _ => new Missing("invalid")
            };
        },work,resultUnit,height);
    }

    private static object Safe(Node n, VisibleRow? row = null)
    {
        try { return n.Read(row); }
        catch (ArithmeticException) { return new Missing("invalid"); }
    }
    public object Value(string id) => values.TryGetValue(id,out var cached) ? cached : values[id] = Safe(rules[id]);
    public bool Test(JsonElement test, VisibleRow row) => Safe(predicates[test],row) is true;
    public void Invalidate(string id)
    {
        foreach (var (name,deps) in dependencies)
            if (deps.Contains(id) || deps.Contains(ViewChange))
            {
                if (name.StartsWith("data:",StringComparison.Ordinal)) tables.Remove(name[5..]);
                else values.Remove(name);
            }
    }
    public Calculation Result(string name)
    {
        var formula = Lookup(live.Rules,name);
        object v = Value(name);
        string label = v switch
        {
            Missing m => m.Code switch
            {
                "unknown" => UiText.Get("LiveUnknown"), "na" => UiText.Get("LiveNa"), "excluded" => UiText.Get("LiveExcluded"),
                "unquoted" => UiText.Get("LiveUnquoted"), _ => UiText.Get("LiveInvalid")
            },
            decimal d => d.ToString(formula.Unit == "€" ? "N2" : "#,##0.################",UiText.Culture)
                + (string.IsNullOrEmpty(formula.Unit) ? "" : " " + formula.Unit),
            bool flag => flag ? UiText.Get("LiveYes") : UiText.Get("LiveNo"),
            DateOnly date => date.ToString("d",UiText.Culture),
            _ => (string)v
        };
        return new((v as Missing)?.Code ?? "ok",v is Missing ? null : v,label,formula.Source);
    }
    public string Explain(string text)
    {
        var lines = new List<string>();
        var visited = new HashSet<string>();
        string Describe(JsonElement e)
        {
            if (e.ValueKind != JsonValueKind.Array) return Read(e).ToString()!;
            var op=e[0].GetString()!;
            if (op=="input")
            {
                var b = blocks[e[1].GetString()!];
                return b.Title+" ("+InputValue(b)+")";
            }
            if (op=="rule")
            {
                string key=e[1].GetString()!;
                ExplainRule(key);
                return key+" ("+Result(key).Display+")";
            }
            var parts=e.EnumerateArray().Skip(1).Select(Describe).ToArray();
            var sign=op switch { "sub"=>"−","mul"=>"×","div"=>"÷","add"=>"+","gt"=>">","lt"=>"<","eq"=>"=",
                "ge"=>"≥","le"=>"≤",_=>null };
            return sign!=null ? "("+string.Join(" "+sign+" ",parts)+")" : op+"("+string.Join(", ",parts)+")";
        }
        void ExplainRule(string key)
        {
            if (!visited.Add(key) || visited.Count>20) return;
            var f=live.Rules![key];
            if (f.Expr.GetRawText().Length>1500 || rules[key].Type==Kind.Text) return;
            string description=Describe(f.Expr);
            string source=string.IsNullOrWhiteSpace(f.Source) ? "" : " · "+f.Source;
            lines.Add(key+" = "+description+" → "+Result(key).Display+source);
        }
        foreach (System.Text.RegularExpressions.Match m in Placeholder.Matches(text)) ExplainRule(m.Groups[1].Value);
        return string.Join(Environment.NewLine,lines);
    }
    public string? Expand(string? text)
    {
        if (text == null) return null;
        int left = 65536;
        return Placeholder.Replace(text,m =>
        {
            if (left <= 0) return "";
            var result = Result(m.Groups[1].Value).Display;
            left -= result.Length;
            return left < 0 ? "…" : result;
        });
    }
    public Dataset Data(string name)
    {
        var data = doc.Datasets[name];
        if (!columns.TryGetValue(name,out var fields) || fields.Count == 0) return data;
        if (tables.TryGetValue(name,out var cached)) return cached;
        var rows = data.Rows.Select((raw,index) =>
        {
            var row = new VisibleRow(index,raw);
            var result = new Dictionary<string,JsonElement>(raw);
            foreach (var (id,node) in fields)
                if (Safe(node,row) is { } v and not Missing) result[id] = JsonSerializer.SerializeToElement(v);
            return result;
        }).ToArray();
        return tables[name] = data with { Rows = rows };
    }
}
