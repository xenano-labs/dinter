using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Documentos;

public sealed partial class ReaderSession
{
    partial void SelectionChanged()
    {
        if (_remember) SaveProgress();
    }

    partial void NoteChanged(Block block)
    {
        if (IsNote(block)) _notesChanged = true;
    }

    private string? _fingerprint, _statePath;
    private bool _remember;
    public double Offset { get; private set; }
    public double Zoom { get; private set; }=1;
    public int ReadingColors {get; private set;}
    public static string[] ColorOptions=>[UiText.Get("ReaderOriginal"),UiText.Get("ReaderDark"),UiText.Get("ReaderContrast")];
    public void SetReadingColors(int mode)
    {
        ReadingColors=Math.Clamp(mode,0,2);
        SaveProgress();
    }
    private Dictionary<Block, string>? _inheritedInk;
    private Dictionary<Block, string>? _designInk;

    // Designers clone blocks for hit testing. Keep only the current canvas indexed.
    public void IndexDesignPage(Page page) =>
        _designInk = DocumentPresentation.InheritedInk(document with { Pages = [page] });

    public BlockStyle? ReadingStyle(Block block)
    {
        _inheritedInk ??= DocumentPresentation.InheritedInk(document);
        var source = block.Id == null ? block : _blocks.GetValueOrDefault(block.Id) ?? block;
        var style = DocumentPresentation.BlockStyle(document, block, _designInk?.GetValueOrDefault(block) ?? _inheritedInk.GetValueOrDefault(source));
        if(ReadingColors==0) return style;
        if(block.Type!="text")
            return style==null ? null : style with {Background="#FFFFFF",Foreground="#101010",TableHeaderBackground="#EFEFEF"};
        return (style ?? new()) with {Foreground=ReadingColors==1?"#FFFFFF":"#000000",
            Background=ReadingColors==1?"#112020":"#FFFFFF",
            Padding=style?.Padding ?? [10,8,10,8],FontSize=Math.Max(16,style?.FontSize ?? 16)};
    }
    public BlockStyle? ReadingPageStyle(Page page)
    {
        var style=DocumentPresentation.PageStyle(document,page);
        return ReadingColors==0 ? style : (style ?? new()) with {Foreground="#000000",Background="#FFFFFF"};
    }
    public bool CanProtect => _protect!=null && _blocks.Values.Any(IsNote);
    public bool RememberNotes { get; private set; }
    private Func<byte[],byte[],bool,byte[]>? _protect;
    private byte[]? _protectedNotes;
    private bool _notesChanged;
    private static bool IsNote(Block block) => block.Type=="input" && block.InputKind is "text" or "multiline";
    private byte[] Protect(byte[] bytes,bool encrypt)
    {
        try { return _protect!(bytes,Convert.FromHexString(_fingerprint!),encrypt); }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        { throw new InvalidDataException(UiText.Get("LiveSecretFail"),ex); }
    }
    public void KeepNotes(bool enabled)
    {
        RememberNotes=enabled && CanProtect && !Paused;
        _notesChanged=RememberNotes;
        if(!RememberNotes) _protectedNotes=null;
        SaveProgress();
        if(StorageError!=null && enabled && _notesChanged) RememberNotes=false;
    }
    public void SetZoom(double zoom)
    {
        if (!double.IsFinite(zoom)) return;
        Zoom=Math.Clamp(zoom,0.75,2);
        SaveProgress();
    }
    public void ScrollPosition(double value)
    {
        if (_statePath==null || !double.IsFinite(value)) return;
        Offset=Math.Clamp(Math.Round(value),0,10000000);
    }
    public void ForgetAll()
    {
        if (_statePath==null) return;
        try
        {
            lock(ReadingLock)
            {
                string directory=Path.GetDirectoryName(_statePath)!;
                if (Directory.Exists(directory)) foreach (var path in Directory.EnumerateFiles(directory))
                {
                    if(Path.GetExtension(path) is not (".json" or ".paused")) continue;
                    var name=Path.GetFileNameWithoutExtension(path);
                    if (name.Length==64 && name.All(char.IsAsciiHexDigit)) File.Delete(path);
                }
                Forget();
            }
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { StorageError=ex.Message; }
    }
    private byte[]? _priorState;
    private static readonly object ReadingLock = new();
    public bool RememberAnswers => _remember;
    public string? StorageError { get; private set; }
    public bool HasMemory => _fingerprint != null;
    public bool Paused {get; private set;}
    public void Pause(bool pause)
    {
        if(_statePath==null || Paused==pause) return;
        try
        {
            lock(ReadingLock)
            {
                string flag=Path.ChangeExtension(_statePath,".paused");
                if(pause)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(flag)!);
                    File.WriteAllBytes(flag,[]);
                    Paused=true;
                    _remember=RememberNotes=false;
                    _protectedNotes=null;
                    File.Delete(_statePath);
                }
                else
                {
                    File.Delete(flag);
                    Paused=false;
                }
                _priorState=null;
                StorageError=null;
                if(!Paused) SaveProgress();
            }
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { StorageError=ex.Message; }
    }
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
        Dictionary<int,int>? Tabs = null,Dictionary<string,int[]>? SelectedRows = null, double Offset=0, double Zoom=1,byte[]? Notes=null,int Colors=0,string[]? Visits=null);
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
    public void AttachMemory(IReadOnlyDictionary<string,byte[]> assets,string? directory = null,Func<byte[],byte[],bool,byte[]>? protect=null)
    {
        if (document.Version != Contract.LiveVersion) return;
        _protect=protect;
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
            if (File.Exists(Path.ChangeExtension(_statePath,".paused"))) { Paused=true; return; }
            if (!File.Exists(_statePath)) return;
            Contract.Need(new FileInfo(_statePath).Length<=262144,UiText.Get("LiveTooMany"));
            _priorState = File.ReadAllBytes(_statePath);
            var state = JsonSerializer.Deserialize<State>(_priorState);
            if (state == null) return;
            PageId = ValidateMark(state.Mark);
            ScrollPosition(state.Offset);
            Zoom=Math.Clamp(state.Zoom,0.75,2);
            ReadingColors=Math.Clamp(state.Colors,0,2);
            _protectedNotes=state.Notes;
            if (CanProtect && _protectedNotes!=null)
            {
                byte[] plain=Protect(_protectedNotes,false);
                try
                {
                    foreach (var (id,value) in JsonSerializer.Deserialize<Dictionary<string,string>>(plain) ?? [])
                        if (_blocks.TryGetValue(id,out var note) && IsNote(note) && value!=null) SetInput(note,value);
                    RememberNotes=true;
                    _notesChanged=false;
                }
                finally { CryptographicOperations.ZeroMemory(plain); }
            }
            foreach (var (position,index) in state.Tabs ?? [])
                if ((uint)position < _tabBlocks.Length && (uint)index < _tabBlocks[position].Blocks!.Length)
                    _tabs[position] = index;
            _remember = state.Inputs != null;
            if (!_remember) return;
            if (state.Visits is { } visits)
            {
                _visited.UnionWith(document.Pages.Select(p => p.Id).Intersect(visits, StringComparer.Ordinal));
                _engine?.Invalidate("@visited");
            }
            foreach (var (id,indices) in state.SelectedRows ?? [])
                if (indices != null && _blocks.TryGetValue(id,out var table) && table.Type=="table" && table.Compare)
                    _selection[id] = indices.Where(i => (uint)i < document.Datasets[table.Dataset!].Rows.Length).ToHashSet();
            foreach (var (id,value) in state.Inputs!)
                if (_blocks.TryGetValue(id,out var b) && value != null && ValidMemory(b,value) &&
                    (b.InputKind != "range" || decimal.TryParse(value,System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,out var number) &&
                    (double)number >= b.Minimum && (double)number <= b.Maximum)) SetInput(b,value);
            foreach (var (id,index) in state.Choices ?? [])
                if (_blocks.TryGetValue(id,out var b) && b.Type == "selector" && (uint)index < Options(b).Length) Choose(b,index);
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
    partial void OnVisit(bool moved)
    {
        if (moved) Offset=0;
        SaveProgress();
    }
    public void Remember(bool enabled)
    {
        _remember = enabled && !Paused;
        SaveProgress();
    }
    public void Forget()
    {
        if (_statePath == null) return;
        try
        {
            lock (ReadingLock)
            {
                File.Delete(_statePath);
                _visited.Clear();
                _engine?.Invalidate("@visited");
                File.Delete(Path.ChangeExtension(_statePath,".paused"));
                _priorState=null;
                RememberNotes=false;
                _protectedNotes=null;
                _remember=false;
                Paused=true;
                StorageError=null;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { StorageError = ex.Message; }
    }
    public void SaveProgress()
    {
        if (_statePath == null || PageId == null || Paused) return;
        string temp = _statePath+"."+Guid.NewGuid().ToString("N");
        try
        {
            if (RememberNotes && _notesChanged)
            {
                byte[] plain=JsonSerializer.SerializeToUtf8Bytes(_inputs.Where(p=>IsNote(_blocks[p.Key])).ToDictionary());
                try { _protectedNotes=Protect(plain,true); _notesChanged=false; }
                finally { CryptographicOperations.ZeroMemory(plain); }
            }
            var state = new State(new(1,_fingerprint!,PageId),
                _remember ? _inputs.Where(p=>ValidMemory(_blocks[p.Key],p.Value)).ToDictionary() : null,
                _remember ? _choices : null,_tabs,
                _remember ? _selection.ToDictionary(pair=>pair.Key,pair=>pair.Value.Order().ToArray()) : null,Offset,Zoom,_protectedNotes,ReadingColors,
                _remember && document.Live != null ? _visited.Order(StringComparer.Ordinal).ToArray() : null);
            var bytes = JsonSerializer.SerializeToUtf8Bytes(state);
            Contract.Need(bytes.Length <= 262144,"Demasiadas respuestas para guardar.");
            Directory.CreateDirectory(Path.GetDirectoryName(_statePath)!);
            lock (ReadingLock)
            {
                if (_priorState != null && bytes.AsSpan().SequenceEqual(_priorState)) return;
                using var lease=new FileStream(_statePath+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,
                    FileShare.None,1,FileOptions.DeleteOnClose);
                Contract.Need(!File.Exists(Path.ChangeExtension(_statePath,".paused")),UiText.Get("LiveConflict"));
                if (_priorState==null)
                {
                    // Bound automated history without evicting other documents' answers.
                    var records=new DirectoryInfo(Path.GetDirectoryName(_statePath)!).EnumerateFiles("*.json")
                        .Where(f=>f.Name.Length==69 && f.Name[..64].All(char.IsAsciiHexDigit));
                    Contract.Need(!records.Skip(511).Any(),UiText.Get("HistoryLimit"));
                }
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
