using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Controls;

namespace Documentos.Viewer;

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
