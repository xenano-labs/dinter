using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Documentos;

namespace Dinter.Portable;

public sealed partial class ReaderView
{
    private Control Render(Block block)
    {
        Control view = block.Type switch
        {
            "text" => TextContent(block),
            "group" => Group(block),
            "image" => Picture(block),
            "link" when block.Page is { } page => Button(block.Title!, () => Navigate(page)),
            "link" => Button(block.Title!, async () => await OpenLinkAsync(block.Url!)),
            "video" => VideoLink(block),
            "section" => new Expander { Header = block.Title, IsExpanded = block.Default == 1, Content = Group(block),
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch },
            "tabs" => new TabControl { ItemsSource = block.Blocks!.Select(tab => new TabItem { Header = tab.Title, Content = Render(tab) }).ToArray(),
                SelectedIndex = block.Default },
            "selector" => Selector(block),
            "metric" => Metric(block),
            "progress" => Progress(block),
            "table" => Table(block),
            _ => Text(block.Title ?? block.Type),
        };
        if (view is Button button && block.Style is { } style)
        {
            if (style.Background is { } background) button.Background = Brush(background);
            if (style.Foreground is { } foreground && button.Content is TextBlock buttonLabel)
                buttonLabel.Foreground = Brush(foreground);
        }
        return Styled(view, view is Button ? block.Style is { } btnStyle ? btnStyle with { Background = null } : null : block.Style);
    }

