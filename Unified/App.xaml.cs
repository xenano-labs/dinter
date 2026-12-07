using System.Windows;

namespace Dinter.Unified;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs args)
    {
        base.OnStartup(args);
        if (args.Args is ["--verify", var interactive, var fixedLayout, var html, var folder, .. var examples]
            && examples.Length <= 1)
        {
            Environment.SetEnvironmentVariable("DINTER_LANGUAGE", "es");
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Shutdown(await Verification.RunAsync(interactive, fixedLayout, html, folder, examples.FirstOrDefault()));
            return;
        }
        if (args.Args is ["--desinstalar"] && Setup.IsInstalledExecutable(Environment.ProcessPath!))
        {
            Setup.ConfirmUninstall();
            Shutdown();
            return;
        }
        string? executable = Environment.ProcessPath;
        if (executable is not null && (args.Args is ["--instalar"] ||
            args.Args.Length == 0 && Setup.IsSetup(executable)))
        {
            MainWindow = Setup.CreateWindow(executable);
            MainWindow.Show();
            return;
        }
        var router = new DocumentRouter();
        await router.StartAsync(args.Args);
    }
}
