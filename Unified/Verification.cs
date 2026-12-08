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

    internal static async Task<int> RunAsync(string interactive, string html, string folder, string? audioExample)
    {
        Directory.CreateDirectory(folder);
        string log = Path.Combine(folder, "resultado.txt");
        try
        {
            string[] before = [Hash(interactive), Hash(html)];
            var interactiveRouter = new DocumentRouter(showWindows: false);
            Require(await interactiveRouter.StartAsync([interactive]) && interactiveRouter.Current is not null,
                "Apertura inicial de un documento de la beta con el argumento del Explorador");
            var workspace = interactiveRouter.Current!;
            var normal = workspace.ActiveView;
            if (!Nodes(normal.ContentHost).OfType<ComboBox>().Any())
            {
                var production = Nodes(normal.Navigation).OfType<Button>().Single(button => Equals(button.Tag, "produccion"));
                production.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, production));
            }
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
            var filter = Nodes(normal.ContentHost).OfType<ComboBox>().Single(box => Equals(box.Tag, "estado"));
            filter.SelectedIndex = 2;
            var drop = new System.Windows.DataObject(DataFormats.FileDrop, new[] { html });
            Require(await normal.OpenDroppedDocumentAsync(drop) && workspace.DocumentCount == 2 &&
                workspace.ActiveView.PublishButton.Visibility == Visibility.Visible,
                "Arrastrar HTML abre otra pestaña con guardado opcional");
            workspace.SwitchTab(-1);
            Require(ReferenceEquals(workspace.ActiveView, normal) &&
                filter.SelectedIndex == 2 &&
                Nodes(normal.ContentHost).OfType<TextBlock>().Any(label => label.Text == "223 MWh"),
                "Cambiar de pestaña conserva el documento, el filtro y el total");
            workspace.SwitchTab(1);
            Require(workspace.ActiveView.PublishButton.Visibility == Visibility.Visible,
                "Volver a la pestaña HTML conserva su vista");
            Require(await workspace.OpenDocumentAsync(interactive) && ReferenceEquals(workspace.ActiveView, normal) &&
                workspace.DocumentCount == 2, "Abrir un documento existente activa su pestaña");
            workspace.SwitchTab(1);
            Capture((FrameworkElement)workspace.Content, folder, "pestanas");
            var tabs = (TabControl)workspace.Content;
            var firstTab = (TabItem)tabs.Items[0];
            var lastTab = (TabItem)tabs.Items[1];
            var addTab = (Button)tabs.Template.FindName("NewTabButton", tabs);
            Point firstTabStart = firstTab.TranslatePoint(new Point(), tabs);
            Point lastTabStart = lastTab.TranslatePoint(new Point(), tabs);
            Point lastTabEnd = lastTab.TranslatePoint(new Point(lastTab.ActualWidth, 0), tabs);
            Point addTabStart = addTab.TranslatePoint(new Point(), tabs);
            Require(Math.Abs(firstTabStart.Y - lastTabStart.Y) < 1 && lastTabStart.X > firstTabStart.X &&
                addTabStart.X >= lastTabEnd.X && addTabStart.X - lastTabEnd.X < 20,
                "Pestañas en una sola fila con el botón de apertura junto a la última pestaña.");
            workspace.CloseActiveTab();
            Require(workspace.DocumentCount == 1 && ReferenceEquals(workspace.ActiveView, normal), "Cerrar la pestaña HTML conserva la interactiva");
            addTab.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, addTab));
            var empty = workspace.ActiveView;
            Require(workspace.DocumentCount == 2 && !ReferenceEquals(empty, normal) &&
                empty.PublishButton.Visibility != Visibility.Visible,
                "El botón + selecciona una pestaña vacía sin abrir el selector");
            Require(await empty.OpenDroppedDocumentAsync(drop) && workspace.DocumentCount == 2 &&
                ReferenceEquals(workspace.ActiveView, empty) && empty.PublishButton.Visibility == Visibility.Visible,
                "Arrastrar un archivo a una pestaña vacía utiliza esa misma pestaña");
            workspace.CloseActiveTab();
            Require(ReferenceEquals(workspace.ActiveView, normal) && filter.SelectedIndex == 2,
                "Cerrar la nueva pestaña conserva el documento y el filtro anteriores");
            Require(before.SequenceEqual(new[] { Hash(interactive), Hash(html) }), "Archivos en solo lectura");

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
            string chosen = Path.Combine(folder, "carpeta elegida");
            var installer = Setup.CreateWindow(executable, _ => { }, (source, directory, shortcut) =>
            {
                Require(source == executable && directory == chosen && shortcut, "Opciones seleccionadas en el instalador");
                return new(Path.Combine(directory, Setup.ExecutableName), true);
            }, (_, _) => chosen, folder, false);
            var installUi = (FrameworkElement)installer.Content;
            Capture(installUi, folder, "instalador", 590, 310);
            var browse = Nodes(installUi).OfType<Button>().Single(button => Equals(button.Content, "Examinar…"));
            browse.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, browse));
            var shortcut = Nodes(installUi).OfType<CheckBox>().Single();
            Require(shortcut.IsChecked == false, "El acceso directo se ofrece como opción");
            shortcut.IsChecked = true;
            var install = Nodes(installUi).OfType<Button>().Single(button => Equals(button.Content, "Instalar"));
            install.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, install));
            Require(Nodes(installUi).OfType<Button>().Any(button => Equals(button.Content, "Abrir Dinter")),
                "Confirmación de la instalación");

            File.WriteAllText(log, "OK · apertura del documento interactivo y arrastre de HTML, " +
                "gestión de pestañas, documentos intactos e instalación. " + registry);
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
            string desktop = Directory.CreateDirectory(Path.Combine(folder, "escritorio aislado")).FullName;
            string selectedDirectory = Path.Combine(folder, "destino elegido");
            var first = Setup.InstallForUser(account, installed, selectedDirectory, desktop, false, _ => null);
            string link = Path.Combine(desktop, "Dinter.lnk");
            Require(File.Exists(first.Executable) && !File.Exists(link) && first.ShortcutError is null &&
                Setup.ReadInstalledExecutable(account) == first.Executable, "Instalación en carpeta elegida sin acceso directo");
            var withShortcut = Setup.InstallForUser(account, installed, selectedDirectory, desktop, true, _ => null);
            Require(withShortcut.ShortcutError is null && Setup.PointsTo(link, withShortcut.Executable),
                "El acceso directo usa el ejecutable de la carpeta elegida.");
            var moved = Setup.InstallForUser(account, installed, Path.Combine(folder, "segundo destino"), desktop, true, _ => null);
            Require(moved.ShortcutError is null && Setup.PointsTo(link, moved.Executable) &&
                Setup.ReadInstalledExecutable(account) == moved.Executable, "Actualizar la ubicación y el acceso directo.");
            Setup.Unregister(account);
            Require(!File.Exists(link), "Desinstalar elimina únicamente el acceso directo registrado.");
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
