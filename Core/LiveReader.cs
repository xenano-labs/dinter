using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Documentos;

public sealed partial class ReaderSession
{
    private LiveEngine? _engine;
    private LiveEngine? Engine => document.Live == null ? null :
        _engine ??= new LiveEngine(document,_blocks,Input,Choice,Visible);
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
                if (b.Type=="progress" && b.Value!=null) output.AppendLine($"{b.Value} / {b.Maximum}");
                if (b.Type=="chart")
                    foreach (var point in Chart(b).Points) output.AppendLine(point.Label+" · "+point.Value);
                if (b.Type == "metric") output.AppendLine(Measure(b));
                if (b.Type == "table")
                {
                    var fields = Columns(b);
                    output.AppendLine(string.Join(" · ", fields.Select(f=>f.Label)));
                    foreach (var row in Visible(b))
                    {
                        output.AppendLine(string.Join(" · ",fields.Select(f=>Display(row.Value(f.Id),f))));
                        Contract.Need(output.Length <= 2000000,"Resumen demasiado largo.");
                    }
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

    private string? _fingerprint, _statePath;
    private bool _remember;
    private byte[]? _priorState;
    private static readonly object ReadingLock = new();
    public string? PageId { get; private set; }
    public bool RememberAnswers => _remember;
    public string? StorageError { get; private set; }
    public bool HasMemory => _statePath != null;
    private sealed record Bookmark(int Version,string Fingerprint,string Page);
    private readonly Dictionary<int,int> _tabs = [];
    private readonly Block[] _tabBlocks = document.AllBlocks().Where(b=>b.Type=="tabs").ToArray();
    public int Tab(Block block) => _tabs.GetValueOrDefault(Array.FindIndex(_tabBlocks,b=>ReferenceEquals(b,block)),block.Default);
    public void OpenTab(Block block,int index)
    {
        int position = Array.FindIndex(_tabBlocks,b=>ReferenceEquals(b,block));
        if (position < 0 || (uint)index >= block.Blocks!.Length || Tab(block)==index) return;
        _tabs[position] = index;
        SaveProgress();
    }
    private sealed record State(Bookmark Mark,Dictionary<string,string>? Inputs,Dictionary<string,int>? Choices,
        Dictionary<int,int>? Tabs = null,Dictionary<string,int[]>? SelectedRows = null);
    public string BookmarkJson() => JsonSerializer.Serialize(new Bookmark(1,_fingerprint ??
        throw new InvalidOperationException(),PageId ?? document.Pages[0].Id));
    public string ReadBookmark(string text)
    {
        Contract.Need(text.Length <= 16384 && _fingerprint != null,"Marcador inválido.");
        return ValidateMark(JsonSerializer.Deserialize<Bookmark>(text));
    }
    private string ValidateMark(Bookmark? mark)
    {
        Contract.Need(mark is { Version:1 } && mark.Fingerprint == _fingerprint &&
            document.Pages.Any(p=>p.Id==mark.Page),"Este marcador no corresponde al documento.");
        return mark.Page;
    }
    public void AttachMemory(IReadOnlyDictionary<string,byte[]> assets,string? directory = null)
    {
        if (document.Version != Contract.LiveVersion) return;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(SHA256.HashData(Encoding.UTF8.GetBytes(AuthoringDraft.Manifest(document))));
        foreach (var item in assets.OrderBy(a=>a.Key,StringComparer.Ordinal))
        {
            hash.AppendData(SHA256.HashData(Encoding.UTF8.GetBytes(item.Key)));
            hash.AppendData(SHA256.HashData(item.Value));
        }
        _fingerprint = Convert.ToHexStringLower(hash.GetHashAndReset());
        directory ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Dinter","Reading");
        _statePath = Path.Combine(directory,_fingerprint+".json");
        try
        {
            if (!File.Exists(_statePath) || new FileInfo(_statePath).Length > 262144) return;
            _priorState = File.ReadAllBytes(_statePath);
            var state = JsonSerializer.Deserialize<State>(_priorState);
            if (state == null) return;
            PageId = ValidateMark(state.Mark);
            foreach (var (position,index) in state.Tabs ?? [])
                if ((uint)position < _tabBlocks.Length && (uint)index < _tabBlocks[position].Blocks!.Length)
                    _tabs[position] = index;
            _remember = state.Inputs != null;
            if (!_remember) return;
            foreach (var (id,indices) in state.SelectedRows ?? [])
                if (indices != null && _blocks.TryGetValue(id,out var table) && table.Type=="table" && table.Compare)
                    _selection[id] = indices.Where(i => (uint)i < document.Datasets[table.Dataset!].Rows.Length).ToHashSet();
            foreach (var (id,value) in state.Inputs!)
                if (_blocks.TryGetValue(id,out var b) && value != null && ValidMemory(b,value) &&
                    (b.InputKind != "range" || decimal.TryParse(value,System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,out var number) &&
                    (double)number >= b.Minimum && (double)number <= b.Maximum)) SetInput(b,value);
            foreach (var (id,index) in state.Choices ?? [])
                if (_blocks.TryGetValue(id,out var b) && b.Type == "selector" && (uint)index < b.Options!.Length) Choose(b,index);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        { StorageError = ex.Message; }
    }
    private static bool Rememberable(Block b) => b.Type == "input" && b.InputKind is "checkbox" or "switch" or "number" or "range" or "date";
    private static bool ValidMemory(Block b,string s) => Rememberable(b) && s.Length <= 64 && b.InputKind switch
    {
        "checkbox" or "switch" => s is "true" or "false",
        "date" => DateOnly.TryParseExact(s,["yyyy-MM-dd","dd/MM/yyyy"],System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None,out _),
        _ => decimal.TryParse(s.Replace(',','.'),System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture,out _)
    };
    public void Visit(string page)
    {
        PageId = page;
        SaveProgress();
    }
    public void Remember(bool enabled)
    {
        _remember = enabled;
        SaveProgress();
    }
    public void Forget()
    {
        if (_statePath == null) return;
        try { lock (ReadingLock) File.Delete(_statePath); _remember = false; _statePath = null; StorageError = null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { StorageError = ex.Message; }
    }
    public void SaveProgress()
    {
        if (_statePath == null || PageId == null) return;
        string temp = _statePath+"."+Guid.NewGuid().ToString("N");
        try
        {
            var state = new State(new(1,_fingerprint!,PageId),
                _remember ? _inputs.Where(p=>ValidMemory(_blocks[p.Key],p.Value)).ToDictionary() : null,
                _remember ? _choices : null,_tabs,
                _remember ? _selection.ToDictionary(pair=>pair.Key,pair=>pair.Value.Order().ToArray()) : null);
            var bytes = JsonSerializer.SerializeToUtf8Bytes(state);
            Contract.Need(bytes.Length <= 262144,"Demasiadas respuestas para guardar.");
            Directory.CreateDirectory(Path.GetDirectoryName(_statePath)!);
            lock (ReadingLock)
            {
                if (_priorState != null && bytes.AsSpan().SequenceEqual(_priorState)) return;
                Contract.Need(File.Exists(_statePath) ?
                    _priorState != null && new FileInfo(_statePath).Length <= 262144 &&
                    File.ReadAllBytes(_statePath).AsSpan().SequenceEqual(_priorState) :
                    _priorState == null,UiText.Get("LiveConflict"));
                try { File.WriteAllBytes(temp,bytes); File.Move(temp,_statePath,true); }
                finally { if (File.Exists(temp)) File.Delete(temp); }
                _priorState = bytes;
            }
            StorageError = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        { StorageError = ex.Message; }
    }
}
