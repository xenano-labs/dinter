using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Documentos.Viewer;

internal static class Installer
{
    internal const string SetupName = "Instalar-Visualizador.exe";
    internal const string ViewerName = "VisorDocumentos.exe";
    private const string Product = "Dinter";
    private const string ProgId = "DocumentosInteractivos.Documento.1";
    private const string Classes = @"Software\Classes";
    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DocumentosInteractivos";
    private static string DirectoryPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Programs", "DocumentosInteractivos");
    private static string InstalledFile => Path.Combine(DirectoryPath, ViewerName);

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, uint flags, nint first, nint second);

    internal static Window SetupWindow(string source)
    {
        Window window = new()
        {
            Title = UiText.Get("InstallDinter"), Width = 565, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
            Icon = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/Dinter.png")),
            WindowStartupLocation = WindowStartupLocation.CenterScreen, FontFamily = new FontFamily("Segoe UI"),
            FontSize = 14, Background = (Brush)Application.Current.FindResource("Canvas")
        };
        var body = new StackPanel { Margin = new Thickness(27) };
        body.Children.Add(new TextBlock { Text = Product, Style = (Style)Application.Current.FindResource("Heading") });
        var status = new TextBlock
        {
            Text = "Instala el visor para tu cuenta de Windows y abre documentos .dint desde el Explorador de archivos.",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 20)
        };
        body.Children.Add(status);
        var button = new Button
        {
            Content = UiText.Get("Install"), HorizontalAlignment = HorizontalAlignment.Left, IsDefault = true,
            Style = (Style)Application.Current.FindResource("Primary")
        };
        body.Children.Add(button);
        button.Click += (_, _) =>
        {
            try
            {
                bool associated = Install(source);
                status.Text = associated
                    ? "El visor está instalado. Puedes abrir archivos .dint desde el Explorador."
                    : "El visor está instalado. Selecciónalo en «Abrir con» para abrir un archivo .dint.";
                body.Children.Remove(button);
                var open = new Button { Content = UiText.Get("OpenViewer"), Style = button.Style, IsDefault = true,
                    HorizontalAlignment = HorizontalAlignment.Left };
                open.Click += (_, _) => { Launch(); window.Close(); };
                body.Children.Add(open);
            }
            catch (ViewerInUseException error)
            {
                status.Text = error.Message;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                status.Text = UiText.Format("InstallError", error.Message);
            }
        };
        window.Content = new Border { Background = window.Background, Child = body };
        return window;
    }

    internal static string CopyViewer(string source, string directory, string viewerName = ViewerName, bool overwrite = true)
    {
        Directory.CreateDirectory(directory);
        string target = Path.Combine(directory, viewerName);
        string pending = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            File.Copy(source, pending);
            try { File.Move(pending, target, overwrite); }
            catch (Exception error) when ((error is IOException or UnauthorizedAccessException) && IsInUse(target, error))
            {
                throw new ViewerInUseException(error);
            }
            return target;
        }
        finally { if (File.Exists(pending)) File.Delete(pending); }
    }

    private static bool IsInUse(string target, Exception failure)
    {
        if (IsSharingViolation(failure)) return true;
        if (!File.Exists(target)) return false;
        try
        {
            using var probe = new FileStream(target, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return false;
        }
        catch (IOException error) when (IsSharingViolation(error)) { return true; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private static bool IsSharingViolation(Exception error) =>
        unchecked((uint)error.HResult) is 0x80070020 or 0x80070021;

    internal sealed class ViewerInUseException(Exception inner) : IOException(
        "Dinter está en uso. Cierra el visor y vuelve a pulsar «Instalar».", inner);

    internal static string OpenCommand(string path) => $"\"{path}\" \"%1\"";

    private static bool Install(string source)
    {
        string target = CopyViewer(source, DirectoryPath);
        using RegistryKey classes = Registry.CurrentUser.CreateSubKey(Classes)
            ?? throw new IOException("No se pudo registrar la extensión en la cuenta actual.");
        using RegistryKey prog = classes.CreateSubKey(ProgId);
        prog.SetValue("", UiText.Get("DinterFile"));
        using (RegistryKey icon = prog.CreateSubKey("DefaultIcon")) icon.SetValue("", $"\"{target}\",0");
        using (RegistryKey open = prog.CreateSubKey(@"shell\open\command")) open.SetValue("", OpenCommand(target));
        string? existing = RegisterExtension(classes, Contract.Extension);
        RegisterExtension(classes, Contract.LegacyExtension);
        using RegistryKey remove = Registry.CurrentUser.CreateSubKey(UninstallKey)
            ?? throw new IOException("No se pudo registrar el desinstalador en la cuenta actual.");
        remove.SetValue("DisplayName", Product);
        remove.SetValue("DisplayVersion", "1.0");
        remove.SetValue("DisplayIcon", target);
        remove.SetValue("InstallLocation", DirectoryPath);
        remove.SetValue("UninstallString", $"\"{target}\" --desinstalar");
        remove.SetValue("NoModify", 1);
        remove.SetValue("NoRepair", 1);
        Notify();
        using RegistryKey? userChoice = Registry.CurrentUser.OpenSubKey(
            $@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\{Contract.Extension}\UserChoice");
        string? choice = userChoice?.GetValue("ProgId") as string;
        return string.IsNullOrEmpty(choice)
            ? string.IsNullOrEmpty(existing) || existing == ProgId
            : choice == ProgId;
    }

    private static string? RegisterExtension(RegistryKey classes, string suffix)
    {
        using RegistryKey extension = classes.CreateSubKey(suffix);
        using (RegistryKey openWith = extension.CreateSubKey("OpenWithProgids"))
            openWith.SetValue(ProgId, Array.Empty<byte>(), RegistryValueKind.None);
        using RegistryKey? merged = Registry.ClassesRoot.OpenSubKey(suffix);
        string? existing = merged?.GetValue("") as string;
        if (string.IsNullOrEmpty(existing)) extension.SetValue("", ProgId);
        return existing;
    }

    private static void Launch() => Process.Start(new ProcessStartInfo(InstalledFile) { UseShellExecute = true });

    private static void Notify() => SHChangeNotify(0x08000000, 0, 0, 0);

    internal static void ConfirmUninstall()
    {
        if (MessageBox.Show("¿Quieres quitar el visor de tu cuenta de Windows?", Product,
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            foreach (string suffix in new[] { Contract.Extension, Contract.LegacyExtension })
            {
                using RegistryKey? extension = Registry.CurrentUser.OpenSubKey($@"{Classes}\{suffix}", true);
                if (extension?.GetValue("") as string == ProgId) extension.DeleteValue("", false);
                using RegistryKey? openWith = extension?.OpenSubKey("OpenWithProgids", true);
                openWith?.DeleteValue(ProgId, false);
            }
            Registry.CurrentUser.DeleteSubKeyTree($@"{Classes}\{ProgId}", false);
            Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
            Notify();
            if (File.Exists(InstalledFile)) RemoveAfterExit();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException
            or System.ComponentModel.Win32Exception)
        {
            MessageBox.Show($"Windows no pudo quitar el visor. {error.Message}", Product, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static void RemoveAfterExit()
    {
        string escapedFile = InstalledFile.Replace("'", "''");
        string escapedDirectory = DirectoryPath.Replace("'", "''");
        string script = $"""
            Wait-Process -Id {Environment.ProcessId} -Timeout 45 -ErrorAction SilentlyContinue
            Remove-Item -LiteralPath '{escapedFile}' -ErrorAction Stop
            [IO.Directory]::Delete('{escapedDirectory}', $false)
            """;
        string host = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
        var start = new ProcessStartInfo(host)
        {
            CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden
        };
        foreach (string argument in new[] { "-NoProfile", "-NonInteractive", "-EncodedCommand",
            Convert.ToBase64String(Encoding.Unicode.GetBytes(script)) }) start.ArgumentList.Add(argument);
        using Process? worker = Process.Start(start);
    }
}
