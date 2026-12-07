using Avalonia;
using Dinter.Portable;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        AppBuilder.Configure<ReaderApp>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
    }
}
