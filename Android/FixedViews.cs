using Documentos;
using Android.App;
using Android.Graphics;
using Android.Views;
using Android.Widget;

namespace Dinter.Mobile;

public sealed partial class MainActivity
{
    private double _fixedZoom = 1;

    private void ShowFixedPage(int number, double[]? focus = null)
    {
        int pages = _fixed!.Document.Pages.Length;
        if (number < 1 || number > pages) return;
        StopVideos();
        _page = number.ToString();
        _refresh.Clear();
        _navigation.RemoveAllViews();
        _content.RemoveAllViews();
        var commands = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        commands.AddView(Action(UiText.Get("Index"), FixedIndex), new LinearLayout.LayoutParams(0, -2, 1));
        commands.AddView(Action(UiText.Get("Search"), FixedSearch), new LinearLayout.LayoutParams(0, -2, 1));
        commands.AddView(Action(_fixedZoom == 1 ? UiText.Get("ZoomIn") : UiText.Get("Fit"), () =>
        {
            _fixedZoom = _fixedZoom == 1 ? 1.8 : 1;
            ShowFixedPage(number, focus);
        }), new LinearLayout.LayoutParams(0, -2, 1));
        _navigation.AddView(commands);

        var paging = Row();
        var previous = Action("‹", () => ShowFixedPage(number - 1));
        previous.Enabled = number > 1;
        previous.ContentDescription = UiText.Get("PreviousPage");
        paging.AddView(previous);
        var pageInfo = Label($"{number} / {pages}", 14, true);
        pageInfo.Gravity = GravityFlags.Center;
        paging.AddView(pageInfo, new LinearLayout.LayoutParams(0, -2, 1));
        var next = Action("›", () => ShowFixedPage(number + 1));
        next.Enabled = number < pages;
        next.ContentDescription = UiText.Get("NextPage");
        paging.AddView(next);
        _navigation.AddView(paging);

        try
        {
            var metadata = _fixed.Document.Pages[number - 1];
            byte[] bytes = _fixed.ReadPageImage(number);
            using var bounds = new BitmapFactory.Options { InJustDecodeBounds = true };
            BitmapFactory.DecodeByteArray(bytes, 0, bytes.Length, bounds);
            if (bounds.OutWidth != metadata.Width || bounds.OutHeight != metadata.Height)
                throw new InvalidDataException(UiText.Get("PageDimensions"));
            using var options = new BitmapFactory.Options
                { InSampleSize = Math.Max(bounds.OutWidth, bounds.OutHeight) > 3000 ? 2 : 1 };
            using var bitmap = BitmapFactory.DecodeByteArray(bytes, 0, bytes.Length, options) ??
                throw new InvalidDataException(UiText.Get("NoPage"));
            var panel = new FrameLayout(this);
            var image = new ImageView(this)
            {
                ContentDescription = _fixed.Document.Title + " · " + UiText.Format("PageTitle", number)
            };
            image.SetScaleType(ImageView.ScaleType.FitXy);
            image.SetImageBitmap(bitmap);
            int width = (int)Math.Round((Resources!.DisplayMetrics!.WidthPixels - Dp(28)) * _fixedZoom);
            int height = (int)Math.Round(width * metadata.Height / (double)metadata.Width);
            panel.AddView(image, width, height);
            var horizontal = new HorizontalScrollView(this);
            horizontal.AddView(panel, width, height);
            _content.AddView(horizontal, -1, height);
            foreach (var entry in _fixed.Document.Index.Where(entry => entry.SourcePage == number && entry.SourceBox is not null))
            {
                var link = new View(this) { Clickable = true, Focusable = true, ContentDescription = entry.Title };
                link.Click += (_, _) => ShowFixedPage(entry.Page, entry.TargetBox);
                panel.AddView(link, Box(entry.SourceBox!, width, height));
            }
            if (focus is not null)
            {
                var highlight = new View(this) { ImportantForAccessibility = ImportantForAccessibility.No };
                highlight.SetBackgroundColor(global::Android.Graphics.Color.Argb(92, 255, 195, 59));
                var position = Box(focus, width, height);
                panel.AddView(highlight, position);
                _scroll.Post(() =>
                {
                    _scroll.ScrollTo(0, Math.Max(0, position.TopMargin - _scroll.Height / 4));
                    horizontal.ScrollTo(Math.Max(0, position.LeftMargin - Dp(12)), 0);
                });
            }
            else _scroll.Post(() => _scroll.ScrollTo(0, 0));
        }
        catch (Exception error) when (error is IOException or InvalidDataException)
        {
            _content.AddView(Label(error.Message));
        }
    }

    private static FrameLayout.LayoutParams Box(double[] bounds, int width, int height) =>
        new(Math.Max(1, (int)((bounds[2] - bounds[0]) * width)),
            Math.Max(1, (int)((bounds[3] - bounds[1]) * height)), GravityFlags.Top | GravityFlags.Left)
        { LeftMargin = (int)(bounds[0] * width), TopMargin = (int)(bounds[1] * height) };

    private void FixedIndex()
    {
        var entries = _fixed!.Document.Index;
        new AlertDialog.Builder(this).SetTitle(UiText.Get("Index"))!
            .SetItems(entries.Select(item => item.ToString()).ToArray(), (_, args) =>
            {
                var entry = entries[args.Which];
                ShowFixedPage(entry.Page, entry.TargetBox);
            })!.SetNegativeButton(UiText.Get("Close"), (_, _) => { })!.Show();
    }

    private void FixedSearch()
    {
        var query = SearchField(UiText.Get("SearchPrompt"));
        new AlertDialog.Builder(this).SetTitle(UiText.Get("SearchDocument"))!.SetView(query)!
            .SetNegativeButton(UiText.Get("Cancel"), (_, _) => { })!.SetPositiveButton(UiText.Get("Search"), (_, _) =>
            {
                var hits = _fixed!.Find(query.Text ?? "").ToArray();
                var dialog = new AlertDialog.Builder(this).SetTitle(UiText.Get("Results"))!;
                if (hits.Length == 0) dialog.SetMessage(UiText.Get("NoMatches"));
                else dialog.SetItems(hits.Select(hit => hit.ToString()).ToArray(), (_, args) =>
                {
                    var hit = hits[args.Which];
                    ShowFixedPage(hit.Page, hit.Box);
                });
                dialog.SetNegativeButton(UiText.Get("Close"), (_, _) => { })!.Show();
            })!.Show();
    }
}
