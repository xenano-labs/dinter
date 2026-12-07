using System.IO;
using System.Windows;

namespace Documentos.Viewer;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs args)
    {
        base.OnStartup(args);
        if (args.Args is ["--verify", var first, var second, var output, .. var examples] && examples.Length <= 2)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Shutdown(await Verification.RunAsync(first, second, output, examples.ElementAtOrDefault(0), examples.ElementAtOrDefault(1)));
            return;
        }

        if (args.Args is ["--desinstalar"])
        {
            Installer.ConfirmUninstall();
            Shutdown();
            return;
        }

        string? executable = Environment.ProcessPath;
        if (args.Args.Length == 0 && executable is not null &&
            Path.GetFileName(executable).Equals(Installer.SetupName, StringComparison.OrdinalIgnoreCase))
        {
            MainWindow = Installer.SetupWindow(executable);
            MainWindow.Show();
            return;
        }

        var window = new MainWindow();
        MainWindow = window;
        window.Show();
        if (args.Args.Length == 1) await window.OpenDocumentAsync(args.Args[0]);
    }
}
