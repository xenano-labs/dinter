namespace Documentos;

public sealed partial class ReaderSession
{
    // Consent belongs to this open document, never to its saved reading state.
    public bool SoundEnabled { get; internal set; }
    public bool HasSounds { get; } = document.Live?.Bindings?.Values.Any(b => b?.Sound != null) == true;
}

/// <summary>One playback scope per native view. Only a reader gesture enables sound.</summary>
public sealed class PageSounds : IDisposable
{
    private ReaderSession? owner;
    private Page? page;
    private Func<Block, bool, IDisposable?>? start;
    private readonly Dictionary<string, IDisposable?> active = new(StringComparer.Ordinal);
    public bool Enabled => owner?.SoundEnabled == true;
    public string Label => UiText.Get(Enabled ? "MuteSounds" : "EnableSounds");
    public string Icon => Enabled ? "🔊" : "🔇";

    public void Attach(ReaderSession session, Page current, Func<Block, bool, IDisposable?> play)
    {
        if (owner != session || !ReferenceEquals(current, page)) Dispose();
        owner = session;
        page = current;
        start = play;
    }

    public void Toggle()
    {
        if (owner == null) return;
        owner.SoundEnabled = !owner.SoundEnabled;
        Refresh();
    }

    public void Refresh()
    {
        if (owner == null || page == null || !owner.HasSounds) return;
        foreach (var block in page.Blocks)
        {
            if (owner.Binding(block)?.Sound is not { } mode) continue;
            string id = block.Id!;
            if (!Enabled || !owner.Shown(block))
            {
                if (active.Remove(id, out var playing)) playing?.Dispose();
            }
            else if (!active.ContainsKey(id))
            {
                // Keep the edge even after completion or playback failure. Repaints must be silent.
                active[id] = start!(block, mode == "loop");
            }
        }
    }

    public void Dispose()
    {
        foreach (var playing in active.Values) playing?.Dispose();
        active.Clear();
        owner = null;
        page = null;
        start = null;
    }
}
