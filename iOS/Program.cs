using Avalonia.iOS;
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
public sealed class AppDelegate : AvaloniaAppDelegate<ReaderApp>
{
}
