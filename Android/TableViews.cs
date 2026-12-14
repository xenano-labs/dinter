using Android.App;
using Android.Views;
using Android.Widget;
using Documentos;
using TableLayout = Documentos.TableLayout;

namespace Dinter.Mobile;

public sealed partial class MainActivity
{
    private const int TablePageSize = 20;
    private sealed record Order(Field? Field, bool Descending)
    {
        internal string Label => Field is null ? UiText.Get("OriginalOrder") :
            UiText.Format(Descending ? "OrderDescending" : "OrderAscending", Field.Label);
    }

    private LinearLayout Table(Block block)
    {
        ReaderSession session = _session!;
        IReadOnlyList<Field> fields = session.Columns(block);
        float screen = Resources!.DisplayMetrics!.WidthPixels / Resources.DisplayMetrics.Density;
        var columns = TableLayout.Columns(fields, block.Compare);
        bool narrow=session.IsLive && screen<600 && columns.Length>3;
        double[] widths = TableLayout.Widths(columns, screen - 28);
        var table = Column();
        table.AddView(Label(block.Title!, 21, true));

        var rows = Column();
        var horizontal = new HorizontalScrollView(this) { FillViewport = true };
        horizontal.AddView(rows, -2, -2);
        var paging = Row();
        int page = 0;
        var count = Label("");
        var compare = Action(UiText.Get("Compare"), () => ShowComparison(block), primary: true);
        Button previous = null!;
        Button next = null!;
        void DrawRows()
        {
            IReadOnlyList<VisibleRow> visible = session.Visible(block);
            int last = Math.Max(0, (visible.Count - 1) / TablePageSize);
            page = Math.Clamp(page, 0, last);
            rows.RemoveAllViews();
            if (visible.Count == 0) rows.AddView(Label(UiText.Get("NoRows")));
            else
            {
                var heading = TableLine(columns.Select(column => column.Heading), widths, heading: true);
                heading.SetBackgroundColor(Color(block.Style?.TableHeaderBackground ?? "#E5EFE7"));
                if (!narrow) rows.AddView(heading);
                foreach (VisibleRow row in visible.Skip(page * TablePageSize).Take(TablePageSize))
                {
                    var values = narrow ? Column() : TableLine(fields.Select(field => ReaderSession.Display(row.Value(field.Id), field)), widths);
                    if (narrow)
                    {
                        values.SetPadding(Dp(12),Dp(10),Dp(12),Dp(10));
                        foreach (var field in fields)
                        {
                            values.AddView(Label(field.Label,13,true,Muted));
                            values.AddView(Label(ReaderSession.Display(row.Value(field.Id),field),16));
                        }
                    }
                    void Shade() => values.SetBackgroundColor(Color(session.IsSelected(block, row.Index)
                        ? Soft : row.Index % 2 == 0 ? Surface : "#F2F6F2"));
                    Shade();
                    if (block.Compare)
                    {
                        var check = new CheckBox(this) { Checked = session.IsSelected(block, row.Index),
                            ContentDescription = UiText.Format("CompareRow", RowName(block, row)) };
                        check.CheckedChange += (_, args) =>
                        {
                            session.Select(block, row.Index, args.IsChecked);
                            Shade();
                            UpdateCompare();
                        };
                        values.AddView(check, Dp(widths[^2]), -2);
                    }
                    values.AddView(Action(UiText.Get("View"), () => ShowDetail(block, row)), Dp(widths[^1]), -2);
                    rows.AddView(values);
                }
            }
            count.Text = last == 0 ? "" : UiText.Format("PageRange", page + 1, last + 1);
            paging.Visibility = last > 0 ? ViewStates.Visible : ViewStates.Gone;
            previous.Enabled = page > 0;
            next.Enabled = page < last;
            UpdateCompare();
        }

        void UpdateCompare()
        {
            int selected = session.Selected(block).Count;
            compare.Enabled = selected >= 2;
            compare.Text = (selected > 0 ? UiText.Format("ComparisonCount", selected) : UiText.Get("Compare"))+session.HiddenSelection(block);
        }

        if (block.Search)
        {
            EditText search = SearchField(UiText.Get("SearchTable"));
            search.Text = session.TableQuery(block);
            search.TextChanged += (_, _) =>
            {
                session.SearchTable(block, search.Text ?? "");
                page = 0;
                Refresh();
            };
            table.AddView(search, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(8), BottomMargin = Dp(6) });
        }
        if (block.Sort && _designerFrame is null)
        {
            Order[] options = [new(null, false), ..fields.SelectMany(field => new[] { new Order(field, false), new Order(field, true) })];
            int initial = session.CurrentSort(block) is { } state
                ? Array.FindIndex(options, order => order.Field == state.Field && order.Descending == state.Descending) : 0;
            table.AddView(Choose(options.Select(option => option.Label).ToArray(), Math.Max(0, initial), index =>
            {
                Order order = options[index];
                if (order.Field is null) session.ClearSort(block);
                else session.Sort(block, order.Field, order.Descending);
                page = 0;
                DrawRows();
            }, UiText.Get("TableOrder")));
        }
        if (narrow) { horizontal.RemoveView(rows); table.AddView(rows,-1,-2); }
        else table.AddView(horizontal, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(8) });
        if (block.Compare)
            table.AddView(compare, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(8) });
        previous = Action(UiText.Get("Previous"), () => { page--; DrawRows(); });
        next = Action(UiText.Get("Next"), () => { page++; DrawRows(); });
        paging.AddView(previous);
        paging.AddView(count);
        paging.AddView(next);
        table.AddView(paging);
        if (_designerFrame is null) _refresh.Add(DrawRows);
        DrawRows();
        return table;
    }

    private LinearLayout TableLine(IEnumerable<string> cells, double[] widths, bool heading = false)
    {
        var line = Row();
        line.SetBackgroundColor(Color(Surface));
        int index = 0;
        foreach (string value in cells)
        {
            TextView label = Label(value, heading ? 12 : 14, heading);
            label.SetPadding(Dp(5), Dp(9), Dp(5), Dp(9));
            line.AddView(label, Dp(widths[index++]), -2);
        }
        return line;
    }

    private string RowName(Block table, VisibleRow row)
    {
        Field field = _session!.Columns(table)[0];
        return ReaderSession.Display(row.Value(field.Id), field);
    }

    private void ShowDetail(Block table, VisibleRow row)
    {
        var body = Column();
        foreach (Field field in _session!.Columns(table).Concat(_session.DetailFields(table)).DistinctBy(field => field.Id))
        {
            body.AddView(Label(field.Label, 13, true, Muted));
            TextView value = Label(ReaderSession.Display(row.Value(field.Id), field));
            value.SetPadding(0, 0, 0, Dp(12));
            body.AddView(value);
            if (_session.CellTrace(table,row,field) is {Length:>0} trace)
                body.AddView(Action(UiText.Format("LiveTraceField",field.Label),()=>DialogContent(field.Label,Label(trace,14))));
        }
        DialogContent(RowName(table, row), body);
    }

    private void ShowComparison(Block table)
    {
        var body = Column();
        foreach (Field field in _session!.ComparisonFields(table))
        {
            body.AddView(Label(field.Label, 16, true));
            foreach (VisibleRow row in _session.Selected(table))
                body.AddView(Label($"{RowName(table, row)} · {ReaderSession.Display(row.Value(field.Id), field)}", 14));
        }
        DialogContent(UiText.Get("Comparison"), body);
    }

    private void DialogContent(string title, View content)
    {
        var scroll = new ScrollView(this);
        scroll.SetPadding(Dp(18), Dp(6), Dp(18), Dp(10));
        scroll.AddView(content);
        new AlertDialog.Builder(this).SetTitle(title)!.SetView(scroll)!
            .SetPositiveButton(UiText.Get("Close"), (_, _) => { })!.Show();
    }
}
