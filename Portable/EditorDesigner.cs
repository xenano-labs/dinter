using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Documentos;
using static Dinter.Portable.EditorControls;

namespace Dinter.Portable;

internal sealed partial class EditorView
{
    private static readonly DataFormat<string> ToolFormat = DataFormat.CreateStringApplicationFormat("dinter-designer-tool");
    private StackPanel? _designProperties;
    private bool _designInspector = true;
    private string? _dragTool;

    private static ScrollViewer DesignerScroll(Control content) => new()
    {
        Content = content, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
    };

    private Control DesignWorkspace()
    {
        var properties = _designProperties = EditContent();
        properties.Children.Insert(0, Label(UiText.Get("AuthoringAttributes")));
        properties.Children.Add(Button("AuthoringApply", () => { Commit(); Render("content"); }));
        var page = _draft.Document.Pages.First(item => item.Id == _pageId);
        var (designPage, indices) = AuthoringDesigner.IndexPage(page);
        _preview = _reader();
        var canvas = new Border
        {
            Background = Brush.Parse("#FFFFFF"), BorderBrush = Brush.Parse("#D5E0DB"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5), Margin = new Thickness(6),
            Child = DesignerScroll(new Border { Padding = new Thickness(12), Child = _preview.DesignPage(_draft.Preview(), designPage,
                (block, visual) => DesignFrame(page.Id, indices[block], block, visual)) })
        };
        RegisterDrop(canvas, page.Id, -1, false);
        var toolbox = new StackPanel { Margin = new Thickness(7, 5), Spacing = 2 };
        toolbox.Children.Add(Label(UiText.Get("AuthoringToolbox")));
        foreach (var group in AuthoringDesigner.Toolbox)
        {
            toolbox.Children.Add(new TextBlock { Text = UiText.Get(group.Label), FontSize = 11, Margin = new Thickness(0, 7, 0, 2) });
            foreach (var spec in group.Tools)
            {
                var button = Button(spec.Label, () => UseDesignerToolAsync(spec.Kind, page.Id, _blockIndex, false));
                button.HorizontalAlignment = HorizontalAlignment.Stretch;
                button.Margin = new Thickness(0);
                if (spec.Kind != "page") RegisterDrag(button, spec.Kind);
                toolbox.Children.Add(button);
            }
        }
        var palette = DesignerScroll(toolbox);
        var inspector = DesignerScroll(properties);
        var layout = new Grid { ColumnDefinitions = new("151,*,245"), RowDefinitions = new("Auto,*,Auto") };
        Grid.SetRowSpan(palette, 3);
        Grid.SetColumn(canvas, 1);
        Grid.SetRow(canvas, 1);
        Grid.SetColumn(inspector, 2);
        Grid.SetRow(inspector, 1);
        var toggle = Button("AuthoringAttributes", () => { _designInspector = !_designInspector; Arrange(); });
        Grid.SetRow(toggle, 0);
        Grid.SetColumn(toggle, 1);
        toggle.HorizontalAlignment = HorizontalAlignment.Right;
        layout.Children.Add(palette);
        layout.Children.Add(canvas);
        layout.Children.Add(inspector);
        layout.Children.Add(toggle);
        layout.SizeChanged += (_, _) => Arrange();
        Arrange();
        return layout;

        void Arrange()
        {
            bool narrow = layout.Bounds.Width is > 0 and < 720;
            layout.ColumnDefinitions[0].Width = new GridLength(narrow ? 122 : 151);
            layout.ColumnDefinitions[2].Width = new GridLength(!narrow && _designInspector ? 245 : 0);
            inspector.IsVisible = _designInspector;
            inspector.MaxHeight = narrow ? 255 : double.PositiveInfinity;
            Grid.SetRow(inspector, narrow ? 2 : 1);
            Grid.SetColumn(inspector, narrow ? 1 : 2);
        }
    }

