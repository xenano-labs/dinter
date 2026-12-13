using System.Windows;

namespace Dinter.Unified;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs args)
    {
        base.OnStartup(args);
        if (args.Args is ["--verify-installer-name"])
        {
            Shutdown(Setup.IsSetup(Environment.ProcessPath!) ? 0 : 1);
            return;
        }
        if (args.Args is ["--verify", var interactive, var html, var folder, .. var examples]
            && examples.Length <= 2)
        {
            Environment.SetEnvironmentVariable("DINTER_LANGUAGE", "es");
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            string? audioExample = examples.FirstOrDefault();
            Shutdown(await Verification.RunAsync(interactive, html, folder, audioExample == "-" ? null : audioExample,
                examples.ElementAtOrDefault(1)));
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
