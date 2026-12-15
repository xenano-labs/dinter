using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Documentos.Viewer;

public partial class AuthoringView
{
    private DocumentView? _canvasRenderer;
    private Document? _canvasDocument;
    private Node? _canvasParent;
    private readonly Dictionary<Block, Node> _designerPaths = new(ReferenceEqualityComparer.Instance);
    private readonly List<DesignerFrame> _designerFrames = [];
    private sealed record DesignerFrame(Node Node, Block Block, FrameworkElement Element);
    private ContentControl? _selectionHost;
    private bool? _inspectorPreference;
    private bool _syncingCanvasPages;
    private bool _revealCanvasSelection;
    private Point? _canvasMoveStart;
    private Node? _draggedCanvasBlock;
    private Button? _draggedTool;
    private (Button Tool, Point Start)? _toolPress;
    private Node? _toolDestination;

    private void ContentWorkspace_SizeChanged(object sender, SizeChangedEventArgs e) => LayoutInspector(e.NewSize.Width);

    private void LayoutInspector(double width)
    {
        if (Inspector is null) return;
        bool compact = width < 660;
        InspectorColumn.Width = new GridLength(!compact && InspectorToggle.IsChecked == true ? 244 : 0);
        Grid.SetRow(Inspector, compact ? 2 : 1);
        Grid.SetColumn(Inspector, compact ? 1 : 2);
        Inspector.Margin = compact ? new(4, 8, 4, 0) : new(10, 0, 0, 0);
        Inspector.MaxHeight = compact ? 185 : double.PositiveInfinity;
    }

    private void InspectorToggle_Click(object sender, RoutedEventArgs e)
    {
        _inspectorPreference = InspectorToggle.IsChecked == true;
        ShowInspector(_inspectorPreference.Value);
    }

    private void ShowInspector(bool show)
    {
        InspectorToggle.IsChecked = show;
        Inspector.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        LayoutInspector(ContentWorkspace.ActualWidth);
    }

