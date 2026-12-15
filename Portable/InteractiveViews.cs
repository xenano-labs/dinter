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
    private TabControl LiveTabs(Block block)
    {
        var session = _session!;
        var tabs = new TabControl { ItemsSource = block.Blocks!.Select(tab => new TabItem { Header = tab.Title, Content = Render(tab) }).ToArray(),
            SelectedIndex = session.Tab(block) };
        tabs.SelectionChanged += (_,e) =>
        {
            if (ReferenceEquals(e.Source,tabs)) session.OpenTab(block,tabs.SelectedIndex);
        };
        return tabs;
    }

    private Control Render(Block block)
    {
        if (_designerFrame != null || _session!.Binding(block) is not { } link) return BuildBlock(block);
        var holder = new StackPanel();
        bool reactive = block.Type is "text" or "chart" or "progress";
        if (!reactive) holder.Children.Add(BuildBlock(block));
        void Update()
        {
            holder.IsVisible = _session!.Shown(block);
            if (!reactive) return;
            holder.Children.Clear();
            var resolved = _session.Resolve(block);
            if (link.Artwork is { } bands)
            {
                var canvas = new Canvas { Height=64, ClipToBounds=true };
                foreach (var band in bands)
                {
                    var polygon = new Avalonia.Controls.Shapes.Polygon { Fill=Brush(band.Fill) };
                    canvas.Children.Add(polygon);
                    canvas.SizeChanged += (_,e) =>
                    {
                        var points = new List<Point>();
                        for (int i=0;i<band.Points.Length;i+=2)
                            points.Add(new Point(band.Points[i]*e.NewSize.Width,band.Points[i+1]*e.NewSize.Height));
                        polygon.Points=points;
                    };
                }
                holder.Children.Add(canvas);
            }
            holder.Children.Add(BuildBlock(resolved));
            if (_session.Explanation(block) is {Length:>0} trace)
                holder.Children.Add(new Expander { Header=UiText.Get("LiveTrace"),Content=Text(trace,13) });
            if(link.Cite is { } cite)
                holder.Children.Add(EvidenceView(_interactive!.Definition.Live!.Evidence!,cite));
            if (link.Export == "text")
            {
                var draft = (Expander)ReviewText(resolved.Text!,block.Id);
                draft.IsExpanded=false;
                holder.Children.Add(draft);
            }
        }
        Update();
        _refresh.Add(Update);
        return holder;
    }

    private Control BuildBlock(Block block)
    {
        Block original = block;
        block = block with { Style = _session!.ReadingStyle(block) };
        Control view = block.Type switch
        {
            "text" => TextContent(block),
            "group" => Group(block),
            "image" => Picture(block),
            "link" when block.Page is { } page => Button(block.Title!, () => Navigate(page)),
            "link" when YouTubeVideo.FromLink(block.Url) is { } youtube => YouTubeLink(block, youtube),
            "link" => Button(block.Title!, async () => await OpenLinkAsync(block.Url!)),
            "video" or "audio" when _designerFrame is not null => Text(block.Title!, bold: true),
            "video" => VideoLink(block),
            "audio" when _soundPlayer != null && _session!.Binding(block)?.Sound != null => Text(block.Text!, 13),
            "audio" => AudioLink(block),
            "section" when _designerFrame is not null => new StackPanel
                { Spacing = 6, Children = { Text(block.Title!, bold: true), Group(block) } },
            "section" => new Expander { Header = block.Title, IsExpanded = block.Default == 1, Content = Group(block),
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch },
            "tabs" => LiveTabs(block),
            "selector" => Selector(block),
            "input" => Input(block),
            "metric" => Metric(block),
            "chart" => ChartView(block),
            "progress" => Progress(block),
            "table" => Table(block),
            _ => Text(block.Title ?? block.Type),
        };
        if (view is Button button && block.Style is { } style)
        {
            if (style.Background is { } background) button.Background = Brush(background);
            if (style.Foreground is { } foreground) button.Foreground = Brush(foreground);
        }
        var styled = Styled(view, view is Button ? block.Style is { } btnStyle ? btnStyle with { Background = null } : null : block.Style);
        return _designerFrame?.Invoke(original, styled) ?? styled;
    }

    private Task OpenLinkAsync(string url)
    {
        if (!ExternalDestination.TryCreate(url, out var destination))
        {
            Notice(UiText.Get("ExternalBlocked"));
            return Task.CompletedTask;
        }
        void Dismiss()
        {
            _externalPrompt.IsVisible = false;
            _externalPrompt.Child = null;
        }
        var cancel = Button(UiText.Get("Cancel"), Dismiss);
        var open = Button(UiText.Get("ExternalOpen"), async () =>
        {
            Dismiss();
            if (TopLevel.GetTopLevel(this)?.Launcher is not { } launcher ||
                !await launcher.LaunchUriAsync(destination.Address))
                Notice(UiText.Get("OpenLinkError"));
        });
        _externalPrompt.Child = new StackPanel { Spacing = 8, Children =
        {
            new WrapPanel { Children = { cancel, open } },
            new ScrollViewer { MaxHeight = 170, Content = Text(destination.Warning, 14) }
        }};
        _externalPrompt.IsVisible = true;
        cancel.Focus();
        return Task.CompletedTask;
    }

    private StackPanel AudioLink(Block block)
    {
        var view = new StackPanel { Spacing = 6 };
        view.Children.Add(Text(block.Title!, 18, bold: true));
        byte[] content = _interactive!.Resources[block.Resource!];
        string? path = null;
        view.Children.Add(Button(UiText.Get("PlayAudio"), async () =>
        {
            if (_playAudio is not null)
            {
                StopAudio();
                _playingAudio = _playAudio(content);
                if (_playingAudio is null) Notice(UiText.Get("AudioPlaybackFailed"));
                return;
            }
            if (TopLevel.GetTopLevel(this) is not { } top) return;
            try
            {
                if (path is null)
                {
                    string file = Path.Combine(Path.GetTempPath(), $"Dinter-{Guid.NewGuid():N}.wav");
                    File.WriteAllBytes(file, content);
                    _temporaryMediaFiles.Add(file);
                    path = file;
                }
                using var item = await top.StorageProvider.TryGetFileFromPathAsync(new Uri(path));
                if (item is null || !await top.Launcher.LaunchFileAsync(item))
                    Notice(UiText.Get("AudioPlaybackFailed"));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                Notice(UiText.Get("AudioPlaybackFailed"));
            }
        }));
        if (_playAudio is not null) view.Children.Add(Button(UiText.Get("StopAudio"), StopAudio));
        view.Children.Add(Text(block.Text!));
        return view;
    }

    private void StopAudio()
    {
        _playingAudio?.Dispose();
        _playingAudio = null;
    }

    private StackPanel VideoLink(Block block)
    {
        var view = new StackPanel { Spacing = 6 };
        view.Children.Add(Text(block.Title!, 18, bold: true));
        if (!string.IsNullOrWhiteSpace(block.Text)) view.Children.Add(Text(block.Text));
        if (block.Resource is { } name)
        {
            byte[] content = _interactive!.Resources[name];
            string? path = null;
            view.Children.Add(Button(UiText.Get("PlayVideo"), async () =>
            {
                try
                {
                    if (path is null)
                    {
                        string file = await OfflineVideo.StageEmbeddedAsync(content, Path.GetTempPath(), CancellationToken.None);
                        if (_disposed) { File.Delete(file); return; }
                        _temporaryMediaFiles.Add(path = file);
                    }
                    if (_playLocalVideo is not null)
                    {
                        if (!_playLocalVideo(path)) Notice(UiText.Get("VideoPlaybackFailed"));
                    }
                    else if (TopLevel.GetTopLevel(this) is { } top)
                    {
                        using var item = await top.StorageProvider.TryGetFileFromPathAsync(new Uri(path));
                        if (item is null || !await top.Launcher.LaunchFileAsync(item)) Notice(UiText.Get("VideoPlaybackFailed"));
                    }
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
                { Notice(UiText.Get("VideoPlaybackFailed")); }
            }));
            return view;
        }
        view.Children.Add(Button(UiText.Get("OpenVideo"), async () => await OpenLinkAsync(block.Url!)));
        if (block.OfflineBytes.HasValue)
        {
            var video = new OfflineVideo(block, OfflineVideo.StorageDirectory);
            string saveLabel = $"{UiText.Get("SaveOfflineVideo")} ({video.Size})";
            var save = new Button { Content = video.SavedPath is null ? saveLabel : UiText.Get("PlayOfflineVideo") };
            save.Classes.Add("reader");
            view.Children.Add(save);
            save.Click += async (_, _) =>
            {
                if (video.SavedPath is { } file)
                {
                    if (_playLocalVideo is not null)
                    {
                        if (!_playLocalVideo(file)) Notice(UiText.Get("VideoPlaybackFailed"));
                    }
                    else if (TopLevel.GetTopLevel(this) is { } top)
                    {
                        using var item = await top.StorageProvider.TryGetFileFromPathAsync(new Uri(file));
                        if (item is null || !await top.Launcher.LaunchFileAsync(item))
                            Notice(UiText.Get("VideoPlaybackFailed"));
                    }
                    return;
                }
                save.IsEnabled = false;
                using var pending = new CancellationTokenSource();
                void Cancel(object? sender, VisualTreeAttachmentEventArgs e) => pending.Cancel();
                save.DetachedFromVisualTree += Cancel;
                try
                {
                    await video.SaveAsync(pending.Token);
                    save.Content = UiText.Get("PlayOfflineVideo");
                }
                catch (Exception error) when (error is System.Net.Http.HttpRequestException or IOException or
                    InvalidDataException or UnauthorizedAccessException or OperationCanceledException)
                {
                    if (!pending.IsCancellationRequested) Notice(UiText.Get("OfflineVideoFailed"));
                }
                finally
                {
                    save.DetachedFromVisualTree -= Cancel;
                    save.IsEnabled = true;
                }
            };
        }
        return view;
    }

    private StackPanel YouTubeLink(Block block, YouTubeVideo video)
    {
        var view = new StackPanel { Spacing = 6 };
        view.Children.Add(Text(block.Title!, 18, bold: true));
        if (_playYouTube is not null)
            view.Children.Add(Button(UiText.Get("PlayYouTube"), async () =>
            {
                if (!await _playYouTube(video, block.Title!)) Notice(UiText.Get("YouTubeUnavailable"));
            }));
        view.Children.Add(Button(UiText.Get("OpenYouTube"), async () => await OpenLinkAsync(video.WatchUri.AbsoluteUri)));
        return view;
    }

    private Panel Group(Block block)
    {
        bool reverse = block.Style?.Layout?.Reverse == true;
        Panel group;
        if (block.Style?.Layout is { Columns: not 1 } layout)
        {
            var grid = new Avalonia.Controls.Primitives.UniformGrid { Columns = 1 };
            grid.SizeChanged += (_, args) =>
            {
                grid.Columns = layout.FittingColumns(args.NewSize.Width, grid.Children.Count);
            };
            grid.ColumnSpacing = grid.RowSpacing = layout.Gap;
            group = grid;
        }
        else group = new StackPanel { Spacing = block.Style?.Layout?.Gap ?? 9 };
        foreach (Block child in reverse ? block.Blocks!.Reverse() : block.Blocks!) group.Children.Add(Render(child));
        return group;
    }

    private StackPanel TextContent(Block block)
    {
        var content = new StackPanel { Spacing = 5 };
        bool heading = RichTextEditing.IsTitleText(block);
        if (!heading && block.Title is { } title) content.Children.Add(Text(title, 19, block.Style?.Foreground ?? Ink, bold: true));
        if (block.Text is null && block.Spans is null) return content;
        var label = Text(block.Text ?? "", heading ? 19 : _flow ? 19 : 16, bold: heading, styled: block.Style);
        if (_flow && !heading)
        {
            label.LineHeight = label.FontSize * 1.58;
            if (block.Style?.FontFamily == null) label.FontFamily = new FontFamily("Georgia, DejaVu Serif, serif");
        }
        if (block.Text?.Length == 0) label.MinHeight = label.FontSize * 1.2;
        if (block.Spans is { Length: > 0 })
        {
            label.Text = null;
            foreach (TextSpan span in RichTextEditing.RenderSpans(block))
            {
                var run = new Run(span.Text)
                {
                    FontWeight = span.Bold == true ? FontWeight.Bold : label.FontWeight,
                    FontStyle = span.Italic == true ? FontStyle.Italic : label.FontStyle,
                    Background = span.Highlight == true ? Brush("#F6D98A") : null,
                    FontFamily = span.Code == true ? new FontFamily("monospace") : label.FontFamily
                };
                if (span.Page is null && span.Url is null && span.Note is null) label.Inlines!.Add(run);
                else
                {
                    var link = new Button
                    {
                        Content = new TextBlock { Inlines = new InlineCollection { run }, Foreground = label.Foreground,
                            TextWrapping = TextWrapping.Wrap, TextDecorations = TextDecorations.Underline },
                        Padding = new Thickness(1, 0), Background = Brushes.Transparent
                    };
                    link.Click += async (_, _) =>
                    {
                        if (span.Note is { } note)
                        {
                            var popup = new Avalonia.Controls.Flyout { Content = new ScrollViewer {
                                MaxHeight=Math.Max(100,Bounds.Height*.45),
                                Content = new TextBlock { Text=note, TextWrapping=TextWrapping.Wrap, FontSize=16,
                                    MaxWidth=Math.Clamp(Bounds.Width-90,150,360) } } };
                            popup.ShowAt(link);
                        }
                        else if (span.Page is { } page) Navigate(page);
                        else await OpenLinkAsync(span.Url!);
                    };
                    label.Inlines!.Add(new InlineUIContainer { Child = link });
                    label.SizeChanged += (_, args) => link.MaxWidth = Math.Max(1, args.NewSize.Width);
                }
            }
        }
        content.Children.Add(label);
        return content;
    }

    private StackPanel ChartView(Block block)
    {
        var chart = _session!.Chart(block);
        var panel = new StackPanel { Spacing = 5 };
        panel.Children.Add(Text(block.Title!, 19, bold: true));
        if (chart.Points.Count == 0) panel.Children.Add(Text(UiText.Get("PresentationEmptyChart"), 14));
        foreach (var point in chart.Points)
        {
            panel.Children.Add(Text($"{point.Label} · {point.Value}", 14));
            var track = new Canvas { Height = 14, Background = Brush("#E8F1EA"), ClipToBounds = true };
            var bar = new Avalonia.Controls.Shapes.Rectangle { Height = 14,
                Fill = Brush(point.Sign < 0 ? chart.NegativeColor : chart.PositiveColor) };
            var axis = new Avalonia.Controls.Shapes.Rectangle { Height = 14, Width = 1, Fill = Brush(Ink) };
            track.Children.Add(bar);
            track.Children.Add(axis);
            track.SizeChanged += (_, args) =>
            {
                double width = args.NewSize.Width;
                bar.Width = (point.End - point.Start) * width;
                Canvas.SetLeft(bar, point.Start * width);
                Canvas.SetLeft(axis, Math.Max(0, Math.Min(width - 1, chart.Zero * width)));
            };
            panel.Children.Add(track);
        }
        if (chart.HiddenRows > 0) panel.Children.Add(Text(UiText.Format("PresentationHiddenRows", chart.HiddenRows), 14));
        return panel;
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
        { content.Children.Add(Text(UiText.Get("NoImage"))); }
        content.Children.Add(Text(block.Text!, 13, "#49645B"));
        return content;
    }

    private StackPanel Selector(Block block)
    {
        var section = new StackPanel { Spacing = 4 };
        section.Children.Add(Text(block.Title!, 14, bold: true));
        var dropdown = Choose(_session!.Options(block).Select(item => item.Label).ToArray(), _session!.Choice(block), selected =>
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

    private StackPanel Input(Block block)
    {
        var section = new StackPanel { Spacing = 6 };
        var heading = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        if (block.Resource is { } path)
        {
            try
            {
                using var stream = new MemoryStream(_interactive!.Resources[path], writable: false);
                Bitmap bitmap = Bitmap.DecodeToWidth(stream, 64);
                _bitmaps.Add(bitmap);
                heading.Children.Add(new Image { Source = bitmap, Width = 22, Height = 22 });
            }
            catch (Exception error) when (error is IOException or ArgumentException or InvalidOperationException) { }
        }
        heading.Children.Add(Text(block.Title!, 14, bold: true, styled: block.Style));
        section.Children.Add(heading);
        ReaderSession session = _session!;
        string current = session.Input(block);
        void Set(string value)
        {
            session.SetInput(block, value);
            Refresh();
        }
        Control editor;
        if (block.InputKind is "checkbox" or "switch")
        {
            Avalonia.Controls.Primitives.ToggleButton toggle = block.InputKind == "switch" ? new ToggleSwitch() : new CheckBox();
            toggle.IsChecked = current == "true";
            toggle.IsCheckedChanged += (_, _) => Set(toggle.IsChecked == true ? "true" : "false");
            editor = toggle;
        }
        else if (block.InputKind=="date" && _interactive?.Definition.Version==3)
        {
            var picker = new CalendarDatePicker();
            if (DateTime.TryParseExact(current,new[]{"yyyy-MM-dd","dd/MM/yyyy"}, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None,out var date)) picker.SelectedDate=date;
            picker.SelectedDateChanged += (_,_)=>Set(picker.SelectedDate?.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture) ?? "");
            editor=picker;
        }
        else if (block.InputKind == "range")
        {
            var slider = new Slider { Minimum = block.Minimum!.Value, Maximum = block.Maximum!.Value,
                Value = double.Parse(current, System.Globalization.CultureInfo.InvariantCulture) };
            if (session.Binding(block)?.Step is { } step)
            {
                slider.TickFrequency=slider.SmallChange=slider.LargeChange=step;
                slider.IsSnapToTickEnabled=true;
            }
            var readout = Text(current, 13, "#49645B");
            slider.ValueChanged += (_, args) =>
            {
                string text = session.Binding(block)?.Step is { } increment
                    ? (slider.Minimum + Math.Round((args.NewValue-slider.Minimum)/increment)*increment)
                        .ToString("0", System.Globalization.CultureInfo.InvariantCulture)
                    : args.NewValue.ToString("G12", System.Globalization.CultureInfo.InvariantCulture);
                readout.Text = text;
                Set(text);
            };
            section.Children.Add(readout);
            editor = slider;
        }
        else
        {
            bool multiline = block.InputKind == "multiline";
            var field = new TextBox { Text = current, Watermark = block.Placeholder, MaxLength = 4096,
                AcceptsReturn = multiline, TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
                MinHeight = multiline ? 86 : 42 };
            if (block.Style?.Foreground is { } color) field.Foreground = Brush(color);
            if (block.Style?.Background is { } fill) field.Background = Brush(fill);
            if (block.Style?.BorderColor is { } border) field.BorderBrush = Brush(border);
            if (block.Style?.BorderWidth is { } width) field.BorderThickness = new Thickness(width);
            if (block.Style?.Radius is { } radius) field.CornerRadius = new CornerRadius(radius);
            if (_interactive?.Definition.Version==3 && block.InputKind=="number" && block.Minimum is { } lo && block.Maximum is { } hi)
            {
                var slider=new Slider { Minimum=lo,Maximum=hi };
                Avalonia.Automation.AutomationProperties.SetName(slider,block.Title);
                bool syncing=false;
                void Sync()
                {
                    syncing=true;
                    if (double.TryParse(field.Text?.Replace(',','.'),System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture,out double v) && double.IsFinite(v)) slider.Value=Math.Clamp(v,lo,hi);
                    syncing=false;
                }
                Sync();
                slider.ValueChanged += (_,e)=> { if (!syncing) field.Text=e.NewValue.ToString("0.##",UiText.Culture); };
                field.TextChanged += (_,_)=>Sync();
                section.Children.Add(slider);
            }
            field.TextChanged += (_, _) => Set(field.Text ?? "");
            editor = field;
        }
        Avalonia.Automation.AutomationProperties.SetName(editor, block.Title);
        if (block.Clearable && editor is TextBox text)
        {
            var row = new DockPanel();
            var clear = Button("×", () => text.Text = "", current.Length > 0);
            Avalonia.Automation.AutomationProperties.SetName(clear, UiText.Get("ClearInput"));
            clear.Margin = new Thickness(6, 0, 0, 0);
            text.TextChanged += (_, _) => clear.IsEnabled = text.Text?.Length > 0;
            DockPanel.SetDock(clear, Dock.Right);
            row.Children.Add(clear);
            row.Children.Add(text);
            section.Children.Add(row);
        }
        else section.Children.Add(editor);
        if (block.Text is { } hint)
            section.Children.Add(Text(hint, 13, "#49645B"));
        return section;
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
        _sounds.Refresh();
        if (_designerFrame == null && _speaker.IsVisible != _sounds.HasVisibleCue) UpdateSpeaker();
        if (_session is { RememberAnswers:true } or { RememberNotes:true }) _session.SaveProgress();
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
        var button = new Button { Content = label, IsEnabled = enabled, Margin = new Thickness(0, 0, 6, 4) };
        button.Classes.Add("reader");
        Avalonia.Automation.AutomationProperties.SetName(button, label);
        button.Click += (_, _) => click();
        return button;
    }

    private static ComboBox Choose(string[] options, int index, Action<int> change)
    {
        var control = new ComboBox { ItemsSource = options, SelectedIndex = index, MaxDropDownHeight = 370,
            Margin = new Thickness(0, 0, 5, 3), MinHeight = 38,
            FontFamily = new FontFamily("Arial, DejaVu Sans, sans-serif") };
        control.SelectionChanged += (_, _) => { if (control.SelectedIndex >= 0) change(control.SelectedIndex); };
        return control;
    }
}
