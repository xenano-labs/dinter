using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Documentos;

namespace Dinter.Portable;

public sealed partial class ReaderView
{
    private StackPanel Table(Block table)
    {
        ReaderSession session = _session!;
        IReadOnlyList<Field> fields = session.Columns(table);
        var columns = TableLayout.Columns(fields, table.Compare);
        double[] widths = TableLayout.Widths(columns, 0);
        const int pageSize = 20;
        bool narrow=false;
        int page = 0;
        var pane = new StackPanel { Spacing = 8 };
        var rows = new StackPanel { Spacing = 2 };
        var paging = new WrapPanel();
        var compare = Button(UiText.Get("Compare"), () => ShowRecords(table, session.Selected(table), UiText.Get("Comparison")));
        var pageNumber = Text("");
        var previous = Button(UiText.Get("Previous"), () => { });
        var next = Button(UiText.Get("Next"), () => { });
        previous.Click += (_, _) => { page--; Draw(); };
        next.Click += (_, _) => { page++; Draw(); };
        paging.Children.Add(previous);
        paging.Children.Add(next);
        paging.Children.Add(pageNumber);

        pane.Children.Add(Text(table.Title!, 21, bold: true));
        if (table.Search)
        {
            var search = new TextBox { Watermark = UiText.Get("SearchTable"), Text = session.TableQuery(table), MaxWidth = 390,
                HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 210 };
            search.TextChanged += (_, _) => { session.SearchTable(table, search.Text ?? ""); page = 0; Refresh(); };
            pane.Children.Add(search);
        }
        if (table.Sort)
        {
            (Field? Field, bool Descending)[] options = [(null, false), ..fields.SelectMany(field => new[] { (field, false), (field, true) })];
            var labels = options.Select(order => order.Field is null ? UiText.Get("OriginalOrder") :
                UiText.Format(order.Descending ? "OrderDescending" : "OrderAscending", order.Field.Label)).ToArray();
            int current = session.CurrentSort(table) is { } sort ? Math.Max(0, Array.IndexOf(options, (sort.Field, sort.Descending))) : 0;
            pane.Children.Add(Choose(labels, current, index =>
            {
                var (field, descending) = options[index];
                if (field is null) session.ClearSort(table);
                else session.Sort(table, field, descending);
                page = 0;
                Draw();
            }));
        }
        if (table.Compare) pane.Children.Add(compare);
        var scrolling = new ScrollViewer { Content = rows, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
        scrolling.SizeChanged += (_, args) =>
        {
            if (args.NewSize.Width == args.PreviousSize.Width) return;
            bool compact=session.IsLive && args.NewSize.Width is >0 and <600 && columns.Length>3;
            widths = TableLayout.Widths(columns, args.NewSize.Width - 12);
            if (compact!=narrow)
            {
                narrow=compact;
                scrolling.HorizontalScrollBarVisibility=narrow ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
                Draw();
                return;
            }
            if (narrow) return;
            foreach (var border in rows.Children.OfType<Border>())
            {
                if (border.Child is not StackPanel line) continue;
                for (int i = 0; i < line.Children.Count; i++) line.Children[i].Width = widths[i];
            }
        };
        pane.Children.Add(scrolling);
        pane.Children.Add(paging);
        _refresh.Add(Draw);
        Draw();
        return pane;

        void Selected()
        {
            int count = session.Selected(table).Count;
            string label = count == 0 ? UiText.Get("Compare") : UiText.Format("ComparisonCount", count);
            label+=session.HiddenSelection(table);
            compare.Content = Text(label, 14);
            Avalonia.Automation.AutomationProperties.SetName(compare, label);
            compare.IsEnabled = count >= 2;
        }

        void Draw()
        {
            var visible = session.Visible(table);
            int last = Math.Max(0, (visible.Count - 1) / pageSize);
            page = Math.Clamp(page, 0, last);
            rows.Children.Clear();
            if (visible.Count == 0) rows.Children.Add(Text(UiText.Get("NoRows")));
            else
            {
                if (!narrow) rows.Children.Add(new Border { Background = Brush(table.Style?.TableHeaderBackground ?? "#E5EFE7"),
                    Child = TableLine(columns.Select(column => column.Heading), widths, header: true) });
                foreach (VisibleRow row in visible.Skip(page * pageSize).Take(pageSize))
                {
                    var line = narrow ? new StackPanel {Spacing=4, Margin=new Thickness(10)} :
                        TableLine(fields.Select(field => ReaderSession.Display(row.Value(field.Id), field)), widths);
                    if(narrow) foreach (var field in fields)
                    {
                        line.Children.Add(Text(field.Label,13,bold:true));
                        line.Children.Add(Text(ReaderSession.Display(row.Value(field.Id),field)));
                    }
                    if (table.Compare)
                    {
                        var check = new CheckBox { IsChecked = session.IsSelected(table, row.Index), Width = widths[^2] };
                        Avalonia.Automation.AutomationProperties.SetName(check, UiText.Format("CompareRow", RowName(table, row)));
                        check.IsCheckedChanged += (_, _) => { session.Select(table, row.Index, check.IsChecked == true); Selected(); };
                        line.Children.Add(check);
                    }
                    var detail = Button(UiText.Get("View"), () => ShowRecords(table, [row], RowName(table, row)));
                    detail.Width = widths[^1];
                    line.Children.Add(detail);
                    rows.Children.Add(new Border { Child = line, Background = Brush("#FFFFFF") });
                }
            }
            paging.IsVisible = last > 0;
            previous.IsEnabled = page > 0;
            next.IsEnabled = page < last;
            pageNumber.Text = UiText.Format("PageRange", page + 1, last + 1);
            Selected();
        }
    }

    private static StackPanel TableLine(IEnumerable<string> cells, double[] widths, bool header = false)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 3) };
        int index = 0;
        foreach (string value in cells)
        {
            var label = Text(value, 14, bold: header);
            label.Width = widths[index++];
            label.Padding = new Thickness(5, 6);
            label.VerticalAlignment = VerticalAlignment.Center;
            line.Children.Add(label);
        }
        return line;
    }

    private string RowName(Block table, VisibleRow row)
    {
        Field field = _session!.Columns(table)[0];
        return ReaderSession.Display(row.Value(field.Id), field);
    }

    private void ShowRecords(Block table, IReadOnlyList<VisibleRow> rows, string title)
    {
        ResetBody();
        _body.Children.Add(Button(UiText.Get("BackToTable"), () => ShowPage(_page!)));
        _body.Children.Add(Text(title, 24, bold: true));
        foreach (VisibleRow row in rows)
        {
            if (rows.Count > 1) _body.Children.Add(Text(RowName(table, row), 19, bold: true));
            foreach (Field field in rows.Count > 1 ? _session!.ComparisonFields(table) : _session!.Columns(table).Concat(_session.DetailFields(table)).DistinctBy(field => field.Id))
            {
                _body.Children.Add(Text(field.Label, 14, bold: true));
                _body.Children.Add(Text(ReaderSession.Display(row.Value(field.Id), field)));
                if (_session.CellTrace(table,row,field) is {Length:>0} trace)
                    _body.Children.Add(new Expander {Header=UiText.Format("LiveTraceField",field.Label),Content=Text(trace,14)});
            }
        }
    }
}