    private void LoadWorkspace(Document? document, Node? selected, Page? page, Block? block)
    {
        _elementStyle = block is null ? page?.Style : block.Style;
        Attributes.Visibility = page is null ? Visibility.Collapsed : Visibility.Visible;
        ElementWidth.Text = Dimension(_elementStyle?.MaxWidth);
        ElementFontSize.Text = Dimension(_elementStyle?.FontSize);
        ElementInk.Text = _elementStyle?.Foreground ?? "";
        ElementFill.Text = _elementStyle?.Background ?? "";
        ElementAlignment.SelectedValue = _elementStyle?.Alignment ?? "";
        RefreshAttachedImageTool();

        bool inline = block?.Type is "text" or "table" or "chart";
        var host = inline ? CanvasFields : InspectorFields;
        if (!ReferenceEquals(host.Content, Fields))
        {
            (inline ? InspectorFields : CanvasFields).Content = null;
            host.Content = Fields;
        }
        if (_selectionHost is not null) _selectionHost.Content = null;
        _selectionHost = null;
        _designerPaths.Clear();
        _designerFrames.Clear();
        CanvasBefore.Children.Clear();
        CanvasAfter.Children.Clear();
        CanvasCurrent.Content = null;
        CanvasSelectedVisual.Children.Clear();
        CanvasContents.MaxWidth = double.PositiveInfinity;
        CanvasSelection.Visibility = block is null ? Visibility.Collapsed : Visibility.Visible;
        CanvasMove.Visibility = Visibility.Collapsed;
        CanvasChildren.Visibility = block?.Blocks is { Length: > 0 } ? Visibility.Visible : Visibility.Collapsed;
        ShowInspector(_inspectorPreference ?? true);
        _canvasParent = null;
        if (document is null)
        {
            CanvasPages.ItemsSource = null;
            CanvasPage.Content = "";
            CanvasSheet.Background = (Brush)FindResource("Paper");
            SyncCanvasNavigation();
            return;
        }

        int pageIndex = Math.Max(0, selected?.Page ?? -1);
        var currentPage = document.Pages[pageIndex];
        _syncingCanvasPages = true;
        try
        {
            CanvasPages.ItemsSource = document.Pages;
            CanvasPages.SelectedIndex = pageIndex;
        }
        finally { _syncingCanvasPages = false; }

        _canvasRenderer ??= new DocumentView();
        if (!ReferenceEquals(_canvasDocument, document))
        {
            _canvasRenderer.PrepareDesignSurface(document, _draft.AssetsFor(document));
            _canvasDocument = document;
        }
        var path = selected?.Path ?? [];
        int[] parentPath = path.Length > 0 ? path[..^1] : [];
        var parent = parentPath.Length == 0 ? null : GetBlock(document, new(pageIndex, parentPath));
        if (parent is not null) _canvasParent = new(pageIndex, parentPath);
        var pageStyle = DocumentPresentation.PageStyle(document, currentPage);
        CanvasSheet.Background = DocumentView.CssBrush(pageStyle?.Background) ?? (Brush)FindResource("Paper");
        CanvasPage.Foreground = DocumentView.CssBrush(pageStyle?.Foreground) ?? (Brush)FindResource("Ink");
        CanvasContents.MaxWidth = ConstrainContents(double.PositiveInfinity, pageStyle);
        CanvasPage.Content = new TextBlock { Text = currentPage.Title, TextWrapping = TextWrapping.Wrap };
        SyncCanvasNavigation();

        var designBlocks = IndexBlocks(currentPage.Blocks, []);
        _canvasRenderer.IndexDesignPage(currentPage with { Blocks = designBlocks });
        int activeRoot = path.Length > 0 ? path[0] : -1;
        for (int i = 0; i < designBlocks.Length; i++)
        {
            var item = designBlocks[i];
            if (activeRoot == -1 && designBlocks.Length == 1 && item == AuthoringEditorSession.EmptyParagraph) continue;
            var rendered = _canvasRenderer.RenderDesignBlock(item, CreateDesignerFrame, ActiveTab);
            if (i == activeRoot) CanvasCurrent.Content = rendered;
            else (i < activeRoot ? CanvasBefore : CanvasAfter).Children.Add(rendered);
        }
        if (block is not null) RevealCanvasSelection();

        Block[] IndexBlocks(Block[] blocks, int[] parentIndices)
        {
            var indexed = new Block[blocks.Length];
            for (int index = 0; index < blocks.Length; index++)
            {
                var item = blocks[index];
                int[] next = [..parentIndices, index];
                var copy = item with { Blocks = item.Blocks is { } children ? IndexBlocks(children, next) : null };
                indexed[index] = copy;
                _designerPaths.Add(copy, new(pageIndex, next));
            }
            return indexed;
        }

        int? ActiveTab(Block tabs)
        {
            var tabPath = _designerPaths[tabs].Path;
            return path.Length > tabPath.Length && path.AsSpan(0, tabPath.Length).SequenceEqual(tabPath)
                ? path[tabPath.Length] : null;
        }
    }

