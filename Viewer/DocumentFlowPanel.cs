using System.Windows;
using System.Windows.Controls;

namespace Documentos.Viewer;

internal sealed class DocumentFlowPanel(FlowLayout layout) : Panel
{
    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsFinite(availableSize.Width) ? availableSize.Width : 920;
        return ArrangeRows(width, arrange: false);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        ArrangeRows(finalSize.Width, arrange: true);
        return finalSize;
    }

    private Size ArrangeRows(double width, bool arrange)
    {
        UIElement[] children = InternalChildren.Cast<UIElement>().ToArray();
        if (layout.Reverse) Array.Reverse(children);
        if (children.Length == 0) return default;

        int fitting = layout.MinimumWidth <= 0 ? children.Length :
            (int)Math.Max(1, Math.Floor((width + layout.Gap) / (layout.MinimumWidth + layout.Gap)));
        int columns = Math.Min(children.Length, Math.Min(fitting, layout.Columns > 0 ? layout.Columns : 12));
        double cellWidth = Math.Max(0, (width - (columns - 1) * layout.Gap) / columns);
        double top = 0;
        for (int first = 0; first < children.Length; first += columns)
        {
            int count = Math.Min(columns, children.Length - first);
            double height = 0;
            for (int column = 0; column < count; column++)
            {
                var cell = children[first + column];
                if (!arrange) cell.Measure(new Size(cellWidth, double.PositiveInfinity));
                height = Math.Max(height, cell.DesiredSize.Height);
            }
            if (arrange)
                for (int column = 0; column < count; column++)
                    children[first + column].Arrange(new Rect(column * (cellWidth + layout.Gap), top, cellWidth, height));
            top += height + layout.Gap;
        }
        return new Size(width, Math.Max(0, top - layout.Gap));
    }
}