    private Control DesignFrame(string page, int index, Block block, Control visual)
    {
        bool selected = index == _blockIndex;
        bool container = block.Blocks is not null;
        if (block == AuthoringEditorSession.EmptyParagraph)
            visual.IsVisible = false;
        if (!container) visual.IsHitTestVisible = false;
        var inner = new StackPanel { Spacing = 3 };
        if (block.Type == "group") inner.Children.Add(Label(block.Title ?? UiText.Get("AuthoringToolGroup")));
        inner.Children.Add(visual);
        var frame = new Border
        {
            Background = Brushes.Transparent, BorderBrush = selected ? Brush.Parse("#00634A") :
                container ? Brush.Parse("#D5E0DB") : Brushes.Transparent,
            BorderThickness = new Thickness(1), Padding = new Thickness(5), Child = inner,
            MinHeight = container ? 56 : 0, MaxWidth = (block.Style?.MaxWidth ?? double.PositiveInfinity) + 10
        };
        frame.PointerPressed += (_, args) =>
        {
            if (args.Handled) return;
            args.Handled = true;
            SelectDesignBlock(page, index);
        };
        RegisterDrop(frame, page, index, !container);
        if (selected && (container || block.Type is "image" or "chart" or "video"))
        {
            var grip = new Border { Width = 12, Height = 12, Background = Brush.Parse("#00634A"),
                HorizontalAlignment = HorizontalAlignment.Right, Cursor = new Cursor(StandardCursorType.SizeWestEast) };
            ToolTip.SetTip(grip, UiText.Get("AuthoringResizeBlock"));
            inner.Children.Add(grip);
            double? start = null;
            double width = 0, previous = 0;
            grip.PointerPressed += (_, args) =>
            {
                start = args.GetPosition(this).X;
                previous = frame.MaxWidth;
                width = Math.Max(0, frame.Bounds.Width - 10);
                args.Pointer.Capture(grip);
                args.Handled = true;
            };
            grip.PointerMoved += (_, args) =>
            {
                if (start is { } point)
                    frame.MaxWidth = Math.Clamp(width + 2 * (args.GetPosition(this).X - point), 160, 1600) + 10;
            };
            grip.PointerReleased += (_, args) =>
            {
                if (start is null) return;
                start = null;
                args.Pointer.Capture(null);
                args.Handled = true;
                if (frame.MaxWidth != previous) Change(doc => AuthoringPresentation.Replace(doc, page, index,
                    item => item with { Style = (item.Style ?? new()) with { MaxWidth = Math.Round(frame.MaxWidth - 10) } }));
            };
        }
        return frame;
    }

    private void SelectDesignBlock(string page, int index)
    {
        if (_blockIndex == index) return;
        Commit();
        _pageId = page;
        _blockIndex = index;
        _rowIndex = 0;
        _designInspector = true;
        Render("content");
    }

