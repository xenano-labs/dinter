using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Documentos.Viewer;
using Dinter.Faithful;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Dinter.Unified;

internal static class Verification
{
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int RegLoadAppKeyW(string file, out SafeRegistryHandle key, int access, int options, int reserved);
    [DllImport("offreg.dll", ExactSpelling = true)]
    private static extern int ORCreateHive(out nint key);
    [DllImport("offreg.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int ORSaveHive(nint key, string file, int major, int minor);
    [DllImport("offreg.dll", ExactSpelling = true)]
    private static extern int ORCloseHive(nint key);
    [DllImport("offreg.dll", ExactSpelling = true)]
    private static extern int ORSetKeySecurity(nint key, int securityInformation, nint securityDescriptor);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ConvertStringSecurityDescriptorToSecurityDescriptorW(string descriptor, int revision,
        out nint securityDescriptor, out int size);
    [DllImport("kernel32.dll")]
    private static extern nint LocalFree(nint memory);

    internal static async Task<int> RunAsync(string interactive, string fixedLayout, string html, string folder, string? audioExample)
    {
        Directory.CreateDirectory(folder);
        string log = Path.Combine(folder, "resultado.txt");
        try
        {
            string[] before = [Hash(interactive), Hash(fixedLayout), Hash(html)];
            var fromExplorer = new DocumentRouter(showWindows: false);
            Require(await fromExplorer.StartAsync([fixedLayout]) && fromExplorer.Current is ReaderWindow { CurrentPage: 1 },
                "Apertura inicial de maquetación fija con el argumento del Explorador");
            var faithful = (ReaderWindow)fromExplorer.Current!;
            var result = faithful.Find("linea de ejemplo").Single();
            Require(result.Page == faithful.CurrentPage && !faithful.HighlightRectangle.IsEmpty,
                "Salto desde la búsqueda del ejemplo hasta su fila");
            Capture(faithful.Surface, folder, "pagina-fija");

            var interactiveRouter = new DocumentRouter(showWindows: false);
            Require(await interactiveRouter.StartAsync([interactive]) && interactiveRouter.Current is MainWindow,
                "Apertura inicial de un documento de la beta con el argumento del Explorador");
            var normal = (MainWindow)interactiveRouter.Current!;
            Require(Nodes(normal.ContentHost).OfType<ComboBox>().Any(), "Controles interactivos visibles");
            Capture(normal.Surface, folder, "interactivo");
            normal.LanguagePicker.SetCurrentValue(Selector.SelectedValueProperty, "en");
            Require(Equals(normal.OpenButton.Content, "Open document") &&
                Nodes(normal.ContentHost).OfType<ComboBox>().Any(), "Windows language selector preserves the document");
            Capture(normal.Surface, folder, "interactivo-ingles");
            var detail = Nodes(normal.ContentHost).OfType<Button>().First(button => Equals(button.Content, "View"));
            detail.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, detail));
            var back = Nodes(normal.ContentHost).OfType<Button>().First(button => Equals(button.Content, "Back"));
            Require(back.Margin.Bottom >= 12, "Spacing between the back button and the content header");
            normal.LanguagePicker.SetCurrentValue(Selector.SelectedValueProperty, "es");
            back = Nodes(normal.ContentHost).OfType<Button>().First(button => Equals(button.Content, "Volver"));
            Capture(normal.Surface, folder, "detalle-volver");
            back.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, back));
            Require(Nodes(normal.ContentHost).OfType<ComboBox>().Any(), "Back keeps navigation across language changes");
            faithful.LanguagePicker.SetCurrentValue(Selector.SelectedValueProperty, "en");
            Require(faithful.CurrentPage == 1 && faithful.Status.Text.Contains("Read only"),
                "Fixed reader language selector preserves the page");
            faithful.LanguagePicker.SetCurrentValue(Selector.SelectedValueProperty, "es");

