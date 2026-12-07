using Avalonia;
using Avalonia.Controls;
using Avalonia.WebView.Desktop;
using Dinter.Desktop;
using Dinter.Portable;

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
    protected override ReaderView CreateReaderView()
    {
        ReaderView? reader = null;
        reader = new ReaderView(playYouTube: (video, title) =>
            TopLevel.GetTopLevel(reader) is Window window
                ? YouTubeWindow.OpenAsync(window, video, title)
                : Task.FromResult(false));
        return reader;
    }
}
