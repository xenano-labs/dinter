using Avalonia.iOS;
using Dinter.Portable;
using Foundation;
using UIKit;

namespace Dinter.Mobile;

internal static class Program
{
    private static void Main(string[] args) => UIApplication.Main(args, null, typeof(AppDelegate));
}

[Register(nameof(AppDelegate))]
public sealed class AppDelegate : AvaloniaAppDelegate<ReaderApp>
{
}