    private FrameworkElement CreateDesignerFrame(Block block, FrameworkElement visual)
    {
        if (!_designerPaths.TryGetValue(block, out var node)) return visual;
        bool selected = Selection is { } current && current.Page == node.Page && current.Path.SequenceEqual(node.Path);
        bool container = block.Blocks is not null;
        bool blank = block == AuthoringEditorSession.EmptyParagraph;
        if (block.Type == "group")
        {
            var group = new StackPanel { MinHeight = 42, MaxWidth = visual.MaxWidth };
            group.Children.Add(new TextBlock
            {
                Text = block.Title ?? UiText.Get("AuthoringToolGroup"),
                Foreground = (Brush)FindResource("Muted"), Background = (Brush)FindResource("Paper"),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new(3, 3, 0, 0)
            });
            group.Children.Add(visual);
            visual = group;
        }
        FrameworkElement frame;
        if (selected)
        {
            var host = new ContentControl { Content = CanvasSelection, HorizontalContentAlignment = HorizontalAlignment.Stretch };
            _selectionHost = host;
            if (double.IsFinite(visual.MaxWidth)) host.MaxWidth = visual.MaxWidth + 18;
            else if (block.Type is "selector" or "link" or "metric") host.HorizontalAlignment = HorizontalAlignment.Left;
            if (block.Type == "text")
            {
                var style = _canvasRenderer!.DesignStyle(block);
                CanvasText.Foreground = DocumentView.CssBrush(style?.Foreground) ?? (Brush)FindResource("Ink");
                CanvasText.CaretBrush = CanvasText.Foreground;
                CanvasText.Background = DocumentView.CssBrush(style?.Background) ?? Brushes.Transparent;
            }
            else if (block.Type != "table") RenderSelectedVisual(block, visual);
            frame = host;
            bool canMoveOutside = node.Path.Length > 1 &&
                GetBlock(_draft.Definition!, new(node.Page, node.Path[..^1])).Type != "tabs";
            CanvasMove.Visibility = canMoveOutside || Siblings(node).Length > 1 ? Visibility.Visible : Visibility.Collapsed;
        }
        else if (container)
        {
            var border = new Border
            {
                Background = Brushes.Transparent, Child = visual, Padding = new(5, 3, 5, 2),
                MinHeight = 50, MaxWidth = visual.MaxWidth + 12,
                BorderBrush = (Brush)FindResource("Line"), BorderThickness = new(1),
                CornerRadius = new(3), Margin = new(0, 0, 0, 5), Focusable = true
            };
            border.MouseLeftButtonDown += (_, args) =>
            {
                args.Handled = true;
                SelectOnCanvas(node);
            };
            border.KeyDown += (_, args) =>
            {
                if (args.Key != Key.Enter) return;
                args.Handled = true;
                SelectOnCanvas(node);
            };
            frame = border;
        }
        else
        {
            visual.IsHitTestVisible = false;
            KeyboardNavigation.SetTabNavigation(visual, KeyboardNavigationMode.None);
            var card = new Button
            {
                Content = visual, Style = (Style)FindResource("CanvasCard"), Cursor = Cursors.Hand,
                Visibility = blank ? Visibility.Collapsed : Visibility.Visible
            };
            card.Click += (_, _) => SelectOnCanvas(node);
            frame = card;
        }
        frame.Tag = node;
        AutomationProperties.SetName(frame, AuthoringEditorSession.BlockCaption(block));
        _designerFrames.Add(new(node, block, frame));
        return frame;
    }

    private Block[] Siblings(Node node)
    {
        var document = _draft.Definition!;
        return node.Path.Length < 2 ? document.Pages[node.Page].Blocks :
            GetBlock(document, new(node.Page, node.Path[..^1])).Blocks!;
    }

    private static double ConstrainContents(double width, BlockStyle? style)
    {
        double margins = style?.Margin is { } margin ? margin[1] + margin[3] : 0;
        double padding = style?.Padding is { } pad ? pad[1] + pad[3] : 0;
        return Math.Max(0, Math.Min(width - margins, style?.MaxWidth ?? double.PositiveInfinity) -
            padding - 2 * (style?.BorderWidth ?? 0));
    }

    private void RenderSelectedVisual(Block block, FrameworkElement visual)
    {
        CanvasSelectedVisual.Children.Add(visual);
        if (block.Type is not ("image" or "video" or "chart" or "section" or "group" or "tabs")) return;

        var grip = new Thumb
        {
            Width = 11, Height = 11, VerticalAlignment = VerticalAlignment.Bottom,
            HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 0, 0, 4),
            Cursor = Cursors.SizeWE, Background = (Brush)FindResource("Accent"),
            ToolTip = UiText.Get("AuthoringResizeBlock")
        };
        AutomationProperties.SetName(grip, UiText.Get("AuthoringResizeBlock"));
        CanvasSelectedVisual.Children.Remove(visual);
        var layout = new Grid { MaxWidth = visual.MaxWidth + 6 };
        if (block.Blocks is not null) layout.MinHeight = 58;
        var host = _selectionHost!;
        visual.HorizontalAlignment = HorizontalAlignment.Stretch;
        visual.Margin = new(0, 0, 6, 9);
        layout.Children.Add(visual);
        layout.Children.Add(grip);
        CanvasSelectedVisual.Children.Add(layout);

