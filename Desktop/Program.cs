using Avalonia;
using Avalonia.Controls;
using Avalonia.WebView.Desktop;
using Dinter.Desktop;
using Dinter.Portable;
using Documentos;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        AppBuilder.Configure<DesktopReaderApp>().UsePlatformDetect().UseDesktopWebView().StartWithClassicDesktopLifetime(args);
    }
}

public sealed class DesktopReaderApp : ReaderApp
{
    protected override IAuthoringKeyStore CreateAuthoringKeyStore() => new DesktopAuthoringKeys();

    protected override ReaderView CreateReaderView()
    {
        ReaderView? reader = null;
        reader = new ReaderView(soundPlayer: (wav, loop) => PageRecording.Play(wav, loop, reader!.ReportAudioFailure),
            protectNotes:DesktopAuthoringKeys.Notes(),playYouTube: (video, title) =>
            TopLevel.GetTopLevel(reader) is Window window
                ? YouTubeWindow.OpenAsync(window, video, title)
                : Task.FromResult(false));
        return reader;
    }
}
