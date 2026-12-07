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
        const int pageSize = 20;
        int page = 0;
        var pane = new StackPanel { Spacing = 8 };
        var rows = new StackPanel { Spacing = 2 };
        var paging = new WrapPanel();
        var compare = Button("Comparar", () => ShowRecords(table, session.Selected(table), "Comparación"));
        var pageNumber = Text("");
        var previous = Button("Anterior", () => { });
        var next = Button("Siguiente", () => { });
        previous.Click += (_, _) => { page--; Draw(); };
        next.Click += (_, _) => { page++; Draw(); };
        paging.Children.Add(previous);
        paging.Children.Add(next);
        paging.Children.Add(pageNumber);

        pane.Children.Add(Text(table.Title!, 21, bold: true));
        if (table.Search)
        {
            var search = new TextBox { Watermark = "Buscar en la tabla", Text = session.TableQuery(table), MaxWidth = 390,
                HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 210 };
            search.TextChanged += (_, _) => { session.SearchTable(table, search.Text ?? ""); page = 0; Refresh(); };
            pane.Children.Add(search);
        }
        if (table.Sort)
        {
            (Field? Field, bool Descending)[] options = [(null, false), ..fields.SelectMany(field => new[] { (field, false), (field, true) })];
            var labels = options.Select(order => order.Field is null ? "Orden original" :
                $"{order.Field.Label} ({(order.Descending ? "descendente" : "ascendente")})").ToArray();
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
        pane.Children.Add(new ScrollViewer { Content = rows, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled });
        pane.Children.Add(paging);
        _refresh.Add(Draw);
        Draw();
        return pane;

        void Selected()
        {
            int count = session.Selected(table).Count;
            string label = count == 0 ? "Comparar" : $"Comparar ({count})";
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
            if (visible.Count == 0) rows.Children.Add(Text("No hay resultados con esta selección."));
            else
            {
                rows.Children.Add(new Border { Background = Brush(table.Style?.TableHeaderBackground ?? "#E5EFE7"),
                    Child = TableLine(fields.Select(field => field.Label), true) });
                foreach (VisibleRow row in visible.Skip(page * pageSize).Take(pageSize))
                {
                    var line = TableLine(fields.Select(field => ReaderSession.Display(row.Value(field.Id), field)));
                    if (table.Compare)
                    {
                        var check = new CheckBox { IsChecked = session.IsSelected(table, row.Index) };
                        Avalonia.Automation.AutomationProperties.SetName(check, $"Seleccionar {RowName(table, row)} para comparar");
                        check.IsCheckedChanged += (_, _) => { session.Select(table, row.Index, check.IsChecked == true); Selected(); };
                        line.Children.Add(check);
                    }
                    line.Children.Add(Button("Ver", () => ShowRecords(table, [row], RowName(table, row))));
                    rows.Children.Add(new Border { Child = line, Background = Brush("#FFFFFF") });
                }
            }
            paging.IsVisible = last > 0;
            previous.IsEnabled = page > 0;
            next.IsEnabled = page < last;
            pageNumber.Text = $"{page + 1} de {last + 1}";
            Selected();
        }
    }

    private static StackPanel TableLine(IEnumerable<string> cells, bool header = false)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 3) };
        foreach (string value in cells)
        {
            var label = Text(value, 14, bold: header);
            label.Width = 108;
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
        _body.Children.Add(Button("Volver a la tabla", () => ShowPage(_page!)));
        _body.Children.Add(Text(title, 24, bold: true));
        foreach (VisibleRow row in rows)
        {
            if (rows.Count > 1) _body.Children.Add(Text(RowName(table, row), 19, bold: true));
            foreach (Field field in _session!.Columns(table).Concat(_session.DetailFields(table)).DistinctBy(field => field.Id))
            {
                _body.Children.Add(Text(field.Label, 14, bold: true));
                _body.Children.Add(Text(ReaderSession.Display(row.Value(field.Id), field)));
            }
        }
    }
}
