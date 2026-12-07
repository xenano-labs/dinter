using Documentos;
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
    private static readonly string[] Extensions = [Contract.Extension, Contract.LegacyExtension];
    private const string AppName = "Dinter";
    private const string Version = "2.0.0";
    private const string Classes = @"Software\Classes";
    private const string Registered = @"Software\RegisteredApplications";
    private const string ProgramKey = @"Software\Dinter\Release";
    private const string Capabilities = ProgramKey + @"\Capabilities";
    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DinterRelease";
    internal static string InstallDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Programs", "Dinter");
    private static string InstalledFile => Path.Combine(InstallDirectory, ExecutableName);

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, uint flags, nint first, nint second);

    internal static bool IsSetup(string executable)
    {
        string name = Path.GetFileNameWithoutExtension(executable);
        return IsSetupName(name, "Dinter-Windows-x64-Setup") ||
            IsSetupName(name, "Instalar-Dinter");
    }

    private static bool IsSetupName(string name, string prefix) =>
        name.Equals(prefix, StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith(prefix + "-", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith(prefix + " (", StringComparison.OrdinalIgnoreCase);

    internal static bool IsInstalledExecutable(string executable) =>
        string.Equals(Path.GetFullPath(executable), Path.GetFullPath(InstalledFile), StringComparison.OrdinalIgnoreCase);

    internal static Window CreateWindow(string source, Action<string>? launch = null, Func<string, bool>? install = null)
    {
        install ??= Install;
        launch ??= Start;
        var window = new Window
        {
            Title = UiText.Get("InstallDinter2"), Width = 590, SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Background = (Brush)Application.Current.FindResource("Canvas"), FontFamily = new FontFamily("Segoe UI"),
            FontSize = 14, Icon = new BitmapImage(new Uri("pack://application:,,,/VisorDocumentos;component/Assets/Dinter.png"))
        };
        var panel = new StackPanel { Margin = new Thickness(27) };
        panel.Children.Add(new TextBlock { Text = "Dinter 2.0", Style = (Style)Application.Current.FindResource("Heading") });
        var message = new TextBlock
        {
            Text = UiText.Get("InstallSummary"),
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

        AddButton(UiText.Get("Install"), () =>
        {
            try
            {
                bool selected = install(source);
                actions.Children.Clear();
                message.Text = selected
                    ? UiText.Get("Installed")
                    : UiText.Get("InstalledSetDefault");
                if (!selected)
                    AddButton(UiText.Get("SetDefault"), () =>
                        launch("ms-settings:defaultapps?registeredAppUser=" + Uri.EscapeDataString(AppName)), true);
                AddButton(UiText.Get("OpenDinter"), () => { launch(InstalledFile); window.Close(); }, selected);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                message.Text = error is Installer.ViewerInUseException ? error.Message :
                    UiText.Format("InstallError", error.Message);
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
        bool result = Register(Registry.CurrentUser, installed, SystemDefault);
        Notify();
        return result;
    }

    private static string? SystemDefault(string suffix)
    {
        using RegistryKey? merged = Registry.ClassesRoot.OpenSubKey(suffix);
        return merged?.GetValue("") as string;
    }

    private static string PreviousAssociationKey(string suffix) =>
        suffix == Contract.LegacyExtension ? "PreviousProgId" : "PreviousDintProgId";

    internal static bool Register(RegistryKey account, string installed, Func<string, string?> systemDefault)
    {
        using RegistryKey classes = account.CreateSubKey(Classes);
        using RegistryKey program = classes.CreateSubKey(DocumentId);
        program.SetValue("", UiText.Get("DinterFile"));
        using (RegistryKey icon = program.CreateSubKey("DefaultIcon")) icon.SetValue("", $"\"{installed}\",0");
        using (RegistryKey command = program.CreateSubKey(@"shell\open\command")) command.SetValue("", OpenCommand(installed));

        using RegistryKey app = account.CreateSubKey(Capabilities);
        app.SetValue("ApplicationName", "Dinter 2.0");
        app.SetValue("ApplicationDescription", UiText.Get("ViewerDescription"));
        using (RegistryKey fileAssociations = app.CreateSubKey("FileAssociations"))
            foreach (string suffix in Extensions) fileAssociations.SetValue(suffix, DocumentId);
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
        bool canonicalDefault = false;
        foreach (string suffix in Extensions)
        {
            using RegistryKey extension = classes.CreateSubKey(suffix);
            string? existing = extension.GetValue("") as string ?? systemDefault(suffix);
            using (RegistryKey openWith = extension.CreateSubKey("OpenWithProgids"))
                openWith.SetValue(DocumentId, Array.Empty<byte>(), RegistryValueKind.None);
            if (ShouldSetClassDefault(existing) && existing != DocumentId)
            {
                uninstall.SetValue(PreviousAssociationKey(suffix), extension.GetValue("") as string ?? "");
                extension.SetValue("", DocumentId);
            }

            if (suffix == Contract.Extension)
            {
                using RegistryKey? choice = account.OpenSubKey(
                    $@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\{suffix}\UserChoice");
                string? selected = choice?.GetValue("ProgId") as string;
                canonicalDefault = string.IsNullOrEmpty(selected) ? ShouldSetClassDefault(existing) : selected == DocumentId;
            }
        }
        return canonicalDefault;
    }

    private static void Start(string target) => Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
    private static void Notify() => SHChangeNotify(0x08000000, 0, 0, 0);

    internal static void ConfirmUninstall()
    {
        if (MessageBox.Show(UiText.Get("UninstallDinter"), "Dinter 2.0",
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
            MessageBox.Show(UiText.Format("UninstallError", error.Message), "Dinter 2.0");
        }
    }

    internal static void Unregister(RegistryKey account)
    {
        using RegistryKey? uninstall = account.OpenSubKey(UninstallKey);
        foreach (string suffix in Extensions)
        {
            string? previous = uninstall?.GetValue(PreviousAssociationKey(suffix)) as string;
            using RegistryKey? extension = account.OpenSubKey($@"{Classes}\{suffix}", true);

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
