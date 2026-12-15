using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Controls;

namespace Documentos.Viewer;

// MediaPlayer supports independent overlapping tracks, unlike SoundPlayer.
internal sealed class PageRecording : IVolumeTrack
{
    private readonly System.Windows.Media.MediaPlayer player = new();
    private readonly string path = Path.Combine(Path.GetTempPath(), $"Dinter-{Guid.NewGuid():N}.wav");
    private bool closed;

    public static IDisposable? Play(byte[] bytes, bool loop, Action failed)
    {
        var track = new PageRecording();
        try
        {
            File.WriteAllBytes(track.path, bytes);
            track.player.MediaEnded += (_, _) =>
            {
                if (track.closed) return;
                if (!loop) { track.Dispose(); return; }
                track.player.Position = TimeSpan.Zero;
                track.player.Play();
            };
            track.player.MediaFailed += (_, _) =>
            {
                if (track.closed) return;
                track.Dispose();
                failed();
            };
            if (loop) track.player.Volume = 0;
            track.player.Open(new Uri(track.path));
            track.player.Play();
            return track;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            track.Dispose();
            failed();
            return null;
        }
    }

    public void SetLevel(double level) { if (!closed) player.Volume = .5 * level; }

    public void Dispose()
    {
        if (closed) return;
        closed = true;
        player.Close();
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}

internal sealed class DocumentAudio : StackPanel
{
    internal DocumentAudio(Block block, byte[] bytes)
    {
        Children.Add(new TextBlock { Text = block.Title, FontWeight = FontWeights.SemiBold, FontSize = 18,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        var buttons = new WrapPanel();
        var play = new Button { Content = UiText.Get("PlayAudio"), Margin = new Thickness(0, 0, 7, 0) };
        var stop = new Button { Content = UiText.Get("StopAudio"), IsEnabled = false };
        buttons.Children.Add(play);
        buttons.Children.Add(stop);
        Children.Add(buttons);
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 0) };
        Children.Add(status);
        Children.Add(new TextBlock { Text = block.Text, TextWrapping = TextWrapping.Wrap });

        SoundPlayer? player = null;
        void Release()
        {
            player?.Stop();
            player?.Dispose();
            player = null;
            stop.IsEnabled = false;
        }
        play.Click += (_, _) =>
        {
            try
            {
                player ??= new SoundPlayer(new MemoryStream(bytes, writable: false));
                player.Play();
                stop.IsEnabled = true;
                status.Text = "";
            }
            catch (Exception error) when (error is IOException or InvalidOperationException or TimeoutException)
            {
                Release();
                status.Text = UiText.Get("AudioPlaybackFailed");
            }
        };
        stop.Click += (_, _) => Release();
        Unloaded += (_, _) => Release();
    }
}