    private async Task OpenLinkAsync(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) && uri.Scheme is "https" or "http" &&
            TopLevel.GetTopLevel(this)?.Launcher is { } launcher && !await launcher.LaunchUriAsync(uri))
            Notice("No se pudo abrir el enlace.");
    }

    private StackPanel VideoLink(Block block)
    {
        var view = new StackPanel { Spacing = 6 };
        view.Children.Add(Text(block.Title!, 18, bold: true));
        view.Children.Add(Button("Abrir vídeo", async () => await OpenLinkAsync(block.Url!)));
        return view;
    }

    private Panel Group(Block block)
    {
        bool reverse = block.Style?.Layout?.Reverse == true;
        Panel group;
        if (block.Style?.Layout is { Columns: > 1 } layout)
        {
            var grid = new Avalonia.Controls.Primitives.UniformGrid { Columns = 1 };
            grid.SizeChanged += (_, args) =>
            {
                double gap = layout.Gap;
                grid.Columns = Math.Clamp((int)((args.NewSize.Width + gap) / (layout.MinimumWidth + gap)), 1, layout.Columns);
            };
            group = grid;
        }
        else group = new StackPanel { Spacing = block.Style?.Layout?.Gap ?? 9 };
        foreach (Block child in reverse ? block.Blocks!.Reverse() : block.Blocks!) group.Children.Add(Render(child));
        return group;
    }

    private StackPanel TextContent(Block block)
    {
        var content = new StackPanel { Spacing = 5 };
        if (block.Title is { } title) content.Children.Add(Text(title, 19, bold: true));
        if (block.Text is null && block.Spans is null) return content;
        var label = Text(block.Text ?? "", styled: block.Style);
        if (block.Spans is { Length: > 0 } spans)
        {
            label.Text = null;
            foreach (TextSpan span in spans)
                label.Inlines!.Add(new Run(span.Text)
                {
                    FontWeight = span.Bold == true ? FontWeight.Bold : label.FontWeight,
                    FontStyle = span.Italic == true ? FontStyle.Italic : label.FontStyle,
                    Background = span.Highlight == true ? Brush("#F6D98A") : null,
                    FontFamily = span.Code == true ? new FontFamily("monospace") : label.FontFamily
                });
        }
        content.Children.Add(label);
        return content;
    }

    private StackPanel Picture(Block block)
    {
        var content = new StackPanel { Spacing = 7 };
        try
        {
            using var stream = new MemoryStream(_interactive!.Resources[block.Resource!], writable: false);
            Bitmap bitmap = Bitmap.DecodeToWidth(stream, 1300);
            _bitmaps.Add(bitmap);
            var image = new Image { Source = bitmap, Stretch = Stretch.Uniform, MaxHeight = 365 };
            Avalonia.Automation.AutomationProperties.SetName(image, block.Text);
            content.Children.Add(image);
        }
        catch (Exception error) when (error is IOException or ArgumentException or InvalidOperationException)
        { content.Children.Add(Text("No se pudo mostrar la imagen.")); }
        content.Children.Add(Text(block.Text!, 13, "#49645B"));
        return content;
    }

    private StackPanel Selector(Block block)
    {
        var section = new StackPanel { Spacing = 4 };
        section.Children.Add(Text(block.Title!, 14, bold: true));
        var dropdown = Choose(block.Options!.Select(item => item.Label).ToArray(), _session!.Choice(block), selected =>
        {
            _session.Choose(block, selected);
            Refresh();
        });
        Avalonia.Automation.AutomationProperties.SetName(dropdown, block.Title);
        section.Children.Add(dropdown);
        return section;
    }

    private Border Metric(Block block)
    {
        var number = Text(_session!.Measure(block), 24, bold: true);
        _refresh.Add(() => number.Text = _session.Measure(block));
        return new Border { Background = Brush("#FFFFFF"), BorderBrush = Brush("#DAE4DE"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8), Padding = new Thickness(12), Child = new StackPanel
            { Spacing = 4, Children = { number, Text(block.Title!, 14, "#49645B") } } };
    }

    private static StackPanel Progress(Block block) => new()
    {
        Spacing = 5,
        Children = { Text(block.Title!), new ProgressBar { Minimum = block.Minimum!.Value, Maximum = block.Maximum!.Value,
            Value = block.Value ?? block.Minimum.Value, IsIndeterminate = block.Value is null } }
    };

    private void Refresh()
    {
        foreach (Action redraw in _refresh) redraw();
    }

    private static Control Styled(Control child, BlockStyle? style)
    {
        if (style is null) return child;
        return new Border
        {
            Child = child, Background = style.Background is { } fill ? Brush(fill) : null,
            BorderBrush = style.BorderColor is { } border ? Brush(border) : null,
            BorderThickness = new Thickness(style.BorderWidth ?? 0), CornerRadius = new CornerRadius(style.Radius ?? 0),
            Padding = Insets(style.Padding), Margin = Insets(style.Margin), MaxWidth = style.MaxWidth ?? double.PositiveInfinity
        };
    }

    private static Thickness Insets(double[]? edges) => edges is [var top, var right, var bottom, var left]
        ? new Thickness(left, top, right, bottom) : default;

    private static IBrush Brush(string color) => new SolidColorBrush(Color.Parse(color));

    private static TextBlock Text(string text, double size = 16, string color = Ink, bool bold = false, BlockStyle? styled = null)
    {
        var label = new TextBlock
        {
            Text = text, FontSize = styled?.FontSize ?? size, Foreground = Brush(styled?.Foreground ?? color),
            FontWeight = styled?.FontWeight is { } weight ? (FontWeight)weight : bold ? FontWeight.Bold : FontWeight.Normal,
            FontStyle = styled?.Italic == true ? FontStyle.Italic : FontStyle.Normal, TextWrapping = TextWrapping.Wrap
        };
        label.FontFamily = new FontFamily(styled?.FontFamily ?? "Arial, DejaVu Sans, sans-serif");
        if (Enum.TryParse(styled?.Alignment, ignoreCase: true, out TextAlignment alignment)) label.TextAlignment = alignment;
        return label;
    }

    private static Button Button(string label, Action click, bool enabled = true)
    {
        var button = new Button { Content = Text(label, 14), IsEnabled = enabled, Margin = new Thickness(0, 0, 5, 3) };
        Avalonia.Automation.AutomationProperties.SetName(button, label);
        button.Click += (_, _) => click();
        return button;
    }

    private static ComboBox Choose(string[] options, int index, Action<int> change)
    {
        var control = new ComboBox { ItemsSource = options, SelectedIndex = index, MaxDropDownHeight = 370,
            Margin = new Thickness(0, 0, 5, 3) };
        control.SelectionChanged += (_, _) => { if (control.SelectedIndex >= 0) change(control.SelectedIndex); };
        return control;
    }
}
