using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;

namespace Dinter.Faithful;

internal sealed partial class FixedPackage
{
    internal BitmapSource Image(int pageNumber)
    {
        FixedPage page = Document.Pages[pageNumber - 1];
        using var buffer = new MemoryStream(ReadPageImage(pageNumber), writable: false);
        var image = new PngBitmapDecoder(buffer, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
        if (image.PixelWidth != page.Width || image.PixelHeight != page.Height)
            throw new InvalidDataException($"Las dimensiones de la página {pageNumber} no coinciden.");
        image.Freeze();
        return image;
    }

    internal static Rect ToRectangle(double[] box, double width, double height) =>
        new(box[0] * width, box[1] * height, (box[2] - box[0]) * width, (box[3] - box[1]) * height);
}