    private void RegisterDrag(Button button, string kind)
    {
        Point? start = null;
        button.AddHandler(PointerPressedEvent, (_, args) =>
        {
            if (args.GetCurrentPoint(button).Properties.IsLeftButtonPressed) start = args.GetPosition(button);
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        button.PointerReleased += (_, _) => start = null;
        button.PointerMoved += async (_, args) =>
        {
            if (start is not { } point || !args.GetCurrentPoint(button).Properties.IsLeftButtonPressed) return;
            var delta = args.GetPosition(button) - point;
            if (Math.Abs(delta.X) < 6 && Math.Abs(delta.Y) < 6) return;
            start = null;
            args.Pointer.Capture(null);
            var transfer = new DataTransfer();
            transfer.Add(DataTransferItem.Create(ToolFormat, kind));
            _dragTool = kind;
            try { await DragDrop.DoDragDropAsync(args, transfer, DragDropEffects.Copy); }
            finally { _dragTool = null; }
        };
    }

    private void RegisterDrop(Border frame, string page, int index, bool allowBefore)
    {
        DragDrop.SetAllowDrop(frame, true);
        var stroke = frame.BorderBrush;
        DragDrop.AddDragOverHandler(frame, (_, args) =>
        {
            if (_dragTool is null || args.DataTransfer.TryGetValue(ToolFormat) != _dragTool) return;
            frame.BorderBrush = Brush.Parse("#00634A");
            args.DragEffects = DragDropEffects.Copy;
            args.Handled = true;
        });
        DragDrop.AddDragLeaveHandler(frame, (_, _) => frame.BorderBrush = stroke);
        DragDrop.AddDropHandler(frame, async (_, args) =>
        {
            if (_dragTool is not { } kind || args.DataTransfer.TryGetValue(ToolFormat) != kind) return;
            args.Handled = true;
            args.DragEffects = DragDropEffects.Copy;
            frame.BorderBrush = stroke;
            try { await UseDesignerToolAsync(kind, page, index, allowBefore && args.GetPosition(frame).Y < frame.Bounds.Height / 2); }
            catch (Exception error) when (IsEditorError(error)) { _status.Text = error.Message; }
        });
    }

    private async Task UseDesignerToolAsync(string kind, string page, int index, bool before)
    {
        Commit();
        if (kind == "page")
        {
            _pageId = _draft.AddPage();
            _blockIndex = 0;
        }
        else
        {
            int? placed = kind switch
            {
                "video" => await InsertDesignerVideoAsync(page, index, before),
                "image" or "audio" or "spreadsheet" => await InsertDesignerFileAsync(kind, page, index, before),
                "link" or "youtube" => await InsertDesignerLinkAsync(kind, page, index, before),
                _ => _draft.InsertTool(page, index, kind, before)
            };
            if (placed is not { } selection) return;
            _pageId = page;
            _blockIndex = selection;
            _rowIndex = 0;
        }
        _designInspector = true;
        Render("content");
        RecoveryStatus();
    }

    private async Task<int?> InsertDesignerVideoAsync(string page, int index, bool before)
    {
        var form = Form();
        var source = Select(form, "AuthoringToolVideo", [UiText.Get("AuthoringEmbedVideo"), UiText.Get("AuthoringLinkVideo")], 0);
        if (!await ConfirmDesignerAsync(UiText.Get("AuthoringToolVideo"), form)) return null;
        return source.SelectedIndex == 0 ? await InsertDesignerFileAsync("video", page, index, before) :
            await InsertDesignerLinkAsync("video", page, index, before);
    }

    private async Task<int?> InsertDesignerFileAsync(string kind, string page, int index, bool before)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { CanOpen: true } picker) return null;
        string title = UiText.Get(AuthoringDesigner.Toolbox.SelectMany(group => group.Tools).Single(item => item.Kind == kind).Label);
        var type = new FilePickerFileType(title)
        {
            Patterns = kind switch { "image" => AuthoringAttachment.ImagePatterns, "audio" => ["*.wav"], "video" => ["*.mp4"], _ => ["*.csv", "*.xlsx", "*.xls"] }
        };
        if (await picker.OpenFilePickerAsync(new FilePickerOpenOptions { Title = title, FileTypeFilter = [type] }) is not [var file])
            return null;
        using (file)
        {
            if (kind == "image")
                return _draft.InsertDesignerImage(page, index, await ReadAttachmentAsync(file, imagesOnly: true), before);
            await using var stream = await file.OpenReadAsync();
            if (kind == "spreadsheet")
            {
                var dataset = await AuthoringDesigner.ReadSpreadsheetAsync<Dataset?>(stream, file.Name, async path =>
                {
                    var sheets = AuthoringSpreadsheet.Sheets(path, _lifetime.Token);
                    int sheet = 0;
                    if (sheets.Length > 1)
                    {
                        var form = Form();
                        var selector = Select(form, "AuthoringSpreadsheetSheet", sheets, 0);
                        if (!await ConfirmDesignerAsync(title, form)) return null;
                        sheet = selector.SelectedIndex;
                    }
                    return AuthoringSpreadsheet.Read(path, sheet, _lifetime.Token);
                }, _lifetime.Token);
                return dataset is null ? null : _draft.InsertDesignerTable(page, index, dataset, Path.GetFileNameWithoutExtension(file.Name), before);
            }
            var data = await AuthoringDesigner.ReadMediaAsync(stream, file.Name, _lifetime.Token);
            var media = Form();
            media.Children.Add(Label(_draft.DescribeMediaSize(data.LongLength)));
            var caption = Field(media, "AuthoringTitleLabel", Path.GetFileNameWithoutExtension(file.Name));
            var description = Field(media, kind == "audio" ? "AuthoringMediaTranscript" : "AuthoringMediaDescription", "", multiline: true);
            return await ConfirmDesignerAsync(title, media)
                ? _draft.InsertDesignerMedia(page, index, file.Name, data, caption.Text ?? "", description.Text ?? "", before) : null;
        }
    }

    private async Task<int?> InsertDesignerLinkAsync(string kind, string page, int index, bool before)
    {
        var form = Form();
        var title = Field(form, "AuthoringTitleLabel", "");
        var address = Field(form, kind switch { "youtube" => "AuthoringYouTubeAddress", "video" => "AuthoringVideoAddress", _ => "AuthoringLinkExternal" }, "");
        var pages = _draft.Document.Pages;
        var target = kind == "link" ? Select(form, "AuthoringLinkPage", pages.Select(item => item.Title).ToArray(), 0) : null;
        return await ConfirmDesignerAsync(UiText.Get(kind switch { "youtube" => "AuthoringToolYouTube", "video" => "AuthoringLinkVideo", _ => "AuthoringToolLink" }), form)
            ? _draft.InsertDesignerLink(page, index, kind, title.Text ?? "", address.Text,
                target is null ? null : pages[target.SelectedIndex].Id, before) : null;
    }

    private async Task<bool> ConfirmDesignerAsync(string title, StackPanel form)
    {
        if (TopLevel.GetTopLevel(this) is not Window parent) return false;
        var dialog = new Window { Title = title, Width = 500, SizeToContent = SizeToContent.Height, MaxHeight = 620,
            WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var actions = new WrapPanel();
        actions.Children.Add(Button("AuthoringToolInsert", () => dialog.Close(true), primary: true));
        actions.Children.Add(Button("Cancel", () => dialog.Close(false)));
        form.Children.Add(actions);
        dialog.Content = DesignerScroll(form);
        return await dialog.ShowDialog<bool>(parent);
    }
}
