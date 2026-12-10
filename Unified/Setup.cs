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
    private const string Classes = @"Software\Classes";
    private const string Registered = @"Software\RegisteredApplications";
    private const string ProgramKey = @"Software\Dinter\Release";
    private const string Capabilities = ProgramKey + @"\Capabilities";
    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DinterRelease";
    private const string ShortcutValue = "DesktopShortcut";
    private const string ShortcutTargetValue = "DesktopShortcutTarget";
    private static string DefaultDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Programs", "Dinter");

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

    internal static string? ReadInstalledExecutable(RegistryKey account)
    {
        using RegistryKey? registration = account.OpenSubKey(UninstallKey);
        return registration?.GetValue("InstallLocation") is string directory && Path.IsPathFullyQualified(directory)
            ? Path.Combine(directory, ExecutableName)
            : null;
    }

    internal static bool IsInstalledExecutable(string executable) =>
        ReadInstalledExecutable(Registry.CurrentUser) is { } installed && SamePath(executable, installed);

    private static bool SamePath(string first, string second) =>
        string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), StringComparison.OrdinalIgnoreCase);

    internal sealed record Installation(string Executable, bool IsDefault, string? ShortcutError = null);

    internal static Window CreateWindow(string source, Action<string>? launch = null,
        Func<string, string, bool, Installation>? install = null, Func<Window, string, string?>? chooseFolder = null,
        string? initialDirectory = null, bool? initialShortcut = null)
    {
        install ??= Install;
        launch ??= Start;
        chooseFolder ??= ChooseFolder;
        initialDirectory ??= Path.GetDirectoryName(ReadInstalledExecutable(Registry.CurrentUser)) ?? DefaultDirectory;
        initialShortcut ??= ReadShortcut(Registry.CurrentUser) is { } shortcut && File.Exists(shortcut.Path);
        var window = new Window
        {
            Title = UiText.Format("InstallDinterVersion", DinterProduct.DisplayName), Width = 590, SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Background = (Brush)Application.Current.FindResource("Canvas"), FontFamily = new FontFamily("Segoe UI"),
            FontSize = 14, Icon = new BitmapImage(new Uri("pack://application:,,,/VisorDocumentos;component/Assets/Dinter.png"))
        };
        var panel = new StackPanel { Margin = new Thickness(27) };
        panel.Children.Add(new TextBlock { Text = DinterProduct.DisplayName, Style = (Style)Application.Current.FindResource("Heading") });
        var message = new TextBlock
        {
            Text = UiText.Get("InstallSummary"),
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 18)
        };
        panel.Children.Add(message);
        var options = new StackPanel { Margin = new Thickness(0, 0, 0, 18) };
        var folder = new TextBox { Text = initialDirectory, ToolTip = initialDirectory, IsReadOnly = true, Margin = new Thickness(0, 0, 8, 0),
            VerticalContentAlignment = VerticalAlignment.Center };
        var folderLabel = new Label { Content = UiText.Get("InstallLocationLabel"), Target = folder,
            Padding = new Thickness(0, 0, 0, 4) };
        options.Children.Add(folderLabel);
        var location = new DockPanel();
        var browse = new Button { Content = UiText.Get("ChooseInstallFolder") };
        browse.Click += (_, _) =>
        {
            if (chooseFolder(window, folder.Text) is not { } selectedDirectory) return;
            folder.Text = selectedDirectory;
            folder.ToolTip = selectedDirectory;
        };
        DockPanel.SetDock(browse, Dock.Right);
        location.Children.Add(browse);
        location.Children.Add(folder);
        options.Children.Add(location);
        var desktop = new CheckBox { Content = UiText.Get("DesktopShortcut"), IsChecked = initialShortcut,
            Margin = new Thickness(0, 12, 0, 0) };
        options.Children.Add(desktop);
        panel.Children.Add(options);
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
                Installation result = install(source, folder.Text, desktop.IsChecked == true);
                bool selected = result.IsDefault;
                options.Visibility = Visibility.Collapsed;
                actions.Children.Clear();
                message.Text = selected
                    ? UiText.Get("Installed")
                    : UiText.Get("InstalledSetDefault");
                if (result.ShortcutError is { } warning)
                    message.Text += Environment.NewLine + UiText.Format("DesktopShortcutError", warning);
                if (!selected)
                    AddButton(UiText.Get("SetDefault"), () =>
                        launch("ms-settings:defaultapps?registeredAppUser=" + Uri.EscapeDataString(AppName)), true);
                AddButton(UiText.Get("OpenDinter"), () => { launch(result.Executable); window.Close(); }, selected);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException)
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

    private static string? ChooseFolder(Window owner, string current)
    {
        var dialog = new OpenFolderDialog { Title = UiText.Get("InstallLocationLabel") };
        if (Directory.Exists(current)) dialog.InitialDirectory = current;
        else if (Path.GetDirectoryName(current) is { } parent && Directory.Exists(parent))
            dialog.InitialDirectory = parent;
        return dialog.ShowDialog(owner) == true ? dialog.FolderName : null;
    }

    private static Installation Install(string installer, string directory, bool createShortcut)
    {
        var result = InstallForUser(Registry.CurrentUser, installer, directory,
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), createShortcut, SystemDefault);
        Notify();
        return result;
    }

    internal static Installation InstallForUser(RegistryKey account, string installer, string directory,
        string desktop, bool createShortcut, Func<string, string?> systemDefault)
    {
        directory = Path.GetFullPath(directory);
        string target = Path.Combine(directory, ExecutableName);
        string? previous = ReadInstalledExecutable(account);
        var previousShortcut = ReadShortcut(account);
        bool updating = previous is not null && SamePath(target, previous);
        if (!updating && File.Exists(target))
            throw new IOException(UiText.Get("InstallDestinationOccupied"));

        string installed = Installer.CopyViewer(installer, directory, ExecutableName, overwrite: updating);
        bool isDefault = Register(account, installed, systemDefault);
        try
        {
            if (createShortcut)
            {
                if (string.IsNullOrEmpty(desktop)) throw new IOException(UiText.Get("DesktopUnavailable"));
                string link = Path.Combine(desktop, "Dinter.lnk");
                bool replace = previousShortcut is { } old && SamePath(link, old.Path) && PointsTo(link, old.Target);
                SaveShortcut(link, installed, replace);
                using RegistryKey uninstall = account.OpenSubKey(UninstallKey, writable: true)!;
                uninstall.SetValue(ShortcutValue, link);
                uninstall.SetValue(ShortcutTargetValue, installed);
                if (previousShortcut is { } previousLink && !SamePath(link, previousLink.Path))
                    RemoveShortcut(previousLink);
            }
            else
            {
                RemoveShortcut(previousShortcut);
                using RegistryKey uninstall = account.OpenSubKey(UninstallKey, writable: true)!;
                uninstall.DeleteValue(ShortcutValue, throwOnMissingValue: false);
                uninstall.DeleteValue(ShortcutTargetValue, throwOnMissingValue: false);
            }
            return new(installed, isDefault);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or COMException
            or System.Security.SecurityException)
        {
            return new(installed, isDefault, error.Message);
        }
    }

    private static (string Path, string Target)? ReadShortcut(RegistryKey account)
    {
        using RegistryKey? registration = account.OpenSubKey(UninstallKey);
        return registration?.GetValue(ShortcutValue) is string path && Path.IsPathFullyQualified(path)
            && string.Equals(Path.GetFileName(path), "Dinter.lnk", StringComparison.OrdinalIgnoreCase)
            && registration.GetValue(ShortcutTargetValue) is string target && Path.IsPathFullyQualified(target)
            ? (path, target)
            : null;
    }

    internal static bool PointsTo(string path, string executable)
    {
        if (!File.Exists(path)) return false;
        return WithShortcut(path, link =>
        {
            string target = link.TargetPath;
            return Path.IsPathFullyQualified(target) && SamePath(target, executable);
        });
    }

    private static void SaveShortcut(string path, string executable, bool replace)
    {
        string temporary = Path.Combine(Path.GetDirectoryName(path)!, $"{Guid.NewGuid():N}.lnk");
        try
        {
            WithShortcut(temporary, link =>
            {
                link.TargetPath = executable;
                link.WorkingDirectory = Path.GetDirectoryName(executable)!;
                link.IconLocation = $"{executable},0";
                link.Save();
                return true;
            });
            File.Move(temporary, path, replace);
        }
        finally { File.Delete(temporary); }
    }

    private static T WithShortcut<T>(string path, Func<dynamic, T> operation)
    {
        Type shellType = Type.GetTypeFromProgID("WScript.Shell", throwOnError: true)!;
        dynamic shell = Activator.CreateInstance(shellType)!;
        try
        {
            object link = shell.CreateShortcut(path);
            try { return operation(link); }
            finally { Marshal.ReleaseComObject(link); }
        }
        finally { Marshal.ReleaseComObject(shell); }
    }

    private static void RemoveShortcut((string Path, string Target)? shortcut)
    {
        if (shortcut is { } link && PointsTo(link.Path, link.Target))
            File.Delete(link.Path);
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
        app.SetValue("ApplicationName", DinterProduct.DisplayName);
        app.SetValue("ApplicationDescription", UiText.Get("WindowsProductDescription"));
        using (RegistryKey fileAssociations = app.CreateSubKey("FileAssociations"))
            foreach (string suffix in Extensions) fileAssociations.SetValue(suffix, DocumentId);
        using (RegistryKey registered = account.CreateSubKey(Registered))
            registered.SetValue(AppName, Capabilities);

        using RegistryKey uninstall = account.CreateSubKey(UninstallKey);
        uninstall.SetValue("DisplayName", DinterProduct.DisplayName);
        uninstall.SetValue("DisplayVersion", DinterProduct.Version);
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
        if (MessageBox.Show(UiText.Get("UninstallDinter"), DinterProduct.DisplayName,
            MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            string installed = Environment.ProcessPath!;
            Unregister(Registry.CurrentUser);
            Notify();
            DeleteAfterExit(installed);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or
            System.Security.SecurityException or System.ComponentModel.Win32Exception or COMException)
        {
            MessageBox.Show(UiText.Format("UninstallError", error.Message), DinterProduct.DisplayName);
        }
    }

    internal static void Unregister(RegistryKey account)
    {
        RemoveShortcut(ReadShortcut(account));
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

    private static void DeleteAfterExit(string installed)
    {
        string file = installed.Replace("'", "''");
        string script = $"""
            Wait-Process -Id {Environment.ProcessId} -Timeout 45 -ErrorAction SilentlyContinue
            Remove-Item -LiteralPath '{file}' -ErrorAction Stop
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
