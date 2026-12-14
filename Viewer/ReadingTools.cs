using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Documentos.Viewer;

public partial class DocumentView
{
    private FrameworkElement ReadingTools(Page page)
    {
        var reader = _session!;
        var panel = new WrapPanel();
        var remember = new CheckBox { Content = UiText.Get("LiveMemory"), IsChecked = reader.RememberAnswers,
            Margin = new Thickness(0,8,14,0) };
        remember.Click += (_,_) =>
        {
            reader.Remember(remember.IsChecked == true);
            if (reader.StorageError != null) ShowError(reader.StorageError);
        };
        panel.Children.Add(remember);
        if (reader.CanProtect)
        {
            var notes=new CheckBox { Content=UiText.Get("LiveNotes"), IsChecked=reader.RememberNotes, Margin=new Thickness(0,8,14,0) };
            notes.Click+=(_,_)=> {
                reader.KeepNotes(notes.IsChecked==true);
                if (reader.StorageError!=null) ShowError(reader.StorageError);
            };
            panel.Children.Add(notes);
        }
        var zoom=new ComboBox {ItemsSource=new[]{"75%","100%","125%","150%","175%","200%"},SelectedIndex=(int)(reader.Zoom*4)-3};
        System.Windows.Automation.AutomationProperties.SetName(zoom,UiText.Get("LiveZoom"));
        zoom.SelectionChanged+=(_,_)=> {
            reader.SetZoom((zoom.SelectedIndex+3)/4d);
            if (_readingPage!=null) _readingPage.LayoutTransform=new ScaleTransform(reader.Zoom,reader.Zoom);
        };
        panel.Children.Add(zoom);
        panel.Children.Add(Action(UiText.Get("LiveSave"),()=>SaveReading("Marcador.json",System.Text.Encoding.UTF8.GetBytes(reader.BookmarkJson()))));
        panel.Children.Add(Action(UiText.Get("LiveOpen"),()=>
        {
            var picker = new OpenFileDialog { Filter = "Marcador|*.json" };
            if (picker.ShowDialog(Window.GetWindow(this)) != true) return;
            try
            {
                if (new FileInfo(picker.FileName).Length > 16384) throw new InvalidDataException("Marcador demasiado grande.");
                var id = reader.ReadBookmark(File.ReadAllText(picker.FileName));
                ShowPage(_document!.Pages.Single(p=>p.Id==id),true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
            { ShowError(ex.Message); }
        }));
        if (_document!.Live?.SourcePdf is { } pdf)
            panel.Children.Add(Action(UiText.Get("LivePdf"),()=>SaveReading("Original.pdf",_resources[pdf])));
        panel.Children.Add(Action(UiText.Get("LiveSummary"),()=> {
            try { ExportLetter(reader.PageText(page)); }
            catch (InvalidDataException ex) { ShowError(ex.Message); }
        }));
        panel.Children.Add(Action(UiText.Get("LiveSelected"),()=> {
            try { ExportLetter(reader.SelectionText()); }
            catch (InvalidDataException ex) { ShowError(ex.Message); }
        }));
        panel.Children.Add(Action(UiText.Get("LiveReport"),()=> {
            try { ExportLetter(reader.ReportText()); }
            catch (InvalidDataException ex) { ShowError(ex.Message); }
        }));
        panel.Children.Add(Action(UiText.Get("LiveFields"),()=> {
            try { PickAnswers(reader.ExportFields(page)); }
            catch (InvalidDataException ex) { ShowError(ex.Message); }
        }));
        panel.Children.Add(Action(UiText.Get("LiveClear"),()=>
        {
            reader.Forget();
            if (reader.StorageError != null) ShowError(reader.StorageError);
            else panel.Visibility = Visibility.Collapsed;
        }));
        panel.Children.Add(Action(UiText.Get("LiveErase"),()=> {
            if (MessageBox.Show(Window.GetWindow(this),UiText.Get("LiveConfirm"),"Dinter",MessageBoxButton.YesNo,
                MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
            reader.ForgetAll();
            if (reader.StorageError!=null) ShowError(reader.StorageError);
            else panel.Visibility=Visibility.Collapsed;
        }));
        var tools = new Expander { Header = reader.StorageError ?? UiText.Get("LiveRead"), Content = panel,
            Margin = new Thickness(0,0,0,10) };
        return tools;
    }

    private void SaveReading(string name, byte[] bytes)
    {
        var picker = new SaveFileDialog { FileName = name, Filter = "Dinter|*"+Path.GetExtension(name) };
        if (picker.ShowDialog(Window.GetWindow(this)) != true) return;
        try
        {
            if (Contract.IsDocumentPath(picker.FileName)) throw new InvalidDataException("Elige otro destino.");
            File.WriteAllBytes(picker.FileName,bytes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { ShowError(ex.Message); }
    }

    private void PickAnswers(IReadOnlyList<ReadingField> fields)
    {
        if (fields.Count==0) { ShowError(UiText.Get("LiveEmpty")); return; }
        var preview = new Window { Owner = Window.GetWindow(this), Width=660, Height=600,
            WindowStartupLocation=WindowStartupLocation.CenterOwner, Title=UiText.Get("LiveFields") };
        var body = new DockPanel { Margin=new Thickness(16) };
        var options = new StackPanel();
        var list = new ScrollViewer { Content=options, MaxHeight=210, VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
        var json = new TextBox { IsReadOnly=true, TextWrapping=TextWrapping.Wrap, Padding=new Thickness(10),
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
        string reviewed = "";
        var save = Action(UiText.Get("LiveJson"),()=>SaveReading("Dinter.json",System.Text.Encoding.UTF8.GetBytes(reviewed)));
        save.IsEnabled=false;
        var chosen = new List<ReadingField>();
        foreach (var field in fields)
        {
            var check = new CheckBox { Content=field.Label, Margin=new Thickness(4) };
            check.Click += (_,_) =>
            {
                if (check.IsChecked==true) chosen.Add(field); else chosen.Remove(field);
                save.IsEnabled=chosen.Count>0;
                json.Text=reviewed=ReaderSession.ReviewJson(chosen);
            };
            options.Children.Add(check);
        }
        DockPanel.SetDock(list,Dock.Top);
        DockPanel.SetDock(save,Dock.Bottom);
        body.Children.Add(list);
        body.Children.Add(save);
        body.Children.Add(json);
        preview.Content=body;
        preview.ShowDialog();
    }

    private void ExportLetter(string text)
    {
        var preview = new Window { Owner = Window.GetWindow(this), Width = 680, Height = 540,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Title = "Revisa lo que vas a compartir" };
        var body = new DockPanel { Margin = new Thickness(16) };
        var commands = new WrapPanel();
        DockPanel.SetDock(commands,Dock.Bottom);
        var field = new TextBox { Text = text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(12) };
        commands.Children.Add(Action("Guardar TXT",()=>SaveReading("Resumen.txt",System.Text.Encoding.UTF8.GetBytes(field.Text))));
        commands.Children.Add(Action("Copiar",()=>
        {
            try { Clipboard.SetText(field.Text); }
            catch (System.Runtime.InteropServices.COMException ex) { ShowError(ex.Message); }
        }));
        commands.Children.Add(Action(UiText.Get("LivePrint"),()=> {
            try { SaveReading("Dinter.pdf",ReaderSession.PrintPdf(field.Text)); }
            catch (InvalidDataException ex) { MessageBox.Show(preview,ex.Message); }
        }));
        commands.Children.Add(Action("Imprimir / PDF",()=>
        {
            var print = new PrintDialog();
            if (print.ShowDialog()!=true) return;
            var flow = new FlowDocument(new Paragraph(new Run(field.Text))) { FontSize = 14, FontFamily = new FontFamily("Segoe UI"),
                PagePadding = new Thickness(42), ColumnWidth = double.PositiveInfinity,
                PageHeight = print.PrintableAreaHeight, PageWidth = print.PrintableAreaWidth };
            print.PrintDocument(((IDocumentPaginatorSource)flow).DocumentPaginator,"Dinter");
        }));
        body.Children.Add(commands);
        body.Children.Add(field);
        preview.Content = body;
        preview.ShowDialog();
    }
}
