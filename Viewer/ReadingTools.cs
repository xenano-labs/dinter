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
        panel.Children.Add(Action(UiText.Get(reader.Paused?"ReviewResume":"LiveStop"),()=>{
            reader.Pause(!reader.Paused);
            if(reader.StorageError!=null) ShowError(reader.StorageError); else ShowPage(page);
        }));
        if(!reader.Paused) panel.Children.Add(remember);
        if (reader.CanProtect && !reader.Paused)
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
        var colors=new ComboBox {ItemsSource=ReaderSession.ColorOptions,SelectedIndex=reader.ReadingColors};
        System.Windows.Automation.AutomationProperties.SetName(colors,UiText.Get("ReaderColors"));
        colors.SelectionChanged+=(_,_)=>{ if(colors.SelectedIndex>=0 && colors.SelectedIndex!=reader.ReadingColors)
            { reader.SetReadingColors(colors.SelectedIndex); ShowPage(page); } };
        panel.Children.Add(colors);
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
        if (_document!.Live?.Evidence is { } index)
            panel.Children.Add(Action(UiText.Get("SourceBrowse"),()=>ShowEvidence(index)));
        if (_document.Live?.SourcePdf is { } pdf)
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
            else ShowPage(page);
        }));
        panel.Children.Add(Action(UiText.Get("LiveErase"),()=> {
            if (MessageBox.Show(Window.GetWindow(this),UiText.Get("LiveConfirm"),"Dinter",MessageBoxButton.YesNo,
                MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
            reader.ForgetAll();
            if (reader.StorageError!=null) ShowError(reader.StorageError);
            else ShowPage(page);
        }));
        var tools = new Expander { Header = reader.StorageError ?? UiText.Get("LiveRead"), Content = panel,
            Margin = new Thickness(0,0,0,10) };
        return tools;
    }

    private void ShowEvidence(SourceIndex index,Citation? cite=null)
    {
        var preview=new Window {Owner=Window.GetWindow(this),Title=UiText.Get("SourceBrowse"),
            Width=640,Height=690,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var body=new DockPanel {Margin=new Thickness(16)};
        var pages=new ComboBox {ItemsSource=Enumerable.Range(1,index.Pages.Length).Select(index.Label),
            SelectedIndex=(cite?.Page ?? 1)-1,Margin=new Thickness(0,0,0,8)};
        System.Windows.Automation.AutomationProperties.SetName(pages,UiText.Get("SourcePage"));
        DockPanel.SetDock(pages,Dock.Top);
        body.Children.Add(pages);
        if(cite!=null)
        {
            var quote=Text(cite.Quote,15,"Ink");
            DockPanel.SetDock(quote,Dock.Top);
            body.Children.Add(quote);
            pages.SelectionChanged+=(_,_)=>quote.Visibility=pages.SelectedIndex+1==cite.Page ?
                Visibility.Visible : Visibility.Collapsed;
        }
        var content=new TextBox {Text=index.Content(pages.SelectedIndex+1),TextWrapping=TextWrapping.Wrap,
            IsReadOnly=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(12)};
        pages.SelectionChanged+=(_,_)=>{ if(pages.SelectedIndex>=0) { content.Text=index.Content(pages.SelectedIndex+1); content.ScrollToHome(); } };
        body.Children.Add(content);
        preview.Content=body;
        preview.ShowDialog();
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

    private void ExportLetter(string text,string? id=null)
    {
        var preview = new Window { Owner = Window.GetWindow(this), Width = 680, Height = 540,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Title = UiText.Get("LiveReview") };
        var body = new DockPanel { Margin = new Thickness(16) };
        var commands = new WrapPanel();
        DockPanel.SetDock(commands,Dock.Bottom);
        var field = new TextBox { Text = text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(12) };
        if(id!=null)
        {
            var session=_session!;
            var draft=session.Review(id,text);
            field.Text=draft.Text;
            field.TextChanged+=(_,_)=>session.EditReview(id,text,field.Text);
            if(draft.Changes.Length>0)
            {
                var differences=new StackPanel();
                DockPanel.SetDock(differences,Dock.Top);
                differences.Children.Add(new ScrollViewer {MaxHeight=120,Content=Text(draft.Changes,14)});
                var choices=new WrapPanel();
                void Select(string replacement)
                {
                    field.Text=replacement;
                    session.EditReview(id,text,replacement);
                    differences.Visibility=Visibility.Collapsed;
                    commands.IsEnabled=true;
                    field.IsReadOnly=false;
                }
                field.IsReadOnly=true;
                commands.IsEnabled=false;
                choices.Children.Add(Action(UiText.Get("ReviewKeep"),()=>Select(draft.Text)));
                choices.Children.Add(Action(UiText.Get("ReviewMerge"),()=>Select(draft.Merged)));
                choices.Children.Add(Action(UiText.Get("ReviewNew"),()=>Select(text)));
                differences.Children.Add(choices);
                body.Children.Add(differences);
            }
        }
        commands.Children.Add(Action(UiText.Get("LiveTxt"),()=>SaveReading("Resumen.txt",System.Text.Encoding.UTF8.GetBytes(field.Text))));
        commands.Children.Add(Action(UiText.Get("ReviewCopy"),()=>
        {
            try { Clipboard.SetText(field.Text); }
            catch (System.Runtime.InteropServices.COMException ex) { ShowError(ex.Message); }
        }));
        commands.Children.Add(Action(UiText.Get("LivePrint"),()=> {
            try { SaveReading("Dinter.pdf",ReaderSession.PrintPdf(field.Text)); }
            catch (InvalidDataException ex) { MessageBox.Show(preview,ex.Message); }
        }));
        commands.Children.Add(Action(UiText.Get("ReviewPrint"),()=>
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
