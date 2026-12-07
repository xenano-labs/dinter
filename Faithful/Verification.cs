using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Dinter.Faithful;

internal static class Verification
{
    internal static int Run(string path, string folder)
    {
        Directory.CreateDirectory(folder);
        string log = Path.Combine(folder, "resultado.txt");
        try
        {
            string original = Hash(path);
            using (var document = new FixedPackage(path))
            {
                Require(document.Document.Pages.Length > 0, "El documento contiene páginas.");
                for (int page = 1; page <= document.Document.Pages.Length; page++)
                    Require(document.Image(page).PixelWidth == document.Document.Pages[page - 1].Width, $"Página {page}");

            }

            var window = new ReaderWindow();
            if (typeof(App).Assembly.GetManifestResourceStream(App.StartupResource) is { } resource)
            {
                using (resource)
                    Require(Convert.ToHexString(SHA256.HashData(resource)) == original,
                        "El documento interno coincide byte a byte con el entregado");
                Require(!File.Exists(Path.Combine(AppContext.BaseDirectory, App.DefaultDocument)),
                    "La prueba de arranque se ejecuta sin un documento junto al programa");
                Require(App.OpenInitialDocument(window, []) && window.CurrentPage == 1,
                    "La apertura normal del programa carga el documento interno sin argumentos");
            }
            else
                Require(window.OpenDocument(path) && window.CurrentPage == 1, "Apertura en el visor nativo");
            Capture(window, folder, "portada");
            ClickToolbar(window, "Ajustar página");
            Capture(window, folder, "portada-completa");
            Require(window.PageSurface.Height <= window.Viewport.ViewportHeight, "Ajustar página muestra la portada completa");
            ClickToolbar(window, "Ajustar ancho");

            SearchHit result = window.Find("linea de ejemplo").Single();
            Require(result.Page == window.CurrentPage && !window.HighlightRectangle.IsEmpty,
                "Selección y resaltado de la fila de prueba.");
            Capture(window, folder, "fila");
            Require(Hash(path) == original, "El archivo se mantiene intacto al consultar.");
            File.WriteAllText(log, "OK · páginas decodificadas, búsqueda, salto y resaltado, solo lectura.");
            return 0;
        }
        catch (Exception error)
        {
            File.WriteAllText(log, error.ToString());
            return 1;
        }
    }

    private static string Hash(string path)
    {
        using FileStream stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static void ClickToolbar(ReaderWindow window, string label)
    {
        static IEnumerable<DependencyObject> Nodes(DependencyObject root) =>
            new[] { root }.Concat(LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>().SelectMany(Nodes));
        Button button = Nodes(window.Surface).OfType<Button>().Single(item => Equals(item.Content, label));
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
    }

    private static void Capture(ReaderWindow window, string folder, string name)
    {
        var root = window.Surface;
        root.Measure(new Size(1230, 900));
        root.Arrange(new Rect(0, 0, 1230, 900));
        root.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);
        root.UpdateLayout();
        var bitmap = new RenderTargetBitmap(1230, 900, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(root);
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
