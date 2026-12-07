using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Documentos.Viewer;
using Microsoft.Win32;

namespace Dinter.Unified;

internal static class Setup
{
    internal const string ExecutableName = "Dinter.exe";
    internal const string BetaId = "DocumentosInteractivos.Documento.1";
    internal const string DocumentId = "Dinter.Documento.2";
    private const string Extension = ".dinter";
    private const string AppName = "Dinter";
    private const string Version = "2.0.0";
    private const string Classes = @"Software\Classes";
    private const string Registered = @"Software\RegisteredApplications";
    private const string ProgramKey = @"Software\Dinter\Release";
    private const string Capabilities = ProgramKey + @"\Capabilities";
    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DinterRelease";
    private const string UserChoice = @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.dinter\UserChoice";
    internal static string InstallDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Programs", "Dinter");
    private static string InstalledFile => Path.Combine(InstallDirectory, ExecutableName);

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, uint flags, nint first, nint second);

    internal static bool IsSetup(string executable)
    {
        string name = Path.GetFileNameWithoutExtension(executable);
        const string prefix = "Instalar-Dinter";
        return name.Equals(prefix, StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith(prefix + "-", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith(prefix + " (", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsInstalledExecutable(string executable) =>
        string.Equals(Path.GetFullPath(executable), Path.GetFullPath(InstalledFile), StringComparison.OrdinalIgnoreCase);

    internal static Window CreateWindow(string source, Action<string>? launch = null, Func<string, bool>? install = null)
    {
        install ??= Install;
        launch ??= Start;
        var window = new Window
        {
            Title = "Instalar Dinter 2.0", Width = 590, SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Background = (Brush)Application.Current.FindResource("Canvas"), FontFamily = new FontFamily("Segoe UI"),
            FontSize = 14, Icon = new BitmapImage(new Uri("pack://application:,,,/VisorDocumentos;component/Assets/Dinter.png"))
        };
        var panel = new StackPanel { Margin = new Thickness(27) };
        panel.Children.Add(new TextBlock { Text = "Dinter 2.0", Style = (Style)Application.Current.FindResource("Heading") });
        var message = new TextBlock
        {
            Text = "Instala el visor para abrir documentos interactivos y de maquetación fija desde Windows.",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 18)
        };
        panel.Children.Add(message);
        var actions = new WrapPanel();
        panel.Children.Add(actions);
        Button AddButton(string label, Action click, bool primary = false)
        {
            var button = new Button { Content = label, Margin = new Thickness(0, 0, 9, 0), IsDefault = primary };
            if (primary) button.Style = (Style)Application.Current.FindResource("Primary");
            button.Click += (_, _) => click();
            actions.Children.Add(button);
            return button;
        }

        AddButton("Instalar", () =>
        {
            try
            {
                bool selected = install(source);
                actions.Children.Clear();
                message.Text = selected
                    ? "Dinter 2.0 está instalado. Puedes abrir tus archivos .dinter desde el Explorador."
                    : "Dinter 2.0 está instalado. Para abrir tus .dinter con doble clic, selecciónalo como aplicación predeterminada.";
                if (!selected)
                    AddButton("Elegir aplicación predeterminada", () =>
                        launch("ms-settings:defaultapps?registeredAppUser=" + Uri.EscapeDataString(AppName)), true);
                AddButton("Abrir Dinter", () => { launch(InstalledFile); window.Close(); }, selected);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                message.Text = error is Installer.ViewerInUseException ? error.Message :
                    $"Windows no pudo completar la instalación. {error.Message}";
            }
        }, true);
        window.Content = new Border { Background = window.Background, Child = panel };
        return window;
    }

    internal static string OpenCommand(string path) => Installer.OpenCommand(path);

    internal static bool ShouldSetClassDefault(string? existing) =>
        string.IsNullOrEmpty(existing) || existing == BetaId || existing == DocumentId;

    private static bool Install(string installer)
    {
        string installed = Installer.CopyViewer(installer, InstallDirectory, ExecutableName);
        using RegistryKey? merged = Registry.ClassesRoot.OpenSubKey(Extension);
        bool result = Register(Registry.CurrentUser, installed, merged?.GetValue("") as string);
        Notify();
        return result;
    }

    internal static bool Register(RegistryKey account, string installed, string? systemDefault)
    {
        using RegistryKey classes = account.CreateSubKey(Classes);
        using RegistryKey program = classes.CreateSubKey(DocumentId);
        program.SetValue("", "Documento Dinter");
        using (RegistryKey icon = program.CreateSubKey("DefaultIcon")) icon.SetValue("", $"\"{installed}\",0");
        using (RegistryKey command = program.CreateSubKey(@"shell\open\command")) command.SetValue("", OpenCommand(installed));

        using RegistryKey extension = classes.CreateSubKey(Extension);
        string? existing = extension.GetValue("") as string ?? systemDefault;
        using (RegistryKey openWith = extension.CreateSubKey("OpenWithProgids"))
            openWith.SetValue(DocumentId, Array.Empty<byte>(), RegistryValueKind.None);

        using RegistryKey app = account.CreateSubKey(Capabilities);
        app.SetValue("ApplicationName", "Dinter 2.0");
        app.SetValue("ApplicationDescription", "Visor de documentos interactivos y de maquetación fija.");
        using (RegistryKey fileAssociations = app.CreateSubKey("FileAssociations"))
            fileAssociations.SetValue(Extension, DocumentId);
        using (RegistryKey registered = account.CreateSubKey(Registered))
            registered.SetValue(AppName, Capabilities);

        using RegistryKey uninstall = account.CreateSubKey(UninstallKey);
        uninstall.SetValue("DisplayName", "Dinter 2.0");
        uninstall.SetValue("DisplayVersion", Version);
        uninstall.SetValue("DisplayIcon", installed);
        uninstall.SetValue("InstallLocation", Path.GetDirectoryName(installed)!);
        uninstall.SetValue("UninstallString", $"\"{installed}\" --desinstalar");
        uninstall.SetValue("NoModify", 1);
        uninstall.SetValue("NoRepair", 1);
        if (ShouldSetClassDefault(existing) && existing != DocumentId)
        {
            uninstall.SetValue("PreviousProgId", extension.GetValue("") as string ?? "");
            extension.SetValue("", DocumentId);
        }

        using RegistryKey? choice = account.OpenSubKey(UserChoice);
        string? selected = choice?.GetValue("ProgId") as string;
        return string.IsNullOrEmpty(selected) ? ShouldSetClassDefault(existing) : selected == DocumentId;
    }

    private static void Start(string target) => Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
    private static void Notify() => SHChangeNotify(0x08000000, 0, 0, 0);

    internal static void ConfirmUninstall()
    {
        if (MessageBox.Show("¿Quieres quitar Dinter 2.0 de tu cuenta de Windows?", "Dinter 2.0",
            MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            Unregister(Registry.CurrentUser);
            Notify();
            DeleteAfterExit();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or
            System.Security.SecurityException or System.ComponentModel.Win32Exception)
        {
            MessageBox.Show($"Windows no pudo quitar Dinter. {error.Message}", "Dinter 2.0");
        }
    }

    internal static void Unregister(RegistryKey account)
    {
        using RegistryKey? uninstall = account.OpenSubKey(UninstallKey);
        string? previous = uninstall?.GetValue("PreviousProgId") as string;
        using (RegistryKey? extension = account.OpenSubKey($@"{Classes}\{Extension}", true))
        {
            if (extension?.GetValue("") as string == DocumentId)
            {
                using RegistryKey? prior = string.IsNullOrEmpty(previous) ? null : account.OpenSubKey($@"{Classes}\{previous}");
                if (prior is null) extension.DeleteValue("", false);
                else extension.SetValue("", previous!);
            }
            using RegistryKey? openWith = extension?.OpenSubKey("OpenWithProgids", true);
            openWith?.DeleteValue(DocumentId, false);
        }
        using (RegistryKey? registered = account.OpenSubKey(Registered, true))
            if (registered?.GetValue(AppName) as string == Capabilities) registered.DeleteValue(AppName, false);
        account.DeleteSubKeyTree($@"{Classes}\{DocumentId}", false);
        account.DeleteSubKeyTree(ProgramKey, false);
        uninstall?.Close();
        account.DeleteSubKeyTree(UninstallKey, false);
    }

    private static void DeleteAfterExit()
    {
        string file = InstalledFile.Replace("'", "''");
        string directory = InstallDirectory.Replace("'", "''");
        string script = $"""
            Wait-Process -Id {Environment.ProcessId} -Timeout 45 -ErrorAction SilentlyContinue
            Remove-Item -LiteralPath '{file}' -ErrorAction Stop
            [IO.Directory]::Delete('{directory}', $false)
            """;
        string host = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
        var start = new ProcessStartInfo(host)
        {
            UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden
        };
        foreach (string value in new[] { "-NoProfile", "-NonInteractive", "-EncodedCommand",
            Convert.ToBase64String(Encoding.Unicode.GetBytes(script)) }) start.ArgumentList.Add(value);
        using Process? process = Process.Start(start);
    }
}
