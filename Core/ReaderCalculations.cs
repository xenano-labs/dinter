using System.Text;
using System.Text.Json;

namespace Documentos;

public sealed partial class ReaderSession
{
    private LiveEngine? _engine;
    private LiveEngine? Engine => document.Live == null ? null :
        _engine ??= new LiveEngine(document,_blocks,Input,Choice,Visible,Visited);
    private void Invalidate(string id)
    {
        Engine?.Invalidate(id);
    }
    public BindingSpec? Binding(Block block) => block.Id == null ? null : document.Live?.Bindings?.GetValueOrDefault(block.Id);
    public bool Shown(Block block) => Binding(block)?.When is not { } id || Engine!.Value(id) is true;
    public string Explanation(Block block) => Binding(block) != null && block.Type == "text" ?
        Engine!.Explain(block.Text!) : "";
    public Calculation Calculate(string id) => Engine?.Result(id) ?? throw new InvalidDataException("Sin reglas.");
    public Block Resolve(Block block)
    {
        if (Binding(block) is not { } binding) return block;
        if (block.Type == "text")
            block = block with { Text = Engine!.Expand(block.Text), Title = Engine.Expand(block.Title) };
        if (binding.Progress is { } id)
            block = block with { Value = Engine!.Value(id) is decimal v ?
                Math.Clamp((double)v,block.Minimum!.Value,block.Maximum!.Value) : null };
        return block;
    }
    public ChartDisplay Chart(Block chart)
    {
        var data = Data(chart);
        if (Binding(chart)?.View is { } id)
            data = data with { Rows = Visible(_blocks[id]).Select(r => data.Rows[r.Index]).ToArray() };
        return DocumentPresentation.Chart(document,chart,data,Binding(chart)?.StartField);
    }
    public Field[] ComparisonFields(Block table)
    {
        var fields = Columns(table).Concat(DetailFields(table)).Distinct();
        if (Binding(table)?.Differences is not { } id || Engine!.Value(id) is not true) return fields.ToArray();
        var rows = Selected(table);
        return fields.Where(f => rows.Count < 2 || rows.Skip(1).Any(r =>
            !Equal(rows[0].Value(f.Id),r.Value(f.Id)))).ToArray();
    }
    public bool IsLive => document.Version==3;
    public string CellTrace(Block table,VisibleRow row,Field field)
    {
        if (document.Live?.Datasets?.GetValueOrDefault(table.Dataset!)?.Columns?.GetValueOrDefault(field.Id) is not { } formula)
            return "";
        string Describe(JsonElement expr)
        {
            if (expr.ValueKind!=JsonValueKind.Array) return expr.ToString();
            string op=expr[0].GetString()!;
            if (op=="row")
            {
                string key=expr[1].GetString()!;
                var column=Data(table).Fields.First(f=>f.Id==key);
                return column.Label+" ("+Display(row.Value(key),column)+")";
            }
            if (op=="rule") return Calculate(expr[1].GetString()!).Display;
            if (op=="input")
            {
                var b=_blocks[expr[1].GetString()!];
                return b.Title+" ("+(b.Type=="selector" ? Options(b)[Choice(b)].Label : Input(b))+")";
            }
            var parts=expr.EnumerateArray().Skip(1).Select(Describe).ToArray();
            string? sign=op switch { "sub"=>"−","mul"=>"×","div"=>"÷","add"=>"+","gt"=>">","lt"=>"<","eq"=>"=",
                "ge"=>"≥","le"=>"≤",_=>null };
            return sign!=null ? "("+string.Join(" "+sign+" ",parts)+")" : op+"("+string.Join(", ",parts)+")";
        }
        var expression=formula.Expr.GetRawText().Length<=3000 ? Describe(formula.Expr) : field.Label;
        return expression+" → "+Display(row.Value(field.Id),field)+(string.IsNullOrEmpty(formula.Source) ? "" : "\n"+formula.Source);
    }
    public string HiddenSelection(Block table)
    {
        if (document.Version!=3 || !_selection.TryGetValue(table.Id!,out var set) || set.Count==0) return "";
        var hidden=set.Except(Selected(table).Select(r=>r.Index)).Take(4).ToArray();
        if (hidden.Length==0) return "";
        var data=Data(table);
        string field=document.Live?.Datasets?.GetValueOrDefault(table.Dataset!)?.Key ?? Columns(table)[0].Id;
        return "\n"+UiText.Format("LiveHidden",string.Join(", ",hidden.Select(i=>
            DocumentPresentation.ShortCaption(data.Rows[i].GetValueOrDefault(field).ToString()))));
    }

    public string PageText(Page page)
    {
        var output = new StringBuilder(page.Title).AppendLine();
        void Add(Block[] blocks)
        {
            foreach (var raw in blocks)
            {
                if (!Shown(raw) || raw.Type is "input" or "selector" or "link") continue;
                var b = Resolve(raw);
                if (b.Title != null) output.AppendLine(b.Title);
                if (b.Text != null) output.AppendLine(b.Text);
                else if (b.Spans != null) output.AppendLine(string.Concat(b.Spans.Select(span=>span.Text)));
                if(Binding(raw)?.Cite is { } citation)
                    output.AppendLine(document.Live!.Evidence!.Label(citation.Page)+" · "+citation.Quote);
                if (b.Type=="progress" && b.Value!=null) output.AppendLine($"{b.Value} / {b.Maximum}");
                if (b.Type=="chart")
                    foreach (var point in Chart(b).Points) output.AppendLine(point.Label+" · "+point.Value);
                if (b.Type == "metric") output.AppendLine(Measure(b));
                if (b.Type == "table")
                {
                    var fields = Columns(b);
                    output.AppendLine(string.Join("\t", fields.Select(f=>f.Label)));
                    foreach (var row in Visible(b))
                    {
                        output.AppendLine(string.Join("\t",fields.Select(f=>Display(row.Value(f.Id),f).ReplaceLineEndings(" "))));
                        Contract.Need(output.Length <= 2000000,"Resumen demasiado largo.");
                    }
                    output.AppendLine();
                }
                if (b.Blocks != null) Add(b.Blocks);
                Contract.Need(output.Length <= 2000000,"Resumen demasiado largo.");
            }
        }
        Add(page.Blocks);
        return output.ToString();
    }

    public string ReportText()
    {
        var report = new StringBuilder(document.Title).AppendLine();
        foreach (var page in document.Pages)
        {
            report.AppendLine().AppendLine(PageText(page));
            Contract.Need(report.Length<=2000000,UiText.Get("LiveTooMany"));
        }
        return report.ToString();
    }

    public void SetValue(string id,string value)
    {
        if (!_blocks.TryGetValue(id,out var b) || b.Type is not ("input" or "selector"))
            throw new InvalidDataException($"Campo desconocido: {id}.");
        if (b.Type == "input") SetInput(b,value);
        else if (int.TryParse(value,out int index)) Choose(b,index);
        else throw new InvalidDataException("Indique el índice de la opción.");
    }
}
