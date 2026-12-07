using Avalonia.iOS;
using AVFoundation;
using Dinter.Portable;
using Foundation;
using UIKit;

namespace Dinter.Mobile;

internal static class Program
{
    private static void Main(string[] args)
    {
        if (NSBundle.MainBundle.PreferredLocalizations.FirstOrDefault() is { } language)
            System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo(language);
        UIApplication.Main(args, null, typeof(AppDelegate));
    }
}

[Register(nameof(AppDelegate))]
public sealed class AppDelegate : AvaloniaAppDelegate<IosReaderApp>
{
}

public sealed class IosReaderApp : ReaderApp
{
    protected override ReaderView CreateReaderView() => new(PlayAudio);

    private static IDisposable? PlayAudio(byte[] content)
    {
        using var recording = NSData.FromArray(content);
        var player = AVAudioPlayer.FromData(recording, out _);
        if (player is null) return null;
        if (player.Play()) return player;
        player.Dispose();
        return null;
    }
}
