using Documentos;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Dinter.Portable;

public sealed partial class ReaderView
{
    private double _zoom = 1;
    private int _fixedPage;
    private double[]? _fixedFocus;

    private void ShowFixedPage(int number, double[]? focus = null)
    {
        var package = _fixed!;
        int total = package.Document.Pages.Length;
        if (number < 1 || number > total) return;
        _fixedPage = number;
        _fixedFocus = focus;
        _renderScreen = () => ShowFixedPage(number, focus);
        ResetBody(horizontal: _zoom > 1);
        BuildFixedNavigation(number, focus);
        try
        {
            var metadata = package.Document.Pages[number - 1];
            using var stream = new MemoryStream(package.ReadPageImage(number), writable: false);
            var bitmap = new Bitmap(stream);
            _bitmaps.Add(bitmap);
            if (bitmap.PixelSize.Width != metadata.Width || bitmap.PixelSize.Height != metadata.Height)
                throw new InvalidDataException(UiText.Get("PageDimensions"));
            var canvas = new Canvas();
            var image = new Image { Source = bitmap, Stretch = Stretch.Fill };
            canvas.Children.Add(image);
            var anchors = package.Document.Index.Where(item => item.SourcePage == number && item.SourceBox is not null)
                .Select(entry =>
                {
                    var link = Button(entry.Title, () => ShowFixedPage(entry.Page, entry.TargetBox));
                    link.Content = null;
                    link.Background = Brushes.Transparent;
                    link.BorderThickness = new Thickness(0);
                    link.Padding = new Thickness(0);
                    link.Opacity = 0;
                    canvas.Children.Add(link);
                    return (entry.SourceBox!, (Control)link);
                }).ToList();
            if (focus is not null)
            {
                var marker = new Border { Background = Brush("#64FFC33B"), IsHitTestVisible = false };
                canvas.Children.Add(marker);
                anchors.Add((focus, marker));
            }
            void Adjust()
            {
                double available = _scroll.Bounds.Width > 80 ? _scroll.Bounds.Width - 40 : 700;
                double width = Math.Min(available, 1060) * _zoom;
                double height = width * metadata.Height / metadata.Width;
                canvas.Width = image.Width = width;
                canvas.Height = image.Height = height;
                foreach (var (box, view) in anchors)
                {
                    view.Width = (box[2] - box[0]) * width;
                    view.Height = (box[3] - box[1]) * height;
                    Canvas.SetLeft(view, box[0] * width);
                    Canvas.SetTop(view, box[1] * height);
                }
            }
            Adjust();
            EventHandler<SizeChangedEventArgs> resize = (_, _) => Adjust();
            _scroll.SizeChanged += resize;
            canvas.DetachedFromVisualTree += (_, _) => _scroll.SizeChanged -= resize;
            _body.Children.Add(canvas);
            if (focus is not null) Dispatcher.UIThread.Post(() =>
            {
                if (canvas.Parent is not null)
                    _scroll.Offset = new Vector(Math.Max(0, focus[0] * canvas.Width - 15),
                        Math.Max(0, focus[1] * canvas.Height - _scroll.Bounds.Height * .24));
            }, DispatcherPriority.Loaded);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or InvalidOperationException or ArgumentException)
        { Notice(error.Message); }
    }

    private void BuildFixedNavigation(int number, double[]? focus)
    {
        int total = _fixed!.Document.Pages.Length;
        _navigation.Children.Clear();
        _navigation.Children.Add(Button("‹", () => ShowFixedPage(number - 1), number > 1));
        _navigation.Children.Add(Button($"{number} / {total}", ShowIndex));
        _navigation.Children.Add(Button("›", () => ShowFixedPage(number + 1), number < total));
        _navigation.Children.Add(Button(UiText.Get("Index"), ShowIndex));
        _navigation.Children.Add(Button(UiText.Get("Search"), () => ShowSearch(true)));
        _navigation.Children.Add(Button(_zoom == 1 ? UiText.Get("ZoomIn") : UiText.Get("Fit"), () =>
        {
            _zoom = _zoom == 1 ? 1.7 : 1;
            ShowFixedPage(number, focus);
        }));
    }

    private void ShowIndex()
    {
        _renderScreen = ShowIndex;
        BuildFixedNavigation(_fixedPage, _fixedFocus);
        ResetBody();
        _body.Children.Add(Button(UiText.Get("BackToPage"), () => ShowFixedPage(_fixedPage)));
        _body.Children.Add(Text(UiText.Get("Index"), 25, bold: true));
        foreach (var item in _fixed!.Document.Index)
            _body.Children.Add(Button(item.ToString(), () => ShowFixedPage(item.Page, item.TargetBox)));
    }
}
