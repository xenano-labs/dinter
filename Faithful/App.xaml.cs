using System.IO;
using System.Windows;

namespace Dinter.Faithful;

public partial class App : Application
{
    internal const string DefaultDocument = "Documento.dinter";
    internal const string StartupResource = "Dinter.Startup.dinter";

    protected override void OnStartup(StartupEventArgs args)
    {
        base.OnStartup(args);
        if (args.Args is ["--verify", var path, var folder])
        {
            Shutdown(Verification.Run(path, folder));
            return;
        }
        var window = new ReaderWindow();
        MainWindow = window;
        window.Show();
        OpenInitialDocument(window, args.Args);
    }

    internal static bool OpenInitialDocument(ReaderWindow window, string[] arguments)
    {
        if (arguments is [var input]) return window.OpenDocument(input);
        if (typeof(App).Assembly.GetManifestResourceStream(StartupResource) is { } embedded)
            return window.OpenPackage(DefaultDocument, () => new FixedPackage(embedded));
        string adjacent = Path.Combine(AppContext.BaseDirectory, DefaultDocument);
        return File.Exists(adjacent) && window.OpenDocument(adjacent);
    }
}