        double originalWidth = 0, movement = 0;
        double previousLimit = double.PositiveInfinity;
        double previousHostLimit = double.PositiveInfinity;
        grip.DragStarted += (_, _) =>
        {
            originalWidth = visual.ActualWidth;
            previousLimit = visual.MaxWidth;
            previousHostLimit = host.MaxWidth;
            movement = 0;
        };
        grip.DragDelta += (_, args) =>
        {
            movement += args.HorizontalChange;
            visual.MaxWidth = double.PositiveInfinity;
            layout.MaxWidth = ResizeWidth(originalWidth, movement) + 6;
            host.MaxWidth = layout.MaxWidth + 12;
        };
        grip.DragCompleted += (_, args) =>
        {
            visual.MaxWidth = previousLimit;
            layout.MaxWidth = previousLimit + 6;
            host.MaxWidth = previousHostLimit;
            if (args.Canceled || movement == 0) return;
            Run(() =>
            {
                ElementWidth.Text = Dimension(ResizeWidth(originalWidth, movement));
                CommitEdits();
            });
        };
        double ResizeWidth(double width, double delta) => Math.Clamp(Math.Round(width + 2 * delta), 160,
            Math.Clamp(Math.Floor(LayoutInformation.GetLayoutSlot(host).Width - 18), 160, 1600));
    }

    private void SyncCanvasNavigation()
    {
        CanvasParent.Visibility = _canvasParent is null ? Visibility.Collapsed : Visibility.Visible;
        CanvasPages.Visibility = CanvasPages.Items.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RevealCanvasSelection()
    {
        if (_revealCanvasSelection) return;
        _revealCanvasSelection = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            _revealCanvasSelection = false;
            if (CanvasSelection.Visibility != Visibility.Visible || !CanvasScroll.IsAncestorOf(CanvasSelection) ||
                CanvasScroll.ViewportHeight <= 0) return;
            double top = CanvasSelection.TranslatePoint(new Point(), CanvasScroll).Y;
            if (top < 0 || top + CanvasSelection.ActualHeight > CanvasScroll.ViewportHeight)
                CanvasScroll.ScrollToVerticalOffset(CanvasScroll.VerticalOffset + top - 12);
        });
    }

    private bool SelectOnCanvas(Node target)
    {
        if (!Run(() => CommitEdits(refreshTree: false))) return false;
        Refresh(target);
        if (target.Path.Length == 0) CanvasScroll.ScrollToTop();
        else
        {
            if (CanvasText.Visibility == Visibility.Visible) CanvasText.Focus();
            else if (TableFields.Visibility == Visibility.Visible) TableGrid.Focus();
        }
        return true;
    }

    internal bool SelectDesignerBlock(int page, params int[] path) => SelectOnCanvas(new(page, path));

    private void CanvasPages_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingCanvasPages || _updating || CanvasPages.SelectedIndex < 0) return;
        int pageIndex = CanvasPages.SelectedIndex;
        SelectOnCanvas(new(pageIndex, []));
        _syncingCanvasPages = true;
        try { CanvasPages.SelectedIndex = Math.Max(0, Selection?.Page ?? 0); }
        finally { _syncingCanvasPages = false; }
    }

    private void CanvasPage_Click(object sender, RoutedEventArgs e)
    {
        if (SelectOnCanvas(new(Math.Max(0, CanvasPages.SelectedIndex), [])))
            ShowInspector(true);
    }

    private void CanvasMove_MouseDown(object sender, MouseButtonEventArgs e)
    {
        _canvasMoveStart = e.GetPosition(CanvasSheet);
        CanvasMove.CaptureMouse();
        e.Handled = true;
    }

    private void CanvasMove_MouseUp(object sender, MouseButtonEventArgs e)
    {
        _canvasMoveStart = null;
        CanvasMove.ReleaseMouseCapture();
    }

    private void CanvasMove_MouseMove(object sender, MouseEventArgs e)
    {
        if (_canvasMoveStart is not { } start || e.LeftButton != MouseButtonState.Pressed ||
            Selection is not { Path.Length: > 0 } selected ||
            Math.Abs(e.GetPosition(CanvasSheet).Y - start.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;
        _canvasMoveStart = null;
        CanvasMove.ReleaseMouseCapture();
        if (!Run(() => CommitEdits())) return;
        _draggedCanvasBlock = selected;
        try { DragDrop.DoDragDrop(CanvasMove, new DataObject(BlockDragFormat, CanvasMove.Name), DragDropEffects.Move); }
        finally
        {
            _draggedCanvasBlock = null;
            CanvasDropLine.Visibility = Visibility.Collapsed;
        }
    }

    private const string ToolDragFormat = "Dinter.Designer.Tool";
    private const string BlockDragFormat = "Dinter.CanvasBlock";

    private void Toolbox_MouseDown(object sender, MouseButtonEventArgs e)
    {
        _toolPress = null;
        for (var element = e.OriginalSource as DependencyObject; element is Visual; element = VisualTreeHelper.GetParent(element))
        {
            if (element is not Button button) continue;
            if (button != AddPageTool && button.IsEnabled) _toolPress = (button, e.GetPosition(InsertionTools));
            break;
        }
    }

    private void Toolbox_MouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            _toolPress = null;
            return;
        }
        if (_toolPress is not { } press) return;
        var offset = e.GetPosition(InsertionTools) - press.Start;
        if (Math.Abs(offset.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(offset.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        _toolPress = null;
        press.Tool.ReleaseMouseCapture();
        _draggedTool = press.Tool;
        e.Handled = true;
        try { DragDrop.DoDragDrop(press.Tool, new DataObject(ToolDragFormat, press.Tool.Name), DragDropEffects.Copy); }
        finally
        {
            _draggedTool = null;
            CanvasDropLine.Visibility = Visibility.Collapsed;
        }
    }

    private (Node Destination, Rect Indicator) GetDropTarget(Point pointer)
    {
        int page = Math.Max(0, CanvasPages.SelectedIndex);
        var visible = _designerFrames.Where(frame => CanvasSheet.IsAncestorOf(frame.Element) &&
            frame.Element.ActualWidth > 0 && frame.Element.ActualHeight > 0)
            .Select(frame => (Frame: frame, Bounds: new Rect(frame.Element.TranslatePoint(new Point(), CanvasSheet),
                frame.Element.RenderSize))).ToArray();
        foreach (var (frame, bounds) in visible.Where(item => item.Bounds.Contains(pointer))
                     .OrderByDescending(item => item.Frame.Node.Path.Length))
        {
            if (frame.Block.Type is "group" or "section" &&
                (frame.Block.Blocks is [var first] && first == AuthoringEditorSession.EmptyParagraph ||
                 pointer.Y > bounds.Top + 8 && pointer.Y < bounds.Bottom - 8))
            {
                return (new(page, [..frame.Node.Path, frame.Block.Blocks!.Length]), bounds);
            }
            int position = frame.Node.Path[^1];
            bool after = pointer.Y >= bounds.Top + bounds.Height / 2;
            return (new(page, [..frame.Node.Path[..^1], position + (after ? 1 : 0)]),
                new(bounds.Left, after ? bounds.Bottom : bounds.Top, bounds.Width, 2));
        }
        var roots = visible.Where(item => item.Frame.Node.Path.Length == 1).OrderBy(item => item.Bounds.Top);
        foreach (var (frame, bounds) in roots)
            if (pointer.Y < bounds.Top)
                return (new(page, [frame.Node.Path[0]]), new(bounds.Left, bounds.Top, bounds.Width, 2));
        double y = CanvasContents.TranslatePoint(new Point(0, CanvasContents.ActualHeight), CanvasSheet).Y;
        return (new(page, [_draft.Definition!.Pages[page].Blocks.Length]),
            new(12, y, Math.Max(0, CanvasSheet.ActualWidth - 24), 2));
    }

    private bool CanDrop(Node destination)
    {
        if (_draft.Definition is not { } document) return false;
        var parent = destination.Path[..^1];
        bool tabs = parent.Length > 0 && GetBlock(document, new(destination.Page, parent)).Type == "tabs";
        if (_draggedCanvasBlock is not { } source) return !tabs;
        if (source.Page != destination.Page) return false;
        if (parent.AsSpan().SequenceEqual(source.Path[..^1])) return true;
        return !tabs && !parent.AsSpan().StartsWith(source.Path) &&
            (source.Path.Length == 1 || GetBlock(document, new(source.Page, source.Path[..^1])).Type != "tabs");
    }

    private void Canvas_DragOver(object sender, DragEventArgs e)
    {
        bool move = _draggedCanvasBlock is not null && e.Data.GetDataPresent(BlockDragFormat);
        bool copy = _draggedTool is not null && e.Data.GetDataPresent(ToolDragFormat);
        if (!move && !copy) return;
        e.Handled = true;
        var (destination, indicator) = GetDropTarget(e.GetPosition(CanvasSheet));
        bool allowed = CanDrop(destination);
        e.Effects = allowed ? move ? DragDropEffects.Move : DragDropEffects.Copy : DragDropEffects.None;
        CanvasDropLine.Visibility = allowed ? Visibility.Visible : Visibility.Collapsed;
        CanvasDropLine.Width = indicator.Width;
        CanvasDropLine.Height = indicator.Height;
        Canvas.SetLeft(CanvasDropLine, indicator.Left);
        Canvas.SetTop(CanvasDropLine, indicator.Top);
    }

    private void Canvas_DragLeave(object sender, DragEventArgs e) => CanvasDropLine.Visibility = Visibility.Collapsed;

    private void Canvas_Drop(object sender, DragEventArgs e)
    {
        var pointer = e.GetPosition(CanvasSheet);
        if (_draggedTool is { } tool && e.Data.GetDataPresent(ToolDragFormat))
        {
            e.Handled = true;
            DropToolAt(tool, pointer);
        }
        else if (_draggedCanvasBlock is { } origin && e.Data.GetDataPresent(BlockDragFormat))
        {
            e.Handled = true;
            var (destination, _) = GetDropTarget(pointer);
            if (CanDrop(destination)) MoveCanvasBlock(origin, destination);
        }
    }

    internal void DropToolAt(Button tool, Point pointer)
    {
        var (destination, _) = GetDropTarget(pointer);
        if (!CanDrop(destination)) return;
        _toolDestination = destination;
        try { tool.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, tool)); }
        finally { _toolDestination = null; }
    }

    internal void MoveCanvasBlock(int insertionIndex)
    {
        if (Selection is { Path.Length: > 0 } source)
            MoveCanvasBlock(source, new(source.Page, [..source.Path[..^1], insertionIndex]));
    }

    private void MoveCanvasBlock(Node source, Node destination) => Run(() =>
    {
        CommitEdits();
        if (_draft.Definition is not { } document) return;
        var page = document.Pages[source.Page];
        int position = source.Path[^1], insertAt = destination.Path[^1];
        var block = GetBlock(document, source);
        if (source.Path.AsSpan(0, source.Path.Length - 1).SequenceEqual(destination.Path[..^1]))
        {
            int target = insertAt > position ? insertAt - 1 : insertAt;
            if (target == position) return;
            int index = Array.FindIndex(AuthoringEditorSession.BlocksForEditing(page).ToArray(), item => ReferenceEquals(item, block));
            Apply(AuthoringPresentation.MoveTo(document, page.Id, index, target), new(source.Page, [..source.Path[..^1], target]));
            return;
        }

        int[] path = [..destination.Path];
        int sourceDepth = source.Path.Length - 1;
        if (Siblings(source).Length > 1 && path.Length > sourceDepth &&
            path.AsSpan(0, sourceDepth).SequenceEqual(source.Path.AsSpan(0, sourceDepth)) && path[sourceDepth] > position)
            path[sourceDepth]--;

        Block[] updated = EditChildren(page.Blocks, source.Path[..^1], siblings =>
        {
            Block[] rest = [..siblings[..position], ..siblings[(position + 1)..]];
            return rest.Length == 0 ? [AuthoringEditorSession.EmptyParagraph] : rest;
        });
        updated = EditChildren(updated, path[..^1], siblings =>
        {
            if (siblings is [var blank] && blank == AuthoringEditorSession.EmptyParagraph)
            {
                path[^1] = 0;
                return [block];
            }
            return [..siblings[..path[^1]], block, ..siblings[path[^1]..]];
        });
        var revised = ChangePage(document, source.Page, old => old with { Blocks = updated });
        Apply(DocumentPresentation.Upgrade(revised), new(source.Page, path));
    });

    private static Block[] EditChildren(Block[] root, int[] parent, Func<Block[], Block[]> update) =>
        parent.Length == 0 ? update(root) : ChangeBlocks(root, parent, block => block with { Blocks = update(block.Blocks!) });

    private void CanvasParent_Click(object sender, RoutedEventArgs e)
    {
        if (_canvasParent is { } parent) SelectOnCanvas(parent);
    }

    private void CanvasChildren_Click(object sender, RoutedEventArgs e)
    {
        if (Selection is { } parent) SelectOnCanvas(new(parent.Page, [..parent.Path, 0]));
    }

}
