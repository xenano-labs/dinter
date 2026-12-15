using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Documentos.Viewer;

internal static class Verification
{
    internal static async Task<int> RunAsync(string first, string second, string output, string? htmlExample, string? videoDocument)
    {
        Directory.CreateDirectory(output);
        string log = Path.Combine(output, "resultado.txt");
        try
        {
            string[] original = [Hash(first), Hash(second)];
            var outgoing = new List<string>();
            string saveAs = Path.Combine(output, "importado.dint");
            string? selected = null;
            int savePrompts = 0;
            var window = new DocumentView(outgoing.Add, _ => selected, _ => { savePrompts++; return saveAs; });
            string[] filters = DocumentView.CreateOpenDialog().Filter.Split('|');
            Require(filters[1] == "*.dint;*.dinter;*.html;*.htm" &&
                DocumentView.CreateOpenDialog(htmlOnly: true).Filter.Split('|')[1] == "*.html;*.htm",
                "Filtros de los selectores de archivos");
            Require(window.AllowDrop && !await window.OpenDroppedDocumentAsync(FileDrop("ignorar.txt")) &&
                !await window.OpenDroppedDocumentAsync(FileDrop(first, second)), "Arrastre de archivos compatibles de uno en uno");
            Capture(window, output, "inicio", 1200, 800);
            Require(await window.OpenDroppedDocumentAsync(FileDrop(first)), "Apertura de .dint desde un arrastre");
            Require(TextIs(window.ContentHost, "6") && TextIs(window.ContentHost, "150 ms"), "Indicadores iniciales");
            Capture(window, output, "resultados", 1200, 800);

            var selection = Tagged<ComboBox>(window.ContentHost, "condicion");
            selection.SelectedIndex = 1;
            Require(TextIs(window.ContentHost, "3") && TextIs(window.ContentHost, "110 ms"), "Filtro y recálculo");
            Require(RowTitles(window, "ejecuciones").SequenceEqual(["Serie A01", "Serie A02", "Serie A03"]), "Filtrado de tabla");
            Tagged<ComboBox>(window.ContentHost, "orden-ejecuciones").SelectedIndex = 6;
            Require(RowTitles(window, "ejecuciones").SequenceEqual(["Serie A03", "Serie A02", "Serie A01"]), "Orden numérico");
            Capture(window, output, "filtro", 890, 720);

            foreach (CheckBox checkbox in Nodes(window.ContentHost).OfType<CheckBox>().Take(2))
            {
                checkbox.IsChecked = true;
                Click(checkbox);
            }
            Click(ButtonNamed(window.ContentHost, "Comparar (2)"));
            Require(TextIs(window.ContentHost, "Comparación") && TextIs(window.ContentHost, "Serie A03") &&
                TextIs(window.ContentHost, "Serie A02") && !TextIs(window.ContentHost, "Serie A01"), "Comparación de la selección");
            Capture(window, output, "comparacion", 1200, 800);
            Click(ButtonNamed(window.ContentHost, "Ver detalle"));
            Require(TextIs(window.ContentHost, "Serie A02") && !TextIs(window.ContentHost, "Serie A03"), "Detalle individual");
            Capture(window, output, "detalle", 1200, 800);
            Click(ButtonNamed(window.ContentHost, "Volver"));
            Click(ButtonNamed(window.ContentHost, "Volver"));
            Require(TextIs(window.ContentHost, "110 ms") && ButtonNamed(window.ContentHost, "Comparar (2)").IsEnabled,
                "Restauración de filtros, orden y comparación");

            Click(ButtonNamed(window.ContentHost, "Ver método y criterios"));
            var section = Tagged<Expander>(window.ContentHost, "repetibilidad");
            Require(!section.IsExpanded, "Sección plegada inicialmente");
            section.IsExpanded = true;
            Capture(window, output, "seccion", 1200, 800);
            Click(ButtonNamed(window.ContentHost, "Volver"));
            selection.SelectedIndex = 3;
            Require(TextIs(window.ContentHost, "0") && TextIs(window.ContentHost, "No hay resultados con esta selección."),
                "Estado sin datos al volver de un enlace");
            Click(ButtonNamed(window.Navigation, "Buscar en el documento"));
            Tagged<TextBox>(window.ContentHost, "busqueda").Text = "calibracion";
            Require(TextIs(window.ContentHost, "1 coincidencia"), "Búsqueda en datos sin tildes");
            Click(ButtonNamed(window.ContentHost, "Ir a la coincidencia"));
            Require(TextIs(window.ContentHost, "Serie A03"), "Navegación a una coincidencia");

            Require(window.TryOpen(second), "Apertura de un segundo dominio");
            Require(TextIs(window.ContentHost, "302"), "Suma inicial");
            Tagged<ComboBox>(window.ContentHost, "estado").SelectedIndex = 2;
            Require(TextIs(window.ContentHost, "110"), "Suma filtrada");
            Click(ButtonNamed(window.Navigation, "Flujo de expedición"));
            Capture(window, output, "recurso", 1200, 800);
            Require(Nodes(window.ContentHost).OfType<Image>().Any(image => image.Source?.Width > 0) &&
                ButtonNamed(window.ContentHost, "Consultar información sobre trazabilidad (GS1)").IsEnabled,
                "Recurso local decodificado y enlace explícito visible");
            Require(outgoing.Count == 0, "Los enlaces externos esperan una acción");
            window.ConfirmLink = _ => false;
            Click(ButtonNamed(window.ContentHost, "Consultar información sobre trazabilidad (GS1)"));
            Require(outgoing.Count == 0, "Cancelar conserva el documento sin abrir la web");
            window.ConfirmLink = destination => destination.Address.IdnHost == "www.gs1.org";
            Click(ButtonNamed(window.ContentHost, "Consultar información sobre trazabilidad (GS1)"));
            Require(outgoing.SequenceEqual(["https://www.gs1.org/standards/traceability"]), "Destino externo al pulsar");

            string sourceHtml = Path.Combine(output, "origen.html");
            File.WriteAllText(Path.Combine(output, "muestra.css"), "@charset \"UTF-8\"; h1 { font-size: 32px }");
            File.WriteAllBytes(Path.Combine(output, "imagen.png"), Package.Open(second).Resources.Values.First());
            File.WriteAllText(sourceHtml, """
                <!doctype html><meta charset="utf-8"><title>Documento importado</title>
                <link rel="stylesheet" href="muestra.css">
                <style>body { color: red } h1 { color: red } .principal { color: blue }
                #cabecera { color: #245c83 !important }</style><script>NO_EJECUTAR()</script>
                <h1 id="cabecera" class="principal" style="color: green">Importación</h1>
                <p>Un párrafo con <strong>énfasis</strong> y un <a href="https://example.com/">enlace</a>.</p>
                <details><summary>Observaciones</summary><p>Texto plegable</p></details>
                <table><caption>Registros</caption><thead><tr><th>Referencia</th><th>Estado</th></tr></thead>
                <tbody><tr><td>A-1</td><td>Disponible</td></tr><tr><td>A-2</td><td>En revisión</td></tr></tbody></table>
                <img alt="Diagrama local" src="imagen.png">
                <img alt="Imagen remota" src="https://example.com/no.png">
                <p><a href="javascript:void(0)">Enlace no admitido</a></p>
                """);
            string sourceHash = Hash(sourceHtml);
            if (File.Exists(saveAs)) File.Delete(saveAs);
            selected = sourceHtml;
            Click(window.OpenButton);
            await WaitUntilAsync(() => window.OpenButton.IsEnabled);
            Require(Hash(sourceHtml) == sourceHash && savePrompts == 0 && !File.Exists(saveAs) &&
                window.ConversionNotes.Visibility == Visibility.Visible && !window.ConversionNotes.IsExpanded,
                "Apertura de HTML desde Abrir documento sin pedir guardado ni escribir un archivo");
            Require(RowTitles(window, "tabla-1").SequenceEqual(["A-1", "A-2"]) &&
                TextIs(window.ContentHost, "Un párrafo con énfasis y un enlace.") &&
                !TextIs(window.ContentHost, "NO_EJECUTAR()"), "Tabla y texto importados");
            TextBlock heading = Nodes(window.ContentHost).OfType<TextBlock>().Single(text => text.Text == "Importación");
            Require(heading.FontSize == 32 && heading.Foreground is SolidColorBrush headingColor &&
                headingColor.Color == Color.FromRgb(0x24, 0x5C, 0x83), "CSS por selector, estilo en línea e !important");
            Require(Nodes(window.ContentHost).OfType<Expander>().Any(expander => !expander.IsExpanded) &&
                Nodes(window.ContentHost).OfType<Image>().Any(image => image.Source?.Width > 0),
                "Sección plegable e imagen importadas");
            Capture(window, output, "html-importado", 1200, 800);
            string alternativeSource = Path.Combine(output, "arrastrado.HTM");
            File.Copy(sourceHtml, alternativeSource, true);
            Require(await window.OpenDroppedDocumentAsync(FileDrop(alternativeSource)) &&
                window.SidebarTitle.Text == "Documento importado" && savePrompts == 0 && !File.Exists(saveAs),
                "Apertura directa de .htm arrastrado");
            Click(window.PublishButton);
            await WaitUntilAsync(() => window.PublishButton.IsEnabled);
            Require(savePrompts == 1 && Package.Open(saveAs).Resources.Count == 1 &&
                window.StatusText.Text == "Guardado como importado.dint", "Guardado solo bajo petición explícita");

            if (htmlExample is not null)
            {
                selected = htmlExample;
                string exampleHash = Hash(htmlExample);
                var existing = Directory.GetFiles(Path.GetDirectoryName(htmlExample)!, "*.dint").Order().ToArray();
                var fromWelcome = new DocumentView(outgoing.Add, _ => selected, _ => { savePrompts++; return saveAs; });
                Click(ButtonNamed(fromWelcome.ContentHost, "Elegir documento"));
                await WaitUntilAsync(() => fromWelcome.OpenButton.IsEnabled);
                Require(TextIs(fromWelcome.ContentHost, "Observación de una flor") &&
                    Hash(htmlExample) == exampleHash && savePrompts == 1, "Apertura del HTML de prueba desde Elegir documento");
                Require(await window.OpenDroppedDocumentAsync(FileDrop(htmlExample)) &&
                    TextIs(window.ContentHost, "Observación de una flor") && savePrompts == 1 &&
                    existing.SequenceEqual(Directory.GetFiles(Path.GetDirectoryName(htmlExample)!, "*.dint").Order()),
                    "Arrastre del HTML de prueba sin publicación ni segundo diálogo");
                VerifyVideoPresent(fromWelcome);
                Require(Nodes(fromWelcome.ContentHost).OfType<Border>().Any(border =>
                    border.Background is SolidColorBrush fill && fill.Color == Color.FromRgb(0x19, 0x27, 0x43)) &&
                    Nodes(fromWelcome.ContentHost).OfType<Border>().Any(border =>
                    border.Background is SolidColorBrush fill && fill.Color == Color.FromRgb(0xDE, 0xF2, 0xEE)),
                    "Fondos originales de la cabecera y la tabla");
                Require(TextIs(fromWelcome.ContentHost, "28 s"), "Total del HTML trasladado a un indicador nativo");
                Tagged<ComboBox>(fromWelcome.ContentHost, "tabla-1-filtro-1").SelectedIndex = 2;
                Require(RowTitles(fromWelcome, "tabla-1").SequenceEqual(["A-02"]) && TextIs(fromWelcome.ContentHost, "13 s"),
                    "El selector HTML filtra las filas y recalcula el total sin ejecutar JavaScript");
                Tagged<ComboBox>(fromWelcome.ContentHost, "tabla-1-filtro-1").SelectedIndex = 0;
                Tagged<TextBox>(fromWelcome.ContentHost, "buscar-tabla-1").Text = "detalle";
                Require(RowTitles(fromWelcome, "tabla-1").SequenceEqual(["A-03"]) && TextIs(fromWelcome.ContentHost, "7 s"),
                    "La búsqueda de tabla recalcula el indicador");
                Tagged<TextBox>(fromWelcome.ContentHost, "buscar-tabla-1").Text = "";
                Tagged<ComboBox>(fromWelcome.ContentHost, "orden-tabla-1").SelectedIndex = 8;
                Require(RowTitles(fromWelcome, "tabla-1").SequenceEqual(["A-02", "A-01", "A-03"]), "Orden numérico importado");
                Capture(fromWelcome, output, "prueba-html-abierta", 1200, 1050);
                fromWelcome.Scroll.ScrollToVerticalOffset(760);
                Capture(fromWelcome, output, "prueba-html-analisis", 1200, 900);
                saveAs = Path.Combine(output, "Prueba-Dinter-con-estilos.dint");
                if (File.Exists(saveAs)) File.Delete(saveAs);
                Click(fromWelcome.PublishButton);
                await WaitUntilAsync(() => fromWelcome.PublishButton.IsEnabled);
                Require(savePrompts == 2 && await window.OpenDocumentAsync(saveAs) &&
                    TextIs(window.ContentHost, "28 s") && RowTitles(window, "tabla-1").Length == 3,
                    "El .dint conserva estilos y controles, y reabre con sus valores iniciales");
                Require(Nodes(window.ContentHost).OfType<Border>().Any(border =>
                        border.Background is SolidColorBrush fill && fill.Color == Color.FromRgb(0x19, 0x27, 0x43)) &&
                    Nodes(window.ContentHost).OfType<DocumentVideo>().Count() == 1, "Estilos y vídeo conservados tras publicar");
            }
            if (videoDocument is not null)
            {
                string originalVideo = Hash(videoDocument);
                Require(await window.OpenDocumentAsync(videoDocument) && TextIs(window.ContentHost, "28 s"),
                    "Apertura del .dint corregido y conservación de sus datos");
                Capture(window, output, "dinter-con-video", 1200, 800);
                VerifyVideoPresent(window);
                Nodes(window.ContentHost).OfType<ComboBox>().First().SelectedIndex = 2;
                Require(TextIs(window.ContentHost, "13 s") && originalVideo == Hash(videoDocument),
                    "El filtro y el recálculo del documento siguen funcionando");
            }
            await VerifyVideoTransferAsync(output);
            await VerifyCommonControlsAsync(window, output);

            string bad = Path.Combine(output, "invalido.dint");
            File.WriteAllText(bad, "Este fichero no es un paquete.");
            Require(!window.TryOpen(bad) && window.Banner.Visibility == Visibility.Visible, "Rechazo visible de un paquete inválido");
            Require(original.SequenceEqual(new[] { Hash(first), Hash(second) }), "Archivos originales intactos");

            string process = Environment.ProcessPath!;
            var setup = (FrameworkElement)Installer.SetupWindow(process).Content;
            Require(ButtonNamed(setup, "Instalar").IsEnabled, "Pantalla de instalación");
            Capture(setup, output, "instalador", 565, 225);
            string install = Path.Combine(output, "instalacion aislada");
            Directory.CreateDirectory(install);
            string previous = Path.Combine(install, Installer.ViewerName);
            File.WriteAllText(previous, "Ejecutable de una instalación anterior");
            string? warning = null;
            using (var running = new FileStream(previous, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                try { Installer.CopyViewer(process, install); }
                catch (Installer.ViewerInUseException error) { warning = error.Message; }
            }
            Require(warning == "Dinter está en uso. Cierra el visor y vuelve a pulsar «Instalar»." &&
                File.ReadAllText(previous) == "Ejecutable de una instalación anterior", "Aviso si el visor está en uso");
            string copy = Installer.CopyViewer(process, install);
            Require(Hash(copy) == Hash(process) && Installer.OpenCommand(copy) == $"\"{copy}\" \"%1\"", "Copia y comando de asociación");
            File.WriteAllText(log, "OK · abrir, filtrar, recalcular, ordenar, comparar, leer detalles, navegar, buscar, plegar, " +
                "imagen local, entrega de enlace por acción explícita, segundo documento, errores de lectura, " +
                "HTML abierto sin guardado automático, estilos CSS en controles nativos, filtro, búsqueda y recálculo importados, " +
                "reproductor nativo y transporte MP4, Grid y Flexbox, pestañas, barras de progreso, texto enriquecido, " +
                "guardado explícito, integridad SHA-256, " +
                "aviso por bloqueo del visor y reintento tras liberar el archivo.");
            return 0;
        }
        catch (Exception error)
        {
            File.WriteAllText(log, error.ToString());
            return 1;
        }
    }

    private static System.Windows.DataObject FileDrop(params string[] paths) => new(DataFormats.FileDrop, paths);

    private static DocumentVideo VerifyVideoPresent(DocumentView window)
    {
        var video = Nodes(window.ContentHost).OfType<DocumentVideo>().Single();
        var media = Nodes(video).OfType<MediaElement>().Single();
        Require(media.Source is null, "El vídeo no se carga antes de pulsar Reproducir");
        Require(ButtonNamed(video, "Reproducir").IsEnabled && Nodes(video).OfType<Slider>().Any(),
            "Controles del reproductor en el documento");
        return video;
    }

    private static async Task VerifyVideoTransferAsync(string output)
    {
        string fixture = Path.Combine(output, "mp4-de-prueba.mp4");
        byte[] content = File.Exists(fixture) ? await File.ReadAllBytesAsync(fixture) :
            [0, 0, 0, 16, (byte)'f', (byte)'t', (byte)'y', (byte)'p', 0, 0, 0, 0, 0, 0, 0, 0];
        int requests = 0;
        using var client = new HttpClient(new StubHttp(request =>
        {
            requests++;
            if (request.RequestUri!.Host == "developer.mozilla.org")
                return new HttpResponseMessage(HttpStatusCode.Redirect)
                {
                    Headers = { Location = new Uri("https://cdn.example.test/video.mp4") }
                };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) };
        }));
        var video = new DocumentVideo(new Block("video", Title: "Video",
            Url: "https://developer.mozilla.org/shared-assets/videos/flower.mp4"),
            (source, token) => VideoTransfer.DownloadAsync(source, token, client, output));
        var media = Nodes(video).OfType<MediaElement>().Single();
        Click(ButtonNamed(video, "▶"));
        await WaitUntilAsync(() => media.Source is not null);
        Require(requests == 2 && media.Source is { IsFile: true } &&
            File.ReadAllBytes(media.Source.LocalPath).SequenceEqual(content),
            "Un clic en el botón central descarga el MP4 y lo entrega al reproductor");
        media.RaiseEvent(new RoutedEventArgs(MediaElement.MediaOpenedEvent));
        Click(ButtonNamed(video, "Pausar"));
        Require(ButtonNamed(video, "Reproducir").IsEnabled, "Pausa tras apertura automática del vídeo");
        video.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
        using var insecure = new HttpClient(new StubHttp(_ => new HttpResponseMessage(HttpStatusCode.Redirect)
            { Headers = { Location = new Uri("http://example.test/video.mp4") } }));
        try
        {
            await VideoTransfer.DownloadAsync(new Uri("https://example.test/video.mp4"), CancellationToken.None, insecure, output);
            throw new InvalidOperationException("La descarga aceptó una redirección sin HTTPS.");
        }
        catch (InvalidDataException) { }
    }

    private sealed class StubHttp(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }

    private static async Task VerifyCommonControlsAsync(DocumentView window, string output)
    {
        string source = Path.Combine(output, "Controles-Dinter.html");
        string exported = Path.ChangeExtension(source, ".dint");
        File.WriteAllText(source, """
            <!doctype html><meta charset="utf-8"><title>Controles de un informe</title>
            <style>
            .tarjetas {display:grid;grid-template-columns:repeat(2,minmax(140px,1fr));gap:16px}
            .tarjetas > div {background:#E4EEF8;padding:12px;border-radius:8px}
            .indicadores {display:flex;flex-flow:row wrap;gap:12px}
            </style>
            <h1>Controles de un informe</h1>
            <div class="tarjetas">
              <div><h2>Producción</h2><p>18 lotes revisados</p></div>
              <div><h2>Calidad</h2><p>Dos incidencias pendientes</p></div>
              <div><h2>Entrega</h2><p>Próximo control el lunes</p></div>
            </div>
            <div role="tablist">
              <button role="tab" aria-controls="resumen" aria-selected="true">Resumen</button>
              <button role="tab" aria-controls="seguimiento" aria-selected="false">Seguimiento</button>
            </div>
            <section id="resumen" role="tabpanel">
              <p>Resultado <strong>prioritario</strong> y <mark>revisado</mark>.</p>
            </section>
            <section id="seguimiento" role="tabpanel" hidden>
              <p>El segundo panel conserva su propio contenido.</p>
              <div class="indicadores">
                <progress value="60" max="100" aria-label="Inspecciones"></progress>
                <meter min="0" max="10" value="8" aria-label="Calidad"></meter>
              </div>
              <details open><summary>Notas del turno</summary><p>La sección empieza abierta.</p></details>
            </section>
            """);
        Require(await window.OpenDocumentAsync(source), "Importación del ejemplo de controles habituales");
        var tabs = Nodes(window.ContentHost).OfType<TabControl>().Single();
        Require(tabs.SelectedIndex == 0 && tabs.Items.Count == 2, "Pestañas ARIA al abrir");
        var first = (TabItem)tabs.Items[0];
        Require(Nodes(first).OfType<TextBlock>().Any(text =>
                text.Inlines.OfType<System.Windows.Documents.Run>().Any(run => run.Text == "prioritario" && run.FontWeight == FontWeights.Bold)),
            "Negrita dentro de un párrafo");
        tabs.SelectedIndex = 1;
        var second = (TabItem)tabs.Items[1];
        Require(TextIs(second, "El segundo panel conserva su propio contenido.") &&
            Nodes(second).OfType<ProgressBar>().Select(bar => bar.Value).SequenceEqual([60d, 8d]) &&
            Nodes(second).OfType<Expander>().Any(section => section.IsExpanded), "Cambio de pestaña, indicadores y sección abierta");
        Capture(window, output, "controles-nativos", 1200, 850);
        var grid = Nodes(window.ContentHost).OfType<DocumentFlowPanel>().First();
        Point start = grid.Children[0].TranslatePoint(new Point(), grid);
        Point other = grid.Children[1].TranslatePoint(new Point(), grid);
        Point next = grid.Children[2].TranslatePoint(new Point(), grid);
        Require(other.X > start.X && other.Y == start.Y && next.Y > start.Y, "Grid distribuido en dos columnas visibles");
        grid.Measure(new Size(230, double.PositiveInfinity));
        grid.Arrange(new Rect(0, 0, 230, grid.DesiredSize.Height));
        Require(grid.Children[1].TranslatePoint(new Point(), grid).Y > grid.Children[0].TranslatePoint(new Point(), grid).Y,
            "Grid pasa a una columna en poco espacio");
        var flex = Nodes(second).OfType<DocumentFlowPanel>().Single();
        flex.Measure(new Size(450, double.PositiveInfinity));
        flex.Arrange(new Rect(0, 0, 450, flex.DesiredSize.Height));
        Require(flex.Children[1].TranslatePoint(new Point(), flex).X > flex.Children[0].TranslatePoint(new Point(), flex).X,
            "Flexbox presenta los indicadores lado a lado");
        flex.Measure(new Size(240, double.PositiveInfinity));
        flex.Arrange(new Rect(0, 0, 240, flex.DesiredSize.Height));
        Require(flex.Children[1].TranslatePoint(new Point(), flex).Y > flex.Children[0].TranslatePoint(new Point(), flex).Y,
            "Flexbox reorganiza los indicadores si falta espacio");
        if (File.Exists(exported)) File.Delete(exported);
        HtmlImport.Read(source).Publish(exported);
        Require(await window.OpenDocumentAsync(exported) && Nodes(window.ContentHost).OfType<TabControl>().Single().Items.Count == 2,
            "Controles guardados y reabiertos en el .dint");
    }

    private static async Task WaitUntilAsync(Func<bool> finished)
    {
        for (int attempt = 0; attempt < 160; attempt++)
        {
            if (finished()) return;
            await Task.Delay(25);
        }
        throw new TimeoutException("La acción del visor no terminó.");
    }

    private static string[] RowTitles(DocumentView window, string name) =>
        Tagged<Grid>(window.ContentHost, name).Children.OfType<TextBlock>()
            .Where(cell => Grid.GetRow(cell) > 0 && Grid.GetColumn(cell) == 0).Select(cell => cell.Text).ToArray();

    private static void Capture(DocumentView window, string output, string name, int width, int height)
        => Capture(window.Surface, output, name, width, height);

    private static void Capture(FrameworkElement content, string output, string name, int width, int height)
    {
        content.Measure(new Size(width, height));
        content.Arrange(new Rect(0, 0, width, height));
        content.UpdateLayout();
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(content);
        var image = new PngBitmapEncoder();
        image.Frames.Add(BitmapFrame.Create(bitmap));
        using FileStream stream = File.Create(Path.Combine(output, name + ".png"));
        image.Save(stream);
    }

    private static string Hash(string file)
    {
        using FileStream stream = File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static bool TextIs(DependencyObject root, string value) =>
        Nodes(root).OfType<TextBlock>().Any(label => label.Text == value);
    private static Button ButtonNamed(DependencyObject root, string label) =>
        Nodes(root).OfType<Button>().First(button => Equals(button.Content, label));
    private static T Tagged<T>(DependencyObject root, string tag) where T : FrameworkElement =>
        Nodes(root).OfType<T>().First(node => Equals(node.Tag, tag));
    private static void Click(ButtonBase control) =>
        control.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, control));
    private static IEnumerable<DependencyObject> Nodes(DependencyObject root)
    {
        yield return root;
        foreach (DependencyObject child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            foreach (DependencyObject descendant in Nodes(child))
                yield return descendant;
    }
    private static void Require(bool expected, string description)
    {
        if (!expected) throw new InvalidOperationException(description);
    }
}