            Require(await faithful.OpenFromUserAsync(interactive) && fromExplorer.Current is MainWindow,
                "Abrir un documento interactivo desde modo fijo");
            var switched = (MainWindow)fromExplorer.Current!;
            var drop = new System.Windows.DataObject(DataFormats.FileDrop, new[] { fixedLayout });
            Require(await switched.OpenDroppedDocumentAsync(drop) && fromExplorer.Current is ReaderWindow,
                "Arrastrar el mismo archivo de página fija desde el visor interactivo");
            Require(await ((ReaderWindow)fromExplorer.Current!).OpenFromUserAsync(html) && fromExplorer.Current is MainWindow &&
                ((MainWindow)fromExplorer.Current!).PublishButton.Visibility == Visibility.Visible,
                "Apertura directa de HTML desde el modo fijo, con guardado opcional");
            Require(before.SequenceEqual(new[] { Hash(interactive), Hash(fixedLayout), Hash(html) }), "Archivos en solo lectura");

            if (audioExample is not null)
            {
                Require(normal.TryOpen(audioExample), "Open the narrated sample");
                var narration = Nodes(normal.ContentHost).OfType<DocumentAudio>().Single();
                var play = Nodes(narration).OfType<Button>().Single(button => Equals(button.Content, "Escuchar audio"));
                var stop = Nodes(narration).OfType<Button>().Single(button => Equals(button.Content, "Detener audio"));
                play.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, play));
                Require(stop.IsEnabled, "Start audio from the embedded WAV");
                stop.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, stop));
                Require(!stop.IsEnabled, "Stop the embedded recording");
                var video = Nodes(normal.Navigation).OfType<Button>().Single(button => Equals(button.Tag, "video"));
                video.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, video));
                Require(Nodes(normal.ContentHost).OfType<DocumentVideo>().Count() == 1, "Video has its own view");
                Capture(normal.Surface, folder, "video-flor");
            }

            string executable = Environment.ProcessPath!;
            string installed = Installer.CopyViewer(executable, Path.Combine(folder, "instalación aislada"), Setup.ExecutableName);
            Require(Hash(installed) == Hash(executable) && Setup.OpenCommand(installed) == $"\"{installed}\" \"%1\"",
                "Copia exacta y comando de apertura con rutas entrecomilladas");
            Require(Setup.IsSetup("Dinter-Windows-x64-Setup.exe") &&
                Setup.IsSetup("Dinter-Windows-x64-Setup (1).exe") &&
                Setup.IsSetup("Instalar-Dinter-2.0 (1).exe") && !Setup.IsSetup(installed) &&
                Setup.ShouldSetClassDefault(Setup.BetaId) && !Setup.ShouldSetClassDefault("Otro.Visor"),
                "Arranque del instalador y tratamiento del visor anterior");
            string registry = TestRegistry(installed, folder);
            var installer = Setup.CreateWindow(executable, _ => { }, _ => true);
            var installUi = (FrameworkElement)installer.Content;
            Capture(installUi, folder, "instalador", 590, 190);
            var install = Nodes(installUi).OfType<Button>().Single(button => Equals(button.Content, "Instalar"));
            install.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, install));
            Require(Nodes(installUi).OfType<Button>().Any(button => Equals(button.Content, "Abrir Dinter")),
                "Confirmación de la instalación");

            File.WriteAllText(log, "OK · inicio con cualquiera de los formatos, cambio de modo en Abrir y arrastre, " +
                "HTML directo, búsqueda de la fila de prueba, documentos intactos, copia de instalación y comandos. " + registry);
            return 0;
        }
        catch (Exception error)
        {
            File.WriteAllText(log, error.ToString());
            return 1;
        }
    }

    private static string TestRegistry(string installed, string folder)
    {
        string path = Path.Combine(folder, $"asociacion-{Guid.NewGuid():N}.dat");
        int created = ORCreateHive(out nint offline);
        if (created != 0) return $"Windows no creó el registro aislado (código {created}).";
        int saved;
        try
        {
            using WindowsIdentity identity = WindowsIdentity.GetCurrent();
            string sid = identity.User!.Value;
            if (!ConvertStringSecurityDescriptorToSecurityDescriptorW($"O:{sid}G:{sid}D:P(A;;KA;;;{sid})",
                    1, out nint descriptor, out _))
                return $"Windows no pudo preparar los permisos del registro aislado (código {Marshal.GetLastWin32Error()}).";
            try
            {
                int secured = ORSetKeySecurity(offline, 7, descriptor);
                if (secured != 0) return $"Windows no pudo aplicar los permisos al registro aislado (código {secured}).";
            }
            finally { LocalFree(descriptor); }
            saved = ORSaveHive(offline, path, 6, 1);
        }
        finally { ORCloseHive(offline); }
        if (saved != 0) return $"Windows no guardó el registro aislado (código {saved}).";
        int status = RegLoadAppKeyW(path, out SafeRegistryHandle handle, 0x2001F, 1, 0);
        if (status != 0) return $"Windows no abrió el registro aislado (código {status}).";
        using (handle)
        using (RegistryKey account = RegistryKey.FromHandle(handle))
        {
            const string extensionPath = @"Software\Classes\.dinter";
            const string betaPath = @"Software\Classes\DocumentosInteractivos.Documento.1\shell\open\command";
            const string releasePath = @"Software\Classes\Dinter.Documento.2\shell\open\command";
            const string choicePath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.dint\UserChoice";
            using RegistryKey beta = account.CreateSubKey(betaPath);
            beta.SetValue("", "\"C:\\Beta\\VisorDocumentos.exe\" \"%1\"");
            using RegistryKey extension = account.CreateSubKey(extensionPath);
            extension.SetValue("", Setup.BetaId);
            Require(Setup.Register(account, installed, _ => null), "El programa unificado recibe la asociación de la beta.");
            using RegistryKey? canonical = account.OpenSubKey(@"Software\Classes\.dint");
            Require(canonical?.GetValue("") as string == Setup.DocumentId, "La asociación .dint apunta al visor.");
            using (RegistryKey? command = account.OpenSubKey(releasePath))
                Require(command?.GetValue("") as string == Setup.OpenCommand(installed), "Comando de Windows apunta al visor unificado.");
            Require(extension.GetValue("") as string == Setup.DocumentId &&
                beta.GetValue("") as string == "\"C:\\Beta\\VisorDocumentos.exe\" \"%1\"", "El registro de la beta se conserva.");
            using (RegistryKey choice = account.CreateSubKey(choicePath)) choice.SetValue("ProgId", "Otro.Visor");
            Require(!Setup.Register(account, installed, _ => null), "Se conserva la elección explícita del usuario.");
            Setup.Unregister(account);
            Require(extension.GetValue("") as string == Setup.BetaId && canonical?.GetValue("") is null &&
                account.OpenSubKey(releasePath) is null,
                "Desinstalación del visor nuevo restaura la asociación anterior.");
        }
        return "Registro de instalación, asociación, elección protegida y desinstalación verificados en una copia aislada.";
    }

    private static string Hash(string path)
    {
        using FileStream stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static IEnumerable<DependencyObject> Nodes(DependencyObject root) =>
        new[] { root }.Concat(LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>().SelectMany(Nodes));

    private static void Capture(FrameworkElement element, string folder, string name, int width = 1220, int height = 850)
    {
        element.Measure(new Size(width, height));
        element.Arrange(new Rect(0, 0, width, height));
        element.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);
        element.UpdateLayout();
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(element);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using FileStream stream = File.Create(Path.Combine(folder, name + ".png"));
        encoder.Save(stream);
    }

    private static void Require(bool expected, string message)
    {
        if (!expected) throw new InvalidOperationException(message);
    }
}
