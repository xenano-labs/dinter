using Documentos;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Dinter.Faithful;

public partial class ReaderWindow : Window
{
    private FixedPackage? _package;
    private double[]? _focus;
    private double _zoom = 1;
    private bool _fitPage;
    private string _file = "";
    internal int CurrentPage { get; private set; }
    internal Rect HighlightRectangle { get; private set; }
    internal Func<string, Task<bool>>? RouteFile { get; set; }

    public ReaderWindow()
    {
        InitializeComponent();
        ReaderLanguage.Current.PropertyChanged += LanguageChanged;
        Closed += (_, _) => ReaderLanguage.Current.PropertyChanged -= LanguageChanged;
    }

    private void LanguageChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName != nameof(ReaderLanguage.Code) || _package is null) return;
        LayoutPage();
        if (Results.ItemsSource is IReadOnlyList<SearchHit> hits) UpdateSearchCount(hits.Count);
    }

    internal bool OpenDocument(string path) => OpenPackage(Path.GetFileName(path), () => new FixedPackage(path));

    internal bool OpenPackage(string name, Func<FixedPackage> create)
    {
        try
        {
            var next = create();
            try { next.Image(1); }
            catch { next.Dispose(); throw; }
            _package?.Dispose();
            _package = next;
            _file = name;
            _zoom = 1;
            _fitPage = false;
            CurrentPage = 0;
            DocumentTitle.Text = next.Document.Title;
            Outline.ItemsSource = next.Document.Index;
            Results.ItemsSource = null;
            Query.Clear();
            SearchCount.Text = "";
            Sidebar.SelectedIndex = 0;
            Welcome.Visibility = Visibility.Collapsed;
            return GoTo(1);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
            or ArgumentException or FormatException or NotSupportedException or System.Text.Json.JsonException)
        {
            ShowNotice(error.Message);
            return false;
        }
    }

    internal bool GoTo(int page, double[]? focus = null)
    {
        if (_package is null || page < 1 || page > _package.Document.Pages.Length) return false;
        try
        {
            if (CurrentPage != page) PageImage.Source = _package.Image(page);
            CurrentPage = page;
            _focus = focus;
            Notice.Visibility = Visibility.Collapsed;
            PageInput.Text = page.ToString();
            PageCount.Text = $" / {_package.Document.Pages.Length}";
            LayoutPage();
            ScrollToFocus();
            return true;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or FormatException or NotSupportedException)
        {
            ShowNotice(error.Message);
            return false;
        }
    }

    private void LayoutPage()
    {
        if (_package is null || CurrentPage == 0) return;
        FixedPage model = _package.Document.Pages[CurrentPage - 1];
        double width = FitWidthPixels() * _zoom;
        if (_fitPage && Viewport.ViewportHeight > 35)
            width = Math.Min(width, (Viewport.ViewportHeight - 28) * model.Width / model.Height);
        double height = width * model.Height / model.Width;
        PageSurface.Width = width;
        PageSurface.Height = height;
        Overlay.Children.Clear();
        foreach (IndexItem item in _package.Document.Index.Where(item => item.SourcePage == CurrentPage))
        {
            Rect rect = FixedPackage.ToRectangle(item.SourceBox!, width, height);
            var button = new Button { Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                Padding = new Thickness(0), Margin = new Thickness(0), MinHeight = 0,
                Width = rect.Width, Height = Math.Max(1, rect.Height), Cursor = Cursors.Hand, ToolTip = item.ToString() };
            AutomationProperties.SetName(button, item.ToString());
            button.Click += (_, _) => GoTo(item.Page, item.TargetBox);
            Canvas.SetLeft(button, rect.X);
            Canvas.SetTop(button, rect.Y);
            Overlay.Children.Add(button);
        }
        HighlightRectangle = Rect.Empty;
        if (_focus is not null)
        {
            Rect target = FixedPackage.ToRectangle(_focus, width, height);
            HighlightRectangle = target;
            var highlight = new Border { Width = target.Width + 4, Height = target.Height + 4, IsHitTestVisible = false,
                Background = new SolidColorBrush(Color.FromArgb(78, 255, 201, 49)), BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromRgb(196, 128, 0)) };
            Canvas.SetLeft(highlight, Math.Max(0, target.X - 2));
            Canvas.SetTop(highlight, Math.Max(0, target.Y - 2));
            Overlay.Children.Add(highlight);
        }
        Status.Text = _file + "   ·   " + UiText.Format("PageFormat", CurrentPage, _package.Document.Pages.Length) + "   ·   " + UiText.Get("ReadOnly");
    }

    private void ScrollToFocus()
    {
        int page = CurrentPage;
        Dispatcher.BeginInvoke(() =>
        {
            if (page != CurrentPage) return;
            double y = HighlightRectangle.IsEmpty ? 0 : Math.Max(0, HighlightRectangle.Y - Viewport.ViewportHeight * .3);
            double x = HighlightRectangle.IsEmpty ? 0 : Math.Max(0, HighlightRectangle.X - 25);
            Viewport.ScrollToVerticalOffset(y);
            Viewport.ScrollToHorizontalOffset(x);
        }, DispatcherPriority.Loaded);
    }

    internal IReadOnlyList<SearchHit> Find(string query)
    {
        if (_package is null) return [];
        IReadOnlyList<SearchHit> hits = _package.Find(query);
        Sidebar.SelectedIndex = 1;
        Results.ItemsSource = hits;
        UpdateSearchCount(hits.Count);
        if (hits.Count > 0) Results.SelectedIndex = 0;
        return hits;
    }

    private void UpdateSearchCount(int count)
    {
        SearchCount.Text = count switch
        {
            0 => UiText.Get("NoMatches"),
            1 => UiText.Get("OneMatch"),
            200 => UiText.Get("FirstMatches"),
            _ => UiText.Format("Matches", count),
        };
    }

    private void ShowNotice(string message)
    {
        Notice.Text = message;
        Notice.Visibility = Visibility.Visible;
    }

    internal Task<bool> OpenFromUserAsync(string path) => RouteFile?.Invoke(path) ?? Task.FromResult(OpenDocument(path));

    private async void ChooseFile(object sender, RoutedEventArgs args)
    {
        string filter = RouteFile is null ? UiText.Get("DinterFile") + " (*.dint;*.dinter)|*.dint;*.dinter" :
            UiText.Get("SupportedFiles") + " (*.dint;*.dinter;*.html;*.htm)|*.dint;*.dinter;*.html;*.htm|" + UiText.Get("DinterFile") + " (*.dint;*.dinter)|*.dint;*.dinter";
        var picker = new OpenFileDialog { Filter = filter, CheckFileExists = true };
        if (picker.ShowDialog(this) == true) await OpenFromUserAsync(picker.FileName);
    }

    private void IndexSelected(object sender, SelectionChangedEventArgs args)
    {
        if (Outline.SelectedItem is not IndexItem item) return;
        GoTo(item.Page, item.TargetBox);
    }

    private void HitSelected(object sender, SelectionChangedEventArgs args)
    {
        if (Results.SelectedItem is SearchHit hit) GoTo(hit.Page, hit.Box);
    }

    private void RunSearch(object sender, RoutedEventArgs args) => Find(Query.Text);
    private void SearchKey(object sender, KeyEventArgs args)
    {
        if (args.Key == Key.Enter) { Find(Query.Text); args.Handled = true; }
    }

    private void KeyPressed(object sender, KeyEventArgs args)
    {
        if (args.Key == Key.F && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        { Query.Focus(); Query.SelectAll(); args.Handled = true; }
    }

    private void PageKey(object sender, KeyEventArgs args)
    {
        if (args.Key != Key.Enter) return;
        if (!int.TryParse(PageInput.Text, out int page) || !GoTo(page))
            PageInput.Text = CurrentPage == 0 ? "" : CurrentPage.ToString();
        args.Handled = true;
    }

    private void PreviousPage(object sender, RoutedEventArgs args) => GoTo(CurrentPage - 1);
    private void NextPage(object sender, RoutedEventArgs args) => GoTo(CurrentPage + 1);
    private double FitWidthPixels() => Viewport.ViewportWidth > 250 && double.IsFinite(Viewport.ViewportWidth)
        ? Viewport.ViewportWidth - 32 : 838;
    private double VisibleScale() => _fitPage && double.IsFinite(PageSurface.Width) ? PageSurface.Width / FitWidthPixels() : _zoom;
    private void ZoomOut(object sender, RoutedEventArgs args) => AdjustZoom(VisibleScale() / 1.25);
    private void ZoomIn(object sender, RoutedEventArgs args) => AdjustZoom(VisibleScale() * 1.25);
    private void FitWidth(object sender, RoutedEventArgs args) => AdjustZoom(1);
    private void FitPage(object sender, RoutedEventArgs args)
    {
        _fitPage = true;
        _zoom = 1;
        LayoutPage();
        ScrollToFocus();
    }

    private void ViewportResized(object sender, SizeChangedEventArgs args) => LayoutPage();

    private void AdjustZoom(double scale)
    {
        _fitPage = false;
        _zoom = Math.Clamp(scale, .5, 3.05);
        LayoutPage();
        if (_focus is not null) ScrollToFocus();
    }

    private string? Dropped(IDataObject data) =>
        data.GetData(DataFormats.FileDrop, false) is string[] { Length: 1 } paths &&
        (Path.GetExtension(paths[0]).ToLowerInvariant() switch
        {
            Contract.Extension or Contract.LegacyExtension => true,
            ".html" or ".htm" => RouteFile is not null,
            _ => false
        }) ? paths[0] : null;

    private void DragOverFile(object sender, DragEventArgs args)
    {
        args.Effects = Dropped(args.Data) is null ? DragDropEffects.None : DragDropEffects.Copy;
        args.Handled = true;
    }

    private async void DropFile(object sender, DragEventArgs args)
    {
        args.Handled = true;
        if (Dropped(args.Data) is { } path) await OpenFromUserAsync(path);
    }

    private void ShowLicenses(object sender, RoutedEventArgs args)
    {
        using Stream stream = typeof(ReaderWindow).Assembly.GetManifestResourceStream("Dinter.Licencias.txt")!;
        using var reader = new StreamReader(stream);
        new Window { Owner = this, Title = UiText.Get("Licences"), Width = 650, Height = 510,
            Content = new TextBox { Text = reader.ReadToEnd(), IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, WindowStartupLocation = WindowStartupLocation.CenterOwner }
            .ShowDialog();
    }

    protected override void OnClosed(EventArgs args)
    {
        _package?.Dispose();
        base.OnClosed(args);
    }
}
