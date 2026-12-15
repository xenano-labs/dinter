namespace Documentos;

public sealed partial class ReaderSession
{
    // Consent belongs to this open document, never to its saved reading state.
    public bool SoundEnabled { get; internal set; }
    public bool HasSounds { get; } = document.Live?.Bindings?.Values.Any(b => b?.Sound != null) == true;
}

public interface IVolumeTrack : IDisposable
{
    void SetLevel(double level);
}

/// <summary>One playback scope per native view. Only a reader gesture enables sound.</summary>
public sealed class PageSounds : IDisposable
{
    private ReaderSession? owner;
    private Page? page;
    private Func<Block, bool, IDisposable?>? start;
    private readonly Dictionary<string, IDisposable?> active = new(StringComparer.Ordinal);
    private readonly HashSet<string> reached = new();
    private readonly HashSet<string> visible = new();
    private Block[] cues = [];
    private string[] anchors = [];
    private readonly HashSet<IVolumeTrack> retiring = new();

    // Coordinates are relative to the reading viewport. Ignore hidden and unmeasured blocks.
    public void Observe(double height, Func<string,double?> top)
    {
        if (height <= 0 || anchors.Length == 0) return;
        visible.Clear();
        foreach (var id in anchors)
            if (top(id) is double y && y < height * .85)
            {
                reached.Add(id);
                if (y >= -height * .15) visible.Add(id);
            }
        Refresh();
    }

    private async Task Fade(IVolumeTrack track, string? incoming)
    {
        for (int step=0; step<=16; step++)
        {
            if (incoming == null ? !retiring.Contains(track) : active.GetValueOrDefault(incoming) != track) return;
            track.SetLevel(incoming == null ? 1 - step / 16d : step / 16d);
            if (step < 16) await Task.Delay(45);
        }
        if (incoming == null && retiring.Remove(track)) track.Dispose();
    }

    public bool HasVisibleCue => owner != null && page?.Id == owner.PageId && cues.Any(owner.Shown);
    public bool Enabled => owner?.SoundEnabled == true;
    public string Label => UiText.Get(Enabled ? "MuteSounds" : "EnableSounds");
    public string Icon => Enabled ? "🔊" : "🔇";

    public void Attach(ReaderSession session, Page current, Func<Block, bool, IDisposable?> play)
    {
        if (owner != session || !ReferenceEquals(current, page)) Dispose();
        owner = session;
        page = current;
        start = play;
        cues = current.Blocks.Where(b => session.Binding(b)?.Sound != null).ToArray();
        anchors = cues.Select(b => session.Binding(b)!.SoundAt).OfType<string>().Distinct().ToArray();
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
        if (!Enabled) { Stop(); return; }
        // Only the last reached ambient layer plays. Unanchored tracks retain independent playback.
        var ambient = cues.LastOrDefault(b => owner.Binding(b) is { Sound: "loop", SoundAt: { } id }
            && reached.Contains(id) && owner.Shown(b));
        foreach (var block in cues)
        {
            var binding = owner.Binding(block)!;
            var anchor = binding.SoundAt;
            string id = block.Id!;
            bool loop = binding.Sound == "loop";
            bool shown = owner.Shown(block);
            if (!shown || (anchor != null && (!reached.Contains(anchor) || (loop && block != ambient))))
            {
                if (active.Remove(id, out var playing))
                {
                    if (shown && ambient != null && playing is IVolumeTrack track)
                    {
                        retiring.Add(track);
                        _ = Fade(track, null);
                    }
                    else playing?.Dispose();
                }
            }
            else if (!active.ContainsKey(id) && (loop || anchor == null || visible.Contains(anchor)))
            {
                // A finished shot stays registered across layout and scroll events.
                active[id] = start!(block, loop);
                if (loop && active[id] is IVolumeTrack track) _ = Fade(track, id);
            }
        }
    }

    // A failed cue stays silent until the reader retries or leaves the page.
    public bool ReleaseFailedTrack(IDisposable track)
    {
        foreach (var (id, current) in active)
        {
            if (!ReferenceEquals(current, track)) continue;
            active[id] = null;
            track.Dispose();
            return true;
        }
        if (track is IVolumeTrack fading && retiring.Remove(fading)) fading.Dispose();
        return false;
    }

    private void Stop()
    {
        foreach (var playing in active.Values) playing?.Dispose();
        foreach (var playing in retiring) playing.Dispose();
        retiring.Clear();
        active.Clear();
    }

    public void Dispose()
    {
        Stop();
        anchors = [];
        cues = [];
        reached.Clear();
        visible.Clear();
        owner = null;
        page = null;
        start = null;
    }
}
