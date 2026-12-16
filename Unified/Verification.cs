using System.IO;
using System.Data;
using System.Net.Http;
using System.Reflection;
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
using Documentos;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using Hyperlink = System.Windows.Documents.Hyperlink;
using Run = System.Windows.Documents.Run;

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

    internal static async Task<int> RunAsync(string interactive, string html, string folder, string? audioExample,
        string? exampleDirectory)
    {
        Directory.CreateDirectory(folder);
        Environment.SetEnvironmentVariable("DINTER_DRAFT_DIRECTORY", Path.Combine(folder, "recovery"));
        string log = Path.Combine(folder, "resultado.txt");
        try
        {
            string[] before = [Hash(interactive), Hash(html)];
            var interactiveRouter = new DocumentRouter(showWindows: false);
            Require(await interactiveRouter.StartAsync([interactive]) && interactiveRouter.Current is not null,
                "Apertura inicial de un documento de la beta con el argumento del Explorador");
            var workspace = interactiveRouter.Current!;
            var executable = Environment.ProcessPath!;
            string version = System.Diagnostics.FileVersionInfo.GetVersionInfo(executable).ProductVersion!.Split('+')[0];
            Require(version == DinterProduct.Version && workspace.Title == $"Dinter {version}",
                "La barra de título muestra la versión completa del ejecutable.");
            var normal = workspace.ActiveView;
            var tabs = (TabControl)workspace.Content;
            Capture(tabs, folder, "pestana-unica");
            var strip = (Grid)tabs.Template.FindName("TabStrip", tabs);
            var addTab = (Button)tabs.Template.FindName("NewTabButton", tabs);
            Require(workspace.DocumentCount == 1 && strip.Visibility == Visibility.Visible &&
                addTab.ActualWidth > 0 && addTab.ActualHeight > 0, "El primer documento deja visible el botón +");
            normal.FocusButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, normal.FocusButton));
            Require(strip.Visibility == Visibility.Collapsed, "La lectura inmersiva oculta las pestañas");
            normal.ExitFocus.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, normal.ExitFocus));
            Require(strip.Visibility == Visibility.Visible, "Salir de lectura inmersiva recupera las pestañas");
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
            var firstTab = (TabItem)tabs.Items[0];
            var lastTab = (TabItem)tabs.Items[1];
            Point firstTabStart = firstTab.TranslatePoint(new Point(), tabs);
            Point lastTabStart = lastTab.TranslatePoint(new Point(), tabs);
            Point lastTabEnd = lastTab.TranslatePoint(new Point(lastTab.ActualWidth, 0), tabs);
            Point addTabStart = addTab.TranslatePoint(new Point(), tabs);
            Require(Math.Abs(firstTabStart.Y - lastTabStart.Y) < 1 && lastTabStart.X > firstTabStart.X &&
                addTabStart.X >= lastTabEnd.X && addTabStart.X - lastTabEnd.X < 20,
                "Pestañas en una sola fila con el botón de apertura junto a la última pestaña.");
            workspace.CloseActiveTab();
            Require(workspace.DocumentCount == 1 && ReferenceEquals(workspace.ActiveView, normal), "Cerrar la pestaña HTML conserva la interactiva");
            Require(strip.Visibility == Visibility.Visible, "El botón + sigue disponible al cerrar la segunda pestaña");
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
            await VerifyAuthoringAsync(interactive, html, folder);
            await VerifyResponsiveTableAsync(folder);
            await VerifyToolboxAsync(interactive, folder);
            VerifyCanvasAuthoringWorkflow(folder);
            VerifyAdaptiveContainers(folder);
            VerifyReadingControls(interactive, folder);
            VerifyDesignerPlacement(folder);
            int examplesOpened = exampleDirectory is null ? 0 : VerifyPresentation(exampleDirectory, folder);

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

            string installed = Installer.CopyViewer(executable, Path.Combine(folder, "instalación aislada"), Setup.ExecutableName);
            Require(Hash(installed) == Hash(executable) && Setup.OpenCommand(installed) == $"\"{installed}\" \"%1\"",
                "Copia exacta y comando de apertura con rutas entrecomilladas");
            Require(Setup.IsSetup("Dinter-Windows-x64-Setup.exe") &&
                Setup.IsSetup($"Dinter-Windows-x64-Setup-{DinterProduct.Version}.exe") &&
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
            Require(installer.Title == UiText.Format("InstallDinterVersion", $"Dinter {version}") &&
                Nodes(installUi).OfType<TextBlock>().Any(label => label.Text == $"Dinter {version}"),
                "El instalador muestra la misma versión completa que el ejecutable.");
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

            File.WriteAllText(log, $"OK · Dinter {version} · lector sin IA, cambio de proveedor con una consulta en curso, adjuntos PDF y Word, " +
                "autoría, revisión y guardado, apertura y arrastre de HTML, gestión de pestañas e instalación. " +
                $"Ejemplos abiertos en el visor: {examplesOpened}. " + registry);
            return 0;
        }
        catch (Exception error)
        {
            File.WriteAllText(log, error.ToString());
            return 1;
        }
    }

    private static void VerifyReadingControls(string sample, string folder)
    {
        var publication = Package.Open(sample);
        var audio = publication.Definition.AllBlocks().First(b => b.Type == "audio") with { Id = "ambience" };
        var document = new Document(Contract.Format, 3, "Visita a la planta",
            [new("entry", "El camino de la ladera", [
                new("text", Text: "Recorre la planta. Al volver, podrás escuchar la descripción del paisaje."),
                new("link", Title: "Visitar la planta", Page: "plant"),
                new("link", Title: "Consultar la guía", Url: "https://example.org/guide"),
                audio]),
             new("plant", "La planta solar", [new("link", Title: "Volver al camino", Page: "entry")])],
            Live: new(Rules: new() { ["seen"] = new(System.Text.Json.JsonSerializer.SerializeToElement(new[]{"visited","plant"})) },
                Bindings: new() { ["ambience"] = new(When: "seen", Sound: "once") }));
        Contract.Validate(document);
        var opened = new List<string>();
        using var view = new DocumentView(opened.Add);
        view.ShowAuthoringPreview(document, publication.Resources);
        Capture(view, folder, "lector-sonido-estrecho", 390, 650);
        var speaker = view.SoundToggle;
        static void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, b));
        Require(speaker.Visibility == Visibility.Collapsed, "Conditional sound stays hidden until available");
        var guide = Nodes(view.ContentHost).OfType<Button>().Single(b => Equals(b.Content, "Consultar la guía"));
        view.ConfirmLink = _ => false;
        Click(guide);
        Require(opened.Count == 0, "Cancellation keeps the reader offline");
        view.ConfirmLink = destination => destination.Address.IdnHost == "example.org";
        Click(guide);
        Require(opened.SequenceEqual(["https://example.org/guide"]), "Only the confirmed URL is handed off");
        foreach (var target in new[] { "plant", "entry" })
            Click(Nodes(view.Navigation).OfType<Button>().Single(b => Equals(b.Tag, target)));
        Capture(view, folder, "lector-sonido-regreso", 390, 650);
        Require(speaker.Visibility == Visibility.Visible && speaker.ActualWidth is >= 40 and <= 48 &&
            Equals(speaker.ToolTip, UiText.Get("EnableSounds")), "One muted control on a narrow screen");
        Click(speaker);
        Require(Equals(speaker.ToolTip, UiText.Get("MuteSounds")), "Enable page sounds");
        Click(speaker);
        Require(Nodes(view.ContentHost).OfType<TextBlock>().Any(label => label.Text == audio.Text) &&
            !Nodes(view.ContentHost).OfType<DocumentAudio>().Any(), "Accessible cue without extra audio buttons");
    }

    private static void VerifyEditorRoundTrip(string path, string folder)
    {
        var original = Package.Open(path);
        string manifest = AuthoringDraft.Manifest(original.Definition);
        using var session = new AuthoringEditorSession();
        session.Open(path);
        session.UpdateDocument("Review", original.Definition.Description ?? "");
        Require(session.Undo() && AuthoringDraft.Manifest(session.Document) == manifest &&
            session.Redo() && session.Document.Title == "Review" && session.Undo(),
            $"Undo and redo for {Path.GetFileName(path)}");

        string copy = Path.Combine(folder, $"roundtrip-{Guid.NewGuid():N}.dint");
        try
        {
            session.Save(copy, true);
            var saved = Package.Open(copy);
            Require(AuthoringDraft.Manifest(saved.Definition) == manifest &&
                saved.Resources.Count == original.Resources.Count &&
                original.Resources.All(pair => saved.Resources.TryGetValue(pair.Key, out var bytes) &&
                    bytes.SequenceEqual(pair.Value)), $"Save and reopen {Path.GetFileName(path)}");
        }
        finally { File.Delete(copy); }
    }

    private static int VerifyPresentation(string examples, string folder)
    {
        string[] paths = Directory.GetFiles(examples, "*.dint", SearchOption.AllDirectories);
        using var reader = new DocumentView { ReadingDirectory = Path.Combine(folder, "reading-" + Guid.NewGuid().ToString("N")) };
        foreach (string path in paths)
        {
            Require(reader.TryOpen(path), $"Apertura nativa de {Path.GetFileName(path)}");
            VerifyEditorRoundTrip(path, folder);
        }
        foreach (var path in paths.Where(p => File.Exists(p + ".zip")))
            Require(reader.TryOpen(path + ".zip"), $"Open the ZIP attachment for {Path.GetFileName(path)}");
        string delivery = Path.Combine(folder, "attachment.zip");
        using (var zip = System.IO.Compression.ZipFile.Open(delivery, System.IO.Compression.ZipArchiveMode.Create))
        using (var entry = zip.CreateEntry("Document.dint").Open())
            entry.Write(File.ReadAllBytes(paths.First(path => Path.GetFileName(path) == "Informe-Energia.dint")));
        Require(reader.TryOpen(delivery), "Open a native document wrapped by a chat provider");
        using (var typography = new DocumentView())
        {
            var sample = new Document(Contract.Format, 3, "Typography", [
                new Documentos.Page("p", "Scene", [
                    new Block("text", Text:"A paragraph under the moon."),
                    new Block("group", Blocks:[new Block("text", Text:"Midnight", Style:new(FontFamily:"Courier New, monospace"))])
                ], Style:new(Foreground:"#E6E9EF", Background:"#0E1013", Padding:[16,16,16,16]))
            ], Theme:new(Text:new(FontFamily:"Georgia, serif", FontSize:18)));
            typography.ShowAuthoringPreview(sample, new Dictionary<string, byte[]>());
            Capture(typography.Surface, folder, "tipografia", 820, 540);
            var paragraphs = Nodes(typography.ContentHost).OfType<TextBlock>()
                .Where(t => t.Text is "A paragraph under the moon." or "Midnight" or "Scene").ToArray();
            Require(paragraphs.Length == 3 && paragraphs.All(t => t.Foreground is SolidColorBrush brush &&
                brush.Color == Color.FromRgb(230,233,239)) &&
                paragraphs.Any(t => t.FontFamily.Source.Contains("Georgia")) &&
                paragraphs.Any(t => t.FontFamily.Source.Contains("Courier New")), "Local fonts and inherited page color in preview");

            string darkFile = Path.Combine(folder, "typography.dint");
            using (var draft = AuthoringDraft.CreateBlank())
            {
                draft.Apply(sample);
                draft.Save(darkFile, replace: File.Exists(darkFile));
            }
            using var designer = new AuthoringView(darkFile, new AuthoringConnection());
            Capture(designer, folder, "tipografia-lienzo", 1216, 800);
            var paragraphsOnCanvas = Nodes(designer.CanvasSheet).OfType<TextBlock>()
                .Where(t => t.Text is "A paragraph under the moon." or "Midnight" or "Scene").ToArray();
            Require(designer.CanvasSheet.Background is SolidColorBrush paper && paper.Color == Color.FromRgb(14,16,19)
                && paragraphsOnCanvas.Length == 3 && paragraphsOnCanvas.All(t => t.Foreground is SolidColorBrush ink &&
                    ink.Color == Color.FromRgb(230,233,239)), "Page and anonymous paragraph colors in the designer");
            Require(designer.SelectDesignerBlock(0, 0) && designer.CanvasText.Foreground is SolidColorBrush selectedInk &&
                selectedInk.Color == Color.FromRgb(230,233,239) && designer.CanvasText.Background == Brushes.Transparent,
                "Selecting a paragraph keeps its inherited foreground and the page background");
        }
        if (paths.FirstOrDefault(p => Path.GetFileName(p) == "Encendidas-es.dint") is { } novel)
        {
            Require(reader.TryOpen(novel), "Native novel");
            Capture(reader.Surface, folder, "novela", 1240, 900);
            Capture(reader.Surface, folder, "novela-movil", 390, 750);
            Require(reader.ReadingArea.ActualWidth <= 704 && reader.DocumentToolbar.Visibility == Visibility.Collapsed &&
                !Nodes(reader.ContentHost).OfType<Expander>().Any() && reader.MoreButton.ActualWidth >= 40 &&
                reader.MoreButton.TranslatePoint(new Point(reader.MoreButton.ActualWidth,0),reader.Surface).X <= 390,
                "Reading measure and contextual commands on narrow screens");
            reader.Measure(new Size(390,750));
            reader.Arrange(new Rect(0,0,390,750));
            reader.EditDocument = () => { };
            var menu = reader.ReadingTools(Package.Open(novel).Definition.Pages[0]);
            menu.Measure(new Size(390, 750));
            Capture(menu, folder, "lector-menu", 266, (int)Math.Ceiling(menu.DesiredSize.Height));
            var appearance = reader.AppearanceMenu();
            appearance.Measure(new Size(390, 750));
            Capture(appearance, folder, "lector-apariencia", 266, (int)Math.Ceiling(appearance.DesiredSize.Height));
            Require(menu.Items.OfType<MenuItem>().All(item => item.ActualHeight >= 38 && item.Icon != null) &&
                appearance.Items.OfType<MenuItem>().Count(item => item.IsChecked) == 2,
                "Styled reader commands and current zoom and colour marks");
            var entries = menu.Items.OfType<MenuItem>().SelectMany(m => m.Items.OfType<MenuItem>())
                .Select(m => (m.Header as TextBlock)?.Text).ToArray();
            Require(entries.Contains(UiText.Get("LiveSave")) && !entries.Contains(UiText.Get("LiveSelected")) &&
                !entries.Contains(UiText.Get("LiveFields")), "Reader only offers applicable exports");
            reader.FocusButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent,reader.FocusButton));
            Capture(reader.Surface,folder,"novela-inmersiva",1060,800);
            Require(reader.ReaderBar.Visibility==Visibility.Collapsed && reader.ExitFocus.Visibility==Visibility.Visible,
                "Focus hides the chrome and keeps an exit");
            reader.ExitFocus.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent,reader.ExitFocus));
            var turn=Nodes(reader.ContentHost).OfType<Button>().Single(b => b.Content?.ToString()?.Contains("→")==true);
            turn.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent,turn));
            Capture(reader.Surface,folder,"novela-segunda",1060,800);
            Require(reader.HistoryButton.Visibility==Visibility.Visible && reader.SoundToggle.Visibility==Visibility.Collapsed &&
                Nodes(reader.ContentHost).OfType<TextBlock>().Any(t=>t.Text.Contains("pollo asado")),
                "Reading the next chapter works without a choice");
        }
        string report = paths.Single(path => Path.GetFileName(path) == "Informe-Energia.dint");
        Require(reader.TryOpen(report), "Apertura del informe v2");
        Capture(reader.Surface, folder, "presentacion-informe", 1180, 900);
        Capture(reader.Surface, folder, "presentacion-informe-estrecho", 620, 1000);
        Require(Nodes(reader.ContentHost).OfType<TextBlock>().Any(label => label.Text == "Centro · -17 MWh") &&
            Nodes(reader.ContentHost).OfType<TextBlock>().Any(label => label.Text == "Sur · 0 MWh") &&
            Nodes(reader.ContentHost).OfType<TextBlock>().Any(label => label.Text == "Este · —") &&
            Nodes(reader.ContentHost).OfType<TextBlock>().Any(label => label.Text == UiText.Get("PresentationEmptyChart")),
            "El lector dibuja valores negativos, cero, ausentes y gráficos vacíos");
        var link = Nodes(reader.ContentHost).OfType<TextBlock>()
            .SelectMany(text => text.Inlines.OfType<Hyperlink>()).Single();
        link.RaiseEvent(new RoutedEventArgs(Hyperlink.ClickEvent, link));
        Require(Nodes(reader.ContentHost).OfType<TextBlock>().Any(label => label.Text == "Método de lectura"),
            "El enlace dentro del texto abre la página de destino");

        string manual = paths.Single(path => Path.GetFileName(path) == "Manual-Puesta-en-Marcha.dint");
        using var editor = new AuthoringView(manual, new AuthoringConnection());
        var tree = (TreeViewItem)editor.Structure.Items[0];
        var page = (TreeViewItem)tree.Items[0];
        page.IsExpanded = true;
        var prose = (TreeViewItem)page.Items[0];
        prose.IsSelected = true;
        editor.CanvasText.SelectOffsets(0, 5);
        var italic = editor.RichTextActions.Children.OfType<Button>()
            .Single(button => Equals(button.Content, UiText.Get("PresentationItalic")));
        italic.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, italic));
        Require(Nodes(editor.CanvasText.Document).OfType<Run>().Any(run => run.FontStyle == FontStyles.Italic),
            "La cursiva se ve en el texto mientras se edita");
        editor.UndoDraft.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, editor.UndoDraft));
        editor.RedoDraft.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, editor.RedoDraft));
        string saved = Path.Combine(folder, "manual-v2-editado.dint");
        editor.SaveTo(saved, replace: File.Exists(saved));
        Require(Package.Open(saved).Definition.Pages[0].Blocks[0].Spans![0] is { Italic: true, Bold: true },
            "El editor aplica formato a una selección, deshace, rehace y guarda");
        Capture(editor, folder, "presentacion-editor");
        editor.Modes.SelectedItem = editor.PreviewMode;
        Require(editor.PreviewHost.Content is DocumentView preview && Nodes(preview.ContentHost).OfType<TextBlock>()
            .SelectMany(text => text.Inlines.OfType<Run>()).Any(run => run.FontStyle == FontStyles.Italic),
            "La vista previa utiliza el visor y muestra el formato guardado");
        Capture(editor, folder, "presentacion-vista-previa");
        var importedHeading = new Document(Contract.Format, 1, "Test",
            [new("heading", "Page", [new("text", Title: "Heading", Text: "Heading")])]);
        var richHeading = AuthoringPresentation.Format(importedHeading, "heading", 0, 0, 7, "italic");
        reader.ShowAuthoringPreview(DocumentPresentation.Upgrade(richHeading), new Dictionary<string, byte[]>());
        var heading = Nodes(reader.ContentHost).OfType<TextBlock>().Single(label => label.Text == "Heading");
        Require(heading.Inlines.OfType<Run>().Single().FontStyle == FontStyles.Italic,
            "El encabezado migrado aparece una sola vez y conserva el formato del fragmento");
        return paths.Length;
    }

    private static async Task VerifyResponsiveTableAsync(string folder)
    {
        string source = Path.Combine(folder, "tabla-comparativa.html");
        File.WriteAllText(source, """
            <!doctype html><meta charset="utf-8"><title>Comparativa de ejemplo</title>
            <table><caption>Comparativa de ejemplo</caption>
            <thead><tr><th>Compañía</th><th>Prima</th><th>Coberturas</th><th>Franquicias</th></tr></thead>
            <tbody><tr><td>Compañía con un nombre largo</td><td>1482</td>
            <td>Cobertura extensa con varias condiciones que caben en varias líneas cuando se estrecha la tabla</td><td>600</td></tr>
            <tr><td>Otra</td><td>1701</td><td>Resumen breve</td><td>900</td></tr></tbody></table>
            """);
        var view = new DocumentView();
        Require(await view.OpenDocumentAsync(source), "Carga de tabla con celdas de distinta longitud");
        Grid grid = Nodes(view.ContentHost).OfType<Grid>().Single(control => Equals(control.Tag, "tabla-1"));
        var scroller = Nodes(view.ContentHost).OfType<ScrollViewer>().Single(control =>
            control.Content is Border border && ReferenceEquals(border.Child, grid));
        Capture(view.Surface, folder, "tabla-alineada-amplia", 1400, 780);
        VerifyCells();
        Capture(view.Surface, folder, "tabla-alineada-estrecha", 650, 780);
        VerifyCells();
        Require(view.ReaderBar.Visibility==Visibility.Visible && view.DocumentToolbar.Visibility==Visibility.Collapsed &&
            view.MoreButton.TranslatePoint(new Point(view.MoreButton.ActualWidth,0),view.Surface).X <= 650,
            "The compact reading bar fits without the welcome toolbar");
        Require(scroller.ScrollableWidth > 1, "La tabla estrecha permite desplazarse sin cortar columnas");
        scroller.ScrollToRightEnd();
        view.Surface.UpdateLayout();
        Capture(view.Surface, folder, "tabla-alineada-detalle", 650, 780);
        Require(scroller.HorizontalOffset > 1, "El desplazamiento permite ver los controles de la última columna");

        using var editor = new AuthoringView(source, new AuthoringConnection());
        var root = (TreeViewItem)editor.Structure.Items[0];
        var page = (TreeViewItem)root.Items[0];
        page.IsExpanded = true;
        var table = page.Items.OfType<TreeViewItem>().First(node =>
            node.Header is TextBlock heading && heading.Text == UiText.Format("AuthoringTableCaption", "Comparativa de ejemplo"));
        table.IsSelected = true;
        Require(editor.TableFields.Visibility == Visibility.Visible && editor.TableGrid.Items.Count == 2 &&
            editor.SelectionLabel.Text == UiText.Get("AuthoringToolTable"),
            "Al seleccionar una tabla, el editor expone sus filas");
        ((DataRowView)editor.TableGrid.Items[0])[0] = "Compañía revisada a mano";
        ((DataRowView)editor.TableGrid.Items[1])[0] = "Segunda compañía revisada";
        string saved = Path.Combine(folder, "tabla-editada.dint");
        editor.SaveTo(saved, replace: File.Exists(saved));
        Require(Package.Open(saved).Definition.Datasets.Values.Single().Rows.Select(row => row.Values.First().GetString())
            .SequenceEqual(["Compañía revisada a mano", "Segunda compañía revisada"]),
            "Los cambios manuales de varias filas se guardan en el .dint");
        Capture(editor, folder, "edicion-manual-tabla");

        void VerifyCells()
        {
            for (int column = 0; column < grid.ColumnDefinitions.Count; column++)
            {
                double left = grid.ColumnDefinitions.Take(column).Sum(definition => definition.ActualWidth);
                double right = left + grid.ColumnDefinitions[column].ActualWidth;
                var cells = grid.Children.OfType<FrameworkElement>().Where(cell => cell is TextBlock or ButtonBase && Grid.GetColumn(cell) == column).ToArray();
                Require(cells.Length == 3, $"Cada encabezado y fila ocupa la columna {column + 1}");
                foreach (var cell in cells)
                {
                    Point position = cell.TranslatePoint(new Point(), grid);
                    Require(Math.Abs(position.X - left - cell.Margin.Left) <= 1 && position.X + cell.ActualWidth <= right + 1,
                        "Las celdas quedan alineadas y contenidas en su columna");
                }
            }
        }
    }

    private static async Task VerifyToolboxAsync(string interactive, string folder)
    {
        var connection = new AuthoringConnection();
        using var editor = new AuthoringView(null, connection);
        void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
        Capture(editor, folder, "lienzo-vacio-1920", 1920, 960);
        Require(editor.CanvasSheet.ActualWidth >= 1450 && editor.CanvasSheet.ActualHeight >= 700 &&
            editor.CanvasSelection.Visibility == Visibility.Collapsed && editor.Inspector.Visibility == Visibility.Visible &&
            editor.CanvasAfter.Children.Count == 0 && editor.CanvasText.Text.Length == 0,
            "El lienzo vacío ocupa la ventana y arranca sin muestra ni panel de propiedades");
        Require(Nodes(editor.InsertionTools).OfType<Button>().Count() == 18, "La barra conserva los 18 comandos de inserción");
        var pageControls = ((StackPanel)editor.CanvasScroll.Content).Children.OfType<Button>().ToArray();
        Require(pageControls.SequenceEqual([editor.CanvasPage]),
            "La superficie de la página deja la inserción en la barra superior");
        Click(editor.CanvasPage);
        Capture(editor, folder, "lienzo-pagina-seleccionada-1920", 1920, 960);
        Require(editor.Inspector.Visibility == Visibility.Visible && editor.CanvasSelection.Visibility == Visibility.Collapsed,
            "Las propiedades de una página vacía se muestran fuera del lienzo");
        Click(editor.AddTextButton);
        Require(editor.CanvasSelection.Visibility == Visibility.Visible && editor.CanvasText.Text.Length == 0,
            "Texto en la barra inserta un bloque vacío en la página seleccionada");
        bool agentSawSelection = false;
        await connection.ConnectAsync(new("Ollama", "http://127.0.0.1:11434", "prueba"), new TurnStub((turn, _) =>
        {
            agentSawSelection = turn.Message == "Sugiere un título más claro" && turn.Context.GetProperty("selection").GetProperty("page").GetString() == "page-1" &&
                turn.Context.GetProperty("selection").GetProperty("blockPath")[0].GetInt32() == 0;
            return Task.FromResult(new AuthoringReply("Título sugerido", null));
        }), CancellationToken.None);
        editor.Prompt.Text = "Sugiere un título más claro";
        await editor.SendAsync();
        Require(agentSawSelection, "El chat conserva la petición libre e informa al agente del bloque seleccionado");
        Click(editor.AddPageTool);
        Click(editor.HeadingTool);
        editor.CanvasText.Selection.Text = "Ventas del trimestre";
        Click(editor.TableTool);
        Require(editor.TableGrid.Items.Count == 1 && editor.TableGrid.Columns.Count == 2, "La caja inserta una tabla lista para editar");
        var first = (DataRowView)editor.TableGrid.Items[0];
        first[0] = "Tienda A";
        first[1] = "42";
        Click(editor.AddTableRow);
        ((DataRowView)editor.TableGrid.Items[1])[0] = "Tienda B";
        ((DataRowView)editor.TableGrid.Items[1])[1] = "26.5";
        editor.ElementWidth.Text = "640";
        editor.ElementFill.Text = "#E8F1EA";
        Click(editor.ApplyAttributes);
        Capture(editor, folder, "editor-caja-herramientas", 1260, 900);

        Click(editor.CanvasBefore.Children.OfType<Button>().Last());
        Require(ReferenceEquals(editor.CanvasFields.Content, editor.Fields) && editor.CanvasText.Visibility == Visibility.Visible &&
            editor.CanvasText.Text == "Ventas del trimestre",
            "El encabezado visible se puede seleccionar y editar directamente en la página");
        editor.MoveCanvasBlock(2);
        Require(editor.CanvasBefore.Children.OfType<Button>().Any() && editor.CanvasAfter.Children.Count == 0,
            "Mover un bloque en el lienzo cambia su posición con respecto a la tabla");
        Click(editor.UndoDraft);
        Click(editor.CanvasBefore.Children.OfType<Button>().Last());
        Click(editor.CanvasAfter.Children.OfType<Button>().First());
        Require(editor.TableFields.Visibility == Visibility.Visible && editor.TableGrid.Items.Count == 2,
            "La tabla se activa desde su representación en la página y conserva las celdas que se editaron");

        string csv = Path.Combine(folder, "ventas.csv");
        File.WriteAllText(csv, "Producto;Unidades;Enviado\nMesa;12;true\nSilla;4;false\n");
        editor.ApplySpreadsheet(AuthoringSpreadsheet.Read(csv, 0, CancellationToken.None), "Ventas importadas", append: false);
        Require(editor.TableGrid.Items.Count == 2 && editor.TableGrid.Columns.Count == 3, "El CSV genera columnas y filas sin agente");
        Capture(editor, folder, "editor-tabla-importada", 1260, 900);
        editor.ApplySpreadsheet(AuthoringSpreadsheet.Read(csv, 0, CancellationToken.None), "", append: true);
        Require(editor.TableGrid.Items.Count == 4, "Un CSV con los mismos encabezados añade filas a la tabla sin reemplazar sus datos");

        string sampleFolder = Path.GetDirectoryName(interactive)!;
        string wav = Path.Combine(sampleFolder, "recursos", "cover-description.wav");
        string video = Path.Combine(sampleFolder, "..", "media", "ladera-solar.mp4");
        var image = Package.Open(interactive).Resources.First(entry => entry.Key.EndsWith(".png", StringComparison.Ordinal));
        string imageFile = Path.Combine(folder, "imagen-local.png");
        File.WriteAllBytes(imageFile, image.Value);
        editor.InsertLocalImage(imageFile);
        Require(editor.CanvasSelectedVisual.Children.OfType<Grid>().Single().Children.OfType<Thumb>().Count() == 1,
            "La imagen seleccionada muestra un tirador para dimensionarla");
        editor.ElementWidth.Text = "320";
        Click(editor.ApplyAttributes);
        editor.InsertEmbeddedMedia(wav, audio: true, "Narración", "Descripción de la ilustración.");
        editor.InsertEmbeddedMedia(video, audio: false, "Vídeo incluido", "Demostración.");
        string saved = Path.Combine(folder, "documento-caja-herramientas.dint");
        editor.SaveTo(saved, replace: File.Exists(saved));
        var package = Package.Open(saved);
        var blocks = package.Definition.Pages[1].Blocks;
        Require(blocks.Any(block => block is { Type: "text", Title: "Ventas del trimestre", Text: "Ventas del trimestre" }) &&
            blocks.Any(block => block is { Type: "table", Style: { MaxWidth: 640, Background: "#E8F1EA" } }) &&
            package.Definition.Datasets.Values.Any(data => data.Rows.Any(row => row.Values.Any(value =>
                value.ValueKind == System.Text.Json.JsonValueKind.Number && value.GetDecimal() == 26.5m))),
            "El encabezado, los valores de la tabla y los atributos se conservan al reabrir el documento");
        Require(blocks.Any(block => block is { Type: "image", Resource: not null, Style.MaxWidth: 320 }) &&
            blocks.Any(block => block is { Type: "audio", Resource: not null }) &&
            blocks.Single(block => block.Type == "video") is { Resource: { } path, Url: null } &&
            package.Resources[path].SequenceEqual(File.ReadAllBytes(video)), "El documento lleva la imagen, el WAV y el MP4 para uso desconectado");
        Require(DocumentPresentation.Version1Losses(package.Definition).Any(loss => loss.Contains("vídeo incrustado", StringComparison.Ordinal)),
            "La conversión a v1 informa de la incompatibilidad del vídeo incrustado");
        editor.Modes.SelectedItem = editor.PreviewMode;
        Require(editor.PreviewHost.Content is DocumentView mediaPreview &&
            Nodes(mediaPreview.ContentHost).OfType<DocumentVideo>().Any(),
            "La vista previa abre la página multimedia que se estaba editando");

        using var offline = new AuthoringView(saved, new AuthoringConnection());
        offline.CanvasPages.SelectedIndex = 1;
        var imageBlock = offline.CanvasAfter.Children.OfType<Button>().First(button => Nodes(button).OfType<Image>().Any());
        Click(imageBlock);
        Capture(offline, folder, "editor-diseno-imagen", 1216, 862);
        ResizeSelection(offline, -40);
        Require(double.TryParse(offline.ElementWidth.Text, out double resized) && resized >= 160 && resized < 320,
            "Arrastrar el tirador actualiza el ancho en las propiedades");
        Click(offline.UndoDraft);
        Require(offline.ElementWidth.Text == "320", "Deshacer recupera el ancho previo al arrastre");

        offline.AssistantButton.IsChecked = true;
        offline.AssistantButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, offline.AssistantButton));
        Capture(offline, folder, "editor-diseno-chat", 1216, 862);
        Require(offline.InsertImage.ActualWidth > 0 && offline.TableTool.ActualWidth > 0 && offline.AssistantPanel.Visibility == Visibility.Collapsed && offline.AssistantButton.Visibility == Visibility.Collapsed &&
            offline.CanvasSheet.ActualWidth >= 430 && offline.Outline.IsExpanded == false,
            "El editor no ofrece acciones de agente sin proveedor");

        Click(offline.AddPageTool);
        Click(offline.TableTool);
        Click(offline.MetricTool);
        Click(offline.InputTool);
        Click(offline.SelectorTool);
        Click(offline.ProgressTool);
        Click(offline.TabsTool);
        var addTab = offline.BlockSettings.Children.OfType<Button>().Single(button => Equals(button.Content, UiText.Get("AuthoringAddTab")));
        Click(addTab);
        Click(offline.CanvasParent);
        Click(offline.GroupTool);
        string controlsFile = Path.Combine(folder, "controles-interactivos.dint");
        offline.SaveTo(controlsFile, replace: File.Exists(controlsFile));
        var controls = Package.Open(controlsFile).Definition;
        var added = controls.Pages[^1].Blocks;
        Require(added.Any(block => block is { Type: "metric", Operation: "count" } &&
                    added.Any(table => table.Type == "table" && block.Table == table.Id)) &&
                added.Any(block => block is { Type: "input", InputKind: "text" }) &&
                added.Any(block => block is { Type: "selector", Options.Length: 2 }) &&
                added.Any(block => block is { Type: "progress", Value: 50 }) &&
                added.Any(block => block is { Type: "tabs", Blocks.Length: 3 }) &&
                added.Any(block => block.Type == "group"),
            "La barra permite crear todos los controles interactivos sin proveedor y guardarlos en el paquete");
    }

    private static void VerifyCanvasAuthoringWorkflow(string folder)
    {
        static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
        using var editor = new AuthoringView(null, new AuthoringConnection());
        Click(editor.AddPageTool);
        Click(editor.SectionTool);
        Require(editor.CanvasText.Visibility == Visibility.Visible && editor.CanvasParent.Visibility == Visibility.Visible,
            "Crear una sección deja escribir dentro sin retirar la sección del lienzo");
        editor.CanvasText.Selection.Text = "Ventas y operaciones\nSeguimiento anual";
        const int word = 6;
        editor.CanvasText.SelectOffsets(word, word);
        Format("PresentationBold");
        editor.CanvasText.SelectOffsets(0, 6);
        Format("PresentationItalic");
        Format("PresentationCode");
        Format("PresentationHighlight");
        var richRuns = Nodes(editor.CanvasText.Document).OfType<Run>().ToArray();
        Require(richRuns.Any(run => run is { Text: "Ventas", FontFamily.Source: "Consolas" } &&
                    run.FontWeight == FontWeights.Bold && run.FontStyle == FontStyles.Italic && run.Background is not null) &&
                richRuns.Any(run => run.Text.Contains("Seguimiento", StringComparison.Ordinal) && run.FontWeight != FontWeights.Bold),
            "La edición muestra el formato de la selección y del párrafo sin alterar los demás");
        editor.CanvasText.SelectOffsets(3, 3);
        editor.CanvasText.Selection.Text = "!";
        Capture(editor, folder, "lienzo-texto-formateado", 1216, 862);
        Click(editor.CanvasParent);
        editor.ElementWidth.Text = "520";
        Click(editor.ApplyAttributes);
        Capture(editor, folder, "lienzo-seccion-ancha", 1216, 862);
        var selectedSection = editor.CanvasSelectedVisual.Children.OfType<Grid>().Single().Children.OfType<StackPanel>().Single();
        Require(Math.Abs(selectedSection.ActualWidth - 520) <= 1,
            "La sección breve se dibuja al ancho solicitado");
        ResizeSelection(editor, -90);
        var width = double.Parse(editor.ElementWidth.Text, System.Globalization.CultureInfo.CurrentCulture);
        Capture(editor, folder, "lienzo-seccion-estrecha", 1216, 862);
        Click(editor.CanvasChildren);
        Capture(editor, folder, "lienzo-edicion-dentro-de-seccion", 1216, 862);
        Require(editor.CanvasSelection.ActualWidth <= width + 1 && Math.Abs(width - 340) <= 1,
            "El editor del contenido se ajusta al ancho que se acaba de dar a la sección");
        editor.Modes.SelectedItem = editor.PreviewMode;
        var preview = (DocumentView)editor.PreviewHost.Content;
        var sectionView = Nodes(preview.ContentHost).OfType<Expander>().Single();
        sectionView.IsExpanded = true;
        Capture(editor, folder, "lienzo-vista-previa-seccion", 1216, 862);
        Require(sectionView.ActualWidth <= width + 1 &&
            Nodes(sectionView).OfType<Run>().Any(run => run.FontFamily.Source == "Consolas" && run.Text.Contains('!')),
            "La vista previa abre la segunda página y limita la sección al ancho guardado");
        string saved = Path.Combine(folder, "flujo-editor.dint");
        editor.SaveTo(saved, replace: File.Exists(saved));
        var section = Package.Open(saved).Definition.Pages[1].Blocks.Single();
        Require(section.Style?.MaxWidth == width &&
            section.Blocks!.Single().Spans!.Any(span => span.Text.Contains('!') && span is { Bold: true, Code: true, Highlight: true }),
            "El ancho y las marcas de formato, incluidas las pulsaciones posteriores, se conservan al reabrir el paquete");

        void Format(string key) => Click(editor.RichTextActions.Children.OfType<Button>()
            .Single(button => Equals(button.Content, UiText.Get(key))));
    }

    private static void ResizeSelection(AuthoringView editor, double delta)
    {
        var grip = editor.CanvasSelectedVisual.Children.OfType<Grid>().Single().Children.OfType<Thumb>().Single();
        grip.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
        grip.RaiseEvent(new DragDeltaEventArgs(delta, 0) { RoutedEvent = Thumb.DragDeltaEvent });
        grip.RaiseEvent(new DragCompletedEventArgs(delta, 0, false) { RoutedEvent = Thumb.DragCompletedEvent });
    }

    private static void VerifyAdaptiveContainers(string folder)
    {
        Block group = new("group", Blocks:
        [
            new("text", Text: "Ventas, devoluciones y previsiones del próximo trimestre."),
            new("selector", Id: "periodo", Title: "Periodo de facturación y cobro pendiente",
                Options: [new("Todos", System.Text.Json.JsonSerializer.SerializeToElement<object?>(null))])
        ], Style: new(MaxWidth: 610, Layout: new(Columns: 2, MinimumWidth: 230, Gap: 10)));
        var document = new Document(Contract.Format, Contract.PresentationVersion, "Composición adaptable",
            [new("composicion", "Composición adaptable", [group])]);
        string source = Path.Combine(folder, "contenedor-adaptable.dint");
        using (var draft = AuthoringDraft.CreateBlank())
        {
            draft.Apply(document);
            draft.Save(source, replace: File.Exists(source));
        }
        using var editor = new AuthoringView(source, new AuthoringConnection());
        Require(editor.SelectDesignerBlock(0, 0), "Selecciona un grupo visible en el diseñador");
        Capture(editor, folder, "lienzo-grupo-en-columnas", 1216, 862);
        Require(ChildrenFit(Flow(editor.CanvasSelectedVisual), columns: 2), "El grupo ancho alinea sus dos columnas");
        ResizeSelection(editor, -125);
        Capture(editor, folder, "lienzo-grupo-reflujo", 1216, 862);
        Require(ChildrenFit(Flow(editor.CanvasSelectedVisual), columns: 1), "Al estrechar el grupo, sus elementos pasan a una columna y caben");
        editor.SaveTo(source, replace: true);
        Require(Package.Open(source).Definition.Pages[0].Blocks[0].Style?.MaxWidth == 360,
            "El ancho del grupo se conserva al volver a abrir el .dint");
        using var reader = new DocumentView();
        Require(reader.TryOpen(source), "El lector abre el grupo redimensionado");
        Capture(reader.Surface, folder, "lector-grupo-reflujo", 550, 780);
        Require(ChildrenFit(Flow(reader.ContentHost), columns: 1), "El lector mantiene los controles dentro del grupo a un ancho menor");

        static DocumentFlowPanel Flow(DependencyObject root) => Nodes(root).OfType<DocumentFlowPanel>().Single();
        static bool ChildrenFit(DocumentFlowPanel flow, int columns)
        {
            var first = (FrameworkElement)flow.Children[0];
            var second = (FrameworkElement)flow.Children[1];
            var firstOrigin = first.TranslatePoint(new Point(), flow);
            var secondOrigin = second.TranslatePoint(new Point(), flow);
            return firstOrigin.X + first.ActualWidth <= flow.ActualWidth + 1 &&
                secondOrigin.X + second.ActualWidth <= flow.ActualWidth + 1 &&
                (columns == 2 ? Math.Abs(firstOrigin.Y - secondOrigin.Y) <= 1 :
                    secondOrigin.Y >= firstOrigin.Y + first.ActualHeight);
        }
    }

    private static void VerifyDesignerPlacement(string folder)
    {
        static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
        using var editor = new AuthoringView(null, new AuthoringConnection());
        Click(editor.SectionTool);
        editor.CanvasText.Selection.Text = "Condiciones del servicio";
        Click(editor.CanvasParent);
        Capture(editor, folder, "disenador-seccion", 1216, 862);
        editor.DropToolAt(editor.GroupTool, CenterOfSelection(editor));
        Capture(editor, folder, "disenador-grupo", 1216, 862);
        Require(Nodes(editor.CanvasContents).OfType<TextBlock>().Any(label => label.Text == "Condiciones del servicio"),
            "La selección de un grupo conserva su sección y los bloques vecinos en el lienzo");
        editor.DropToolAt(editor.SelectorTool, CenterOfSelection(editor));
        Capture(editor, folder, "disenador-control-anidado", 1216, 862);
        string path = Path.Combine(folder, "disenador-colocacion.dint");
        editor.SaveTo(path, replace: File.Exists(path));
        Require(Package.Open(path).Definition.Pages[0].Blocks is
            [{ Type: "section", Blocks: [{ Type: "text", Text: "Condiciones del servicio" },
                { Type: "group", Blocks: [{ Type: "selector" }] }] }],
            "Soltar herramientas dentro de contenedores conserva la posición y la jerarquía en el .dint");

        static Point CenterOfSelection(AuthoringView view) => view.CanvasSelection.TranslatePoint(
            new Point(1, view.CanvasSelection.ActualHeight * .55), view.CanvasSheet);
    }

    private static async Task VerifyAuthoringAsync(string sample, string html, string folder)
    {
        using (var notices = typeof(AuthoringView).Assembly.GetManifestResourceStream("Dinter.AttachmentNotices.txt"))
        {
            Require(notices is not null, "El instalador incorpora las licencias de las bibliotecas de adjuntos");
        }
        string credentialTarget = $"Dinter/Verification/{Guid.NewGuid():N}";
        string fixtureKey = Guid.NewGuid().ToString("N");
        try
        {
            AuthoringCredentials.Save(credentialTarget, fixtureKey);
            Require(AuthoringCredentials.Read(credentialTarget) == fixtureKey, "Windows guarda y recupera una clave local de prueba");
        }
        finally { AuthoringCredentials.Delete(credentialTarget); }
        Require(AuthoringCredentials.Read(credentialTarget) is null, "Windows elimina la clave local de prueba");

        var connection = new AuthoringConnection();
        var dialog = new AuthoringConnectionWindow(connection);
        Require(dialog.Provider.Items.Cast<AuthoringServiceOption>().SequenceEqual(AuthoringServiceOption.All) &&
            dialog.Model.SelectedItem is AuthoringModel { Id.Length: 0 },
            "El diálogo ofrece el catálogo compartido y selección automática del modelo");
        Capture((FrameworkElement)dialog.Content, folder, "proveedores-es", 504, 374);
        dialog.Provider.SelectedItem = AuthoringServiceOption.For(CloudAuthoringService.OpenAI);
        Require(dialog.CloudSettings.Visibility == Visibility.Visible && dialog.LocalSettings.Visibility == Visibility.Collapsed &&
            dialog.ApiKey.Password.Length == 0, "El diálogo de nube mantiene la clave oculta al abrirse");
        Capture((FrameworkElement)dialog.Content, folder, "proveedores-api-es", 504, 455);
        dialog.ApiKey.Password = "test-provider";
        dialog.Provider.SelectedItem = AuthoringServiceOption.For(CloudAuthoringService.CompatibleChat);
        Require(dialog.CloudSettings.Visibility == Visibility.Visible && dialog.LocalSettings.Visibility == Visibility.Visible &&
            dialog.ForgetButton.Visibility == Visibility.Collapsed && dialog.ApiKey.Password.Length == 0,
            "El cambio a un servidor configurable borra la clave del proveedor anterior");
        dialog.Endpoint.Text = "https://first.example/v1";
        dialog.ApiKey.Password = "test-endpoint";
        dialog.Endpoint.Text = "https://second.example/v1";
        Require(dialog.ApiKey.Password.Length == 0 && dialog.Model.SelectedItem is AuthoringModel { Id.Length: 0 },
            "Al cambiar de servidor se restablecen la clave y la selección de modelo");
        dialog.Close();
        int settingsOpened = 0;
        Action? configure = null;
        var workspace = new MainWindow(connection, _ =>
        {
            settingsOpened++;
            configure?.Invoke();
            return configure is not null;
        });
        var tabs = (TabControl)workspace.Content;
        Capture(tabs, folder, "proveedor-pestana-vacia");
        var providerButton = workspace.ProviderButton;
        Require(providerButton.Visibility == Visibility.Collapsed, "La página de inicio mantiene la configuración dentro del editor");
        var editorButton = workspace.EditorButton;
        editorButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, editorButton));
        Require(providerButton.IsEnabled && providerButton.Visibility == Visibility.Visible &&
            Equals(providerButton.Content, "Proveedor de IA"), "El editor ofrece el acceso al proveedor");
        providerButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, providerButton));
        Require(settingsOpened == 1 && workspace.DocumentCount == 2 && connection.Provider is null,
            "La configuración se abre dentro del flujo de edición");
        Require(tabs.SelectedContent is AuthoringView blank && blank.SaveDraft.IsEnabled && !blank.Send.IsEnabled &&
            blank.Structure.Items.Count == 1 && blank.AddTextButton.IsEnabled &&
            blank.CanvasSelection.Visibility == Visibility.Collapsed && settingsOpened == 1,
            "El botón Editor abre un borrador editable desde el inicio sin proveedor");
        workspace.CloseActiveTab();
        Require(await workspace.OpenDocumentAsync(html) && workspace.ProviderButton.Visibility == Visibility.Collapsed, "El lector deja la configuración al editor");
        var choice = new AuthoringProviderChoice("Ollama", "http://127.0.0.1:11434", "prueba");
        var provider = new AuthoringStub();
        try { await connection.ConnectAsync(choice, new AuthoringStub(available: false), CancellationToken.None); }
        catch (HttpRequestException) { }
        Require(connection.Provider is null && workspace.ProviderButton.IsEnabled,
            "Una conexión fallida conserva el lector");
        var source = workspace.ActiveView;
        editorButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, editorButton));
        Require(tabs.Items.Count == 2 && tabs.SelectedContent is AuthoringView &&
            ReferenceEquals(((TabItem)tabs.Items[0]).Content, source), "El editor abre una pestaña sin proveedor");
        var editor = (AuthoringView)tabs.SelectedContent;
        Require(editor.AssistantPanel.Visibility == Visibility.Collapsed, "El asistente se puede mantener cerrado mientras se edita");
        editor.AssistantButton.IsChecked = true;
        editor.AssistantButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, editor.AssistantButton));
        Require(editor.AssistantPanel.Visibility == Visibility.Collapsed && editor.AgentCommands.Visibility==Visibility.Collapsed, "Sin proveedor no se ofrecen comandos");
        Require(settingsOpened == 1 && editor.SaveDraft.IsEnabled && !editor.Send.IsEnabled,
            "El acceso directo conserva la edición y limita solo el envío al proveedor");
        await connection.ConnectAsync(choice, provider, CancellationToken.None);
        editor.AssistantButton.IsChecked=true;
        editor.AssistantButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent,editor.AssistantButton));
        Require(editor.AssistantPanel.Visibility==Visibility.Visible && editor.AgentCommands.Children.Count==3,"Comandos del proveedor");
        string image = Path.Combine(folder, "muestra-solar.png");
        File.WriteAllBytes(image, Package.Open(sample).Resources.First(
            item => item.Key.EndsWith(".png", StringComparison.OrdinalIgnoreCase)).Value);
        var picker = AuthoringView.CreateAttachmentDialog(images: false);
        var imagePicker = AuthoringView.CreateAttachmentDialog(images: true);
        Require(picker.Multiselect && picker.Filter.EndsWith("|" + string.Join(';', AuthoringAttachment.DocumentPatterns), StringComparison.Ordinal) &&
            imagePicker.Multiselect && imagePicker.Filter.EndsWith("|*.png;*.jpg;*.jpeg", StringComparison.Ordinal),
            "El editor muestra un selector de documentos y otro de imágenes, ambos con selección múltiple");
        string pdf = AuthoringDocumentFixtures.WritePdf(Path.Combine(folder, "inspeccion.pdf"));
        string word = AuthoringDocumentFixtures.WriteWord(Path.Combine(folder, "instrucciones.docx"));
        await editor.AddAttachmentsAsync([pdf, word], imagesOnly: false);
        await editor.AddAttachmentsAsync([image], imagesOnly: true);
        Require(editor.Attachments.Items.Count == 3 && workspace.ProviderButton.IsEnabled &&
            editor.ShareImages.Visibility == Visibility.Collapsed && editor.ImageSharingHint.Visibility == Visibility.Visible,
            "El editor adjunta PDF y Word y muestra el cambio de proveedor");
        Require(editor.Send.IsEnabled && editor.Prompt.Text.Contains("HTML", StringComparison.Ordinal),
            "Importación de HTML prepara la primera consulta");
        await editor.SendAsync();
        Require(editor.ProposalActions.Visibility == Visibility.Visible && provider.SawSource,
            "El modelo simulado recibe los enlaces del HTML y devuelve una propuesta para revisar");
        editor.ApplyProposalButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, editor.ApplyProposalButton));
        Require(editor.EditorStatus.Text.StartsWith("Borrador validado", StringComparison.Ordinal), "El usuario aplica la propuesta al mismo borrador");

        var delayed = new TaskCompletionSource<AuthoringReply>();
        CancellationToken previousTurn = default;
        await connection.ConnectAsync(choice, new TurnStub((_, token) =>
        {
            previousTurn = token;
            return delayed.Task;
        }), CancellationToken.None);
        editor.Prompt.Text = "Consulta en curso";
        int chatMessages = editor.ChatMessages.Children.Count;
        var pending = editor.SendAsync();
        for (int wait = 0; wait < 200 && !previousTurn.CanBeCanceled && !pending.IsCompleted; wait++) await Task.Delay(10);
        Require(workspace.ProviderButton.IsEnabled && previousTurn.CanBeCanceled && !pending.IsCompleted &&
            editor.ChatActivity.Visibility == Visibility.Visible && editor.ChatActivityText.Text == UiText.Get("AuthoringWaiting"),
            "El acceso al proveedor sigue visible mientras se genera una respuesta");
        Capture(tabs, folder, "chat-esperando-proveedor");
        var next = new TurnStub((turn, _) =>
        {
            Require(turn.History.Count == 0 && turn.Message == "Consulta siguiente" &&
                turn.Context.GetProperty("draft").GetProperty("title").GetString() == "Guía de mantenimiento solar" &&
                turn.Context.GetProperty("files").GetArrayLength() == 3,
                "La consulta usa el nuevo proveedor con el borrador y los adjuntos conservados");
            return Task.FromResult(new AuthoringReply("Respuesta del nuevo proveedor.", null));
        }) { SupportsImageInput = true };
        configure = () => connection.ConnectAsync(new("OpenAI", "", "prueba-api", CloudAuthoringService.OpenAI),
            next, CancellationToken.None).GetAwaiter().GetResult();
        workspace.SwitchTab(-1);
        var changing = workspace.ShowProviderSettingsAsync();
        Require(settingsOpened == 1 && !changing.IsCompleted && !previousTurn.IsCancellationRequested &&
            ReferenceEquals(workspace.ActiveView, source),
            "Pedir el cambio desde el lector espera a que el editor termine la consulta");
        delayed.SetResult(new("Respuesta del proveedor anterior.", null));
        await pending;
        Require(await changing && settingsOpened == 2 && !previousTurn.IsCancellationRequested &&
            editor.Prompt.Text.Length == 0 && editor.ChatMessages.Children.Count == chatMessages + 2 &&
            editor.ProviderLabel.Text.Contains("OpenAI", StringComparison.Ordinal),
            "La respuesta queda en el chat y el cambio se aplica después");
        workspace.SwitchTab(1);
        editor.Prompt.Text = "Consulta siguiente";
        await editor.SendAsync();
        Require(editor.Prompt.Text.Length == 0, "El nuevo proveedor responde en la misma pestaña");
        editor.Modes.SelectedItem = editor.ManifestMode;
        string manifest = editor.ManifestText.Text;
        editor.ManifestText.Text = "{";
        editor.Modes.SelectedItem = editor.ContentMode;
        Require(ReferenceEquals(editor.Modes.SelectedItem, editor.ManifestMode) && editor.ManifestText.Text == "{",
            "Un manifiesto inválido conserva la pestaña y los cambios pendientes");
        editor.ManifestText.Text = manifest;
        editor.Modes.SelectedItem = editor.ContentMode;
        Require(ReferenceEquals(editor.Modes.SelectedItem, editor.ContentMode), "El cambio de pestaña continúa al corregir el manifiesto");
        editor.ItemTitle.Text = "Guía de mantenimiento · revisión";
        workspace.SwitchTab(-1);
        Require(ReferenceEquals(workspace.ActiveView, source), "Cambiar al lector conserva su pestaña");
        workspace.SwitchTab(1);
        Require(ReferenceEquals(tabs.SelectedContent, editor) && editor.ItemTitle.Text == "Guía de mantenimiento · revisión",
            "Volver al editor conserva el borrador y la edición pendiente");
        string output = Path.Combine(folder, "guia-editada.dint");
        editor.SaveTo(output, replace: File.Exists(output));
        var saved = Package.Open(output);
        Require(saved.Definition.Title == editor.ItemTitle.Text && saved.Resources.Count == 1 &&
            saved.Definition.Pages[0].Blocks.Count(block => block.Type == "link") == 2,
            "Guardar conserva la edición y la imagen empaquetada");
        editor.Modes.SelectedItem = editor.PreviewMode;
        var view = (DocumentView)editor.PreviewHost.Content;
        Capture(tabs, folder, "editor-pestana-es");
        Capture(editor, folder, "editor-es");
        var dragData = new System.Windows.DataObject(DataFormats.FileDrop, new[] { html, image });
        var drop = (DragEventArgs)Activator.CreateInstance(typeof(DragEventArgs), BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null, args: [dragData, DragDropKeyStates.None, DragDropEffects.Copy, editor.Prompt, new Point()], culture: null)!;
        drop.RoutedEvent = DragDrop.PreviewDropEvent;
        editor.Prompt.RaiseEvent(drop);
        for (int attempt = 0; editor.CancelRequest.IsEnabled && attempt < 250; attempt++)
            await Task.Delay(20);
        var dropped = editor.Attachments.Items.Cast<AuthoringAttachment>().ToArray();
        Require(drop.Handled && dropped.Any(item => item.Name == Path.GetFileName(html)) &&
            dropped.Count(item => item.Image is not null) == 2,
            "Soltar documentos e imágenes juntos los adjunta al borrador");
        var link = Nodes(view.ContentHost).OfType<Button>().Single(button => Equals(button.Content, "Inspección de la planta"));
        link.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, link));
        Capture(editor, folder, "editor-preview-es");
        Require(Nodes(view.ContentHost).OfType<Image>().Any(picture => picture.Source?.Width > 0),
            "El enlace interno llega a una página con la imagen local");
        Require(await workspace.OpenDocumentAsync(output) && tabs.Items.Count == 3 && tabs.SelectedContent is DocumentView,
            "Abrir otro documento con el editor seleccionado usa una pestaña de lectura");
        var savedReader = workspace.ActiveView;
        editorButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, editorButton));
        Require(tabs.SelectedContent is AuthoringView reopened && reopened.ItemTitle.Text == saved.Definition.Title,
            "Reabrir el borrador guardado en otra pestaña de edición");
        workspace.CloseActiveTab();
        Require(tabs.Items.Count == 3 && ReferenceEquals(workspace.ActiveView, savedReader), "Cerrar la pestaña devuelve el foco al lector");
        editor.ShareImages.IsChecked = true;
        Require(editor.Attachments.Items.Cast<AuthoringAttachment>().Any(item => item.IsImage) &&
            editor.ShareImages.IsEnabled && editor.ShareImages.IsChecked == true,
            "El borrador anterior tiene imágenes y permiso activo para compartirlas");
        editor.Prompt.Text = "Instrucciones privadas del documento anterior";
        editor.Open(output);
        Require(editor.Prompt.Text.Length == 0 && editor.ChatMessages.Children.Count == 0 &&
            editor.Attachments.Items.Count == 0 && editor.ShareImages.IsChecked != true,
            "Cambiar de documento descarta el mensaje sin enviar y los adjuntos anteriores");
        connection.Invalidate(next);
        Require(!editor.Send.IsEnabled && workspace.ProviderButton.IsEnabled && editor.SaveDraft.IsEnabled,
            "La desconexión conserva el guardado y devuelve el lector a su estado inicial");
        workspace.Close();
    }

    private sealed class TurnStub(Func<AuthoringTurn, CancellationToken, Task<AuthoringReply>> generate) : IAuthoringProvider
    {
        public Task ConnectAsync(CancellationToken token) => Task.CompletedTask;
        public bool SupportsImageInput { get; init; }
        public Task<AuthoringReply> GenerateAsync(AuthoringTurn turn, CancellationToken token) => generate(turn, token);
    }

    private sealed class AuthoringStub(bool available = true) : IAuthoringProvider
    {
        public bool SawSource { get; private set; }

        public Task ConnectAsync(CancellationToken token) => available ? Task.CompletedTask :
            Task.FromException(new HttpRequestException("Proveedor de prueba no disponible."));

        public Task<AuthoringReply> GenerateAsync(AuthoringTurn turn, CancellationToken token)
        {
            SawSource = turn.Context.GetProperty("source").GetProperty("Text").GetString()!
                .Contains("href=\"#inspeccion\"", StringComparison.Ordinal);
            Require(turn.Images.Count == 0, "La incrustación local no envía la imagen al modelo");
            var files = turn.Context.GetProperty("files").EnumerateArray().ToArray();
            string resource = files.Single(file => file.GetProperty("Resource").ValueKind == System.Text.Json.JsonValueKind.String)
                .GetProperty("Resource").GetString()!;
            var texts = files.Select(file => file.GetProperty("Text").GetString() ?? "").ToArray();
            Require(texts.Any(text => text.Contains(AuthoringDocumentFixtures.PdfText, StringComparison.Ordinal)) &&
                texts.Any(text => text.Contains(AuthoringDocumentFixtures.WordText, StringComparison.Ordinal)),
                "La consulta incluye el texto extraído del PDF y de Word");
            var document = new Document(Contract.Format, Contract.Version, "Guía de mantenimiento solar",
            [
                new Documentos.Page("contenido", "Índice",
                    [new Block("link", Title: "Inspección de la planta", Page: "inspeccion"),
                        new Block("link", Title: "Registro de incidencias", Page: "registro")]),
                new Documentos.Page("inspeccion", "Inspección de la planta",
                    [new Block("text", Text: "Revisa el estado de los paneles y anota cualquier daño visible."),
                        new Block("text", Text: "• Comprueba el estado de la superficie.\n• Revisa si hay objetos que proyecten sombra."),
                        new Block("image", Text: "Planta solar de ejemplo", Resource: resource)]),
                new Documentos.Page("registro", "Registro de incidencias",
                    [new Block("text", Text: "Registra la fecha, el sector y el hallazgo en la ficha de mantenimiento."),
                        new Block("section", Title: "Ejemplo de registro",
                            Blocks: [new Block("text", Text: "Sector Sur 1. Sombra al final de la tarde. Revisar la vegetación.")])])
            ]);
            return Task.FromResult(new AuthoringReply("He preparado el índice y la imagen local.", document));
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
            using (var registration = account.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\DinterRelease"))
                Require(registration?.GetValue("DisplayVersion") as string == DinterProduct.Version,
                    "Windows registra la versión completa del producto instalado.");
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
