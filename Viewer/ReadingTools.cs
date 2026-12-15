using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Documentos.Viewer;

public partial class DocumentView
{
    private Page? _currentPage;
    private bool _preview, _focused, _flow;
    private readonly Dictionary<string, FrameworkElement> _anchors = new();
    internal bool FocusedReading => _focused;
    internal string? ReadingDirectory { get; init; }
    internal Action? ChromeChanged, EditDocument;

    private void ObserveReading()
    {
        if (_anchors.Count == 0 || !ReferenceEquals(ContentHost.Content, _readingPage)) return;
        _sounds.Observe(Scroll.ViewportHeight, id => _anchors.TryGetValue(id, out var item) &&
            item.IsVisible && item.ActualHeight > 0 && Scroll.IsAncestorOf(item)
            ? item.TranslatePoint(new Point(), Scroll).Y : null);
    }

    private void SetReadingWidth(Page page)
    {
        _flow = DocumentPresentation.ReadingColumn(page);
        ReadingArea.MaxWidth = _flow ? page.Style?.MaxWidth ?? 720 : 1460;
        AppearanceButton.Visibility = Visibility.Visible;
        ReadingTitle.ToolTip = page.Title;
    }

    private void AddPageTurn(StackPanel body, Page page)
    {
        if (DocumentPresentation.NextPage(_document!, page) is not { } next) return;
        var turn = Action(UiText.Get("ReadingNext") + "   →", () => ShowPage(next, true));
        turn.Style = (Style)FindResource("Nav");
        turn.Margin = new Thickness(0,14,0,10);
        turn.HorizontalAlignment = HorizontalAlignment.Right;
        body.Children.Add(turn);
    }

    private void ShowNote(FrameworkElement target, string text)
    {
        var note = new System.Windows.Controls.Primitives.Popup
        {
            PlacementTarget = target, Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint,
            StaysOpen = false, AllowsTransparency = true
        };
        var body = new StackPanel { MaxWidth = Math.Min(380,Math.Max(160,ActualWidth-76)) };
        var close = Action("×", () => note.IsOpen = false);
        close.HorizontalAlignment = HorizontalAlignment.Right;
        var copy = Text(text, 16);
        copy.LineHeight = 24;
        body.Children.Add(close);
        body.Children.Add(new ScrollViewer { Content = copy, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            MaxHeight = Math.Max(90, ActualHeight*.45) });
        note.Child = Card(body,16);
        note.Child.PreviewKeyDown += (_,args) => { if (args.Key == System.Windows.Input.Key.Escape) note.IsOpen = false; };
        note.IsOpen = true;
        close.Focus();
    }

    private ContextMenu ReaderMenu(double width) => new()
    {
        Style = (Style)FindResource("ReadingMenu"),
        Width = Math.Min(width, Math.Max(180, ActualWidth - 8)),
        MaxHeight = Math.Max(140, ActualHeight - 52)
    };

    private MenuItem Entry(string text, string? icon = null)
    {
        var item = new MenuItem
        {
            Style = (Style)FindResource("ReadingMenuItem"), Icon = icon,
            Header = new TextBlock { Text = text, MaxWidth = 240, TextWrapping = TextWrapping.Wrap }
        };
        System.Windows.Automation.AutomationProperties.SetName(item, text);
        return item;
    }

    private MenuItem Option(string text, Action run, bool? selected = null, string? icon = null)
    {
        var item = Entry(text, icon);
        item.IsCheckable = selected.HasValue;
        item.IsChecked = selected == true;
        item.Click += (_,_) => run();
        return item;
    }

    private Separator Divider() => new()
    {
        Margin = new Thickness(10, 5, 10, 5), Height = 1,
        Style = (Style)FindResource("ReadingDivider")
    };

    private static void OpenMenuAt(Button button, ContextMenu menu)
    {
        menu.PlacementTarget = button;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Custom;
        menu.CustomPopupPlacementCallback = (popup, target, _) =>
        [
            new(new Point(target.Width - popup.Width + 6, target.Height),
                System.Windows.Controls.Primitives.PopupPrimaryAxis.Horizontal),
            new(new Point(target.Width - popup.Width + 6, -popup.Height),
                System.Windows.Controls.Primitives.PopupPrimaryAxis.Horizontal)
        ];
        menu.IsOpen = true;
    }

    private void LayoutReadingBar()
    {
        bool narrow = ActualWidth < 830;
        double gutter = narrow && _focused ? 56 : narrow ? 16 : 28;
        ReadingArea.Margin = new Thickness(narrow ? 16 : 28,narrow ? 14 : 32,gutter,24);
        PageLinks.MaxHeight = Math.Max(90,ActualHeight*.7);
        PageLinks.Width = Math.Clamp(ActualWidth - 30,150,355);
    }

    private void Contents_Click(object sender,RoutedEventArgs args)
    {
        IndexPopup.IsOpen = true;
        var current = Navigation.Children.OfType<Button>().FirstOrDefault(b=>Equals(b.Tag,_currentPage?.Id));
        current?.Focus();
        current?.BringIntoView();
    }

    private void History_Click(object sender,RoutedEventArgs args) => Back();
    private void Focus_Click(object sender,RoutedEventArgs args) => SetFocusMode(!_focused);
    private void SetFocusMode(bool focus)
    {
        _focused = focus;
        LayoutReadingBar();
        MuteInFocus.Visibility = focus && _sounds.HasVisibleCue ? Visibility.Visible : Visibility.Collapsed;
        ReaderBar.Visibility = focus ? Visibility.Collapsed : Visibility.Visible;
        ExitFocus.Visibility = focus ? Visibility.Visible : Visibility.Collapsed;
        ChromeChanged?.Invoke();
        if (focus) Scroll.Focus(); else FocusButton.Focus();
    }

    private void Appearance_Click(object sender,RoutedEventArgs args) => OpenMenuAt(AppearanceButton, AppearanceMenu());

    internal ContextMenu AppearanceMenu()
    {
        var menu = ReaderMenu(266);
        var reader = _session!;
        foreach (double zoom in new double[]{ .75, 1, 1.25, 1.5, 1.75, 2 })
            menu.Items.Add(Option($"{zoom*100}%", () => {
                reader.SetZoom(zoom);
                if (_readingPage != null) _readingPage.LayoutTransform = new ScaleTransform(zoom,zoom);
            }, reader.Zoom == zoom));
        menu.Items.Add(Divider());
        foreach (var (name,i) in ReaderSession.ColorOptions.Select((value,i)=>(value,i)))
            menu.Items.Add(Option(name, () => { reader.SetReadingColors(i); _rebuild?.Invoke(); }, reader.ReadingColors==i));
        return menu;
    }

    private void More_Click(object sender,RoutedEventArgs args) => OpenMenuAt(MoreButton, ReadingTools(_currentPage!));

    internal ContextMenu ReadingTools(Page page)
    {
        var menu = ReaderMenu(266);
        var reader = _session!;
        var focus = Option(UiText.Get("ReadingFocus"), () => SetFocusMode(true), icon: "\uE740");
        focus.InputGestureText = "F11";
        menu.Items.Add(focus);
        if (reader.HasMemory) AddReadingActions(menu, reader, page);
        if (!_preview)
        {
            menu.Items.Add(Divider());
            menu.Items.Add(Option(UiText.OpenDocument, () => Open_Click(this,new RoutedEventArgs()), icon: "\uE8E5"));
            if (_html != null) menu.Items.Add(Option(UiText.Get("SaveAs"), () => PublishHtml_Click(this,new RoutedEventArgs()), icon: "\uE792"));
            if (EditDocument != null) menu.Items.Add(Option(UiText.Get("AuthoringEditor"), EditDocument, icon: "\uE70F"));
            var languages = Entry(UiText.Get("Language"), "\uE774");
            foreach (var option in ReaderLanguage.Current.Options)
                languages.Items.Add(Option(option.Label, () => ReaderLanguage.Current.Code=option.Code, ReaderLanguage.Current.Code==option.Code));
            menu.Items.Add(languages);
            menu.Items.Add(Option(UiText.Get("Licences"), () => Licenses_Click(this,new RoutedEventArgs()), icon: "\uE946"));
        }
        return menu;
    }

    private void AddReadingActions(ContextMenu menu, ReaderSession reader, Page page)
    {
        var marks = Entry(UiText.Get("ReadingBookmarks"), "\uE734");
        var privacy = Entry(UiText.Get("ReadingPrivacy"), "\uE72E");
        var share = Entry(UiText.Get("ReadingShare"), "\uE898");
        void CheckStorage()
        {
            if (reader.StorageError != null) ShowError(reader.StorageError);
        }
        privacy.Items.Add(Option(UiText.Get(reader.Paused?"ReviewResume":"LiveStop"), () => {
            reader.Pause(!reader.Paused);
            CheckStorage();
        }));
        if (!reader.Paused && reader.HasAnswers)
            privacy.Items.Add(Option(UiText.Get("LiveMemory"), () => { reader.Remember(!reader.RememberAnswers); CheckStorage(); },reader.RememberAnswers));
        if (reader.CanProtect && !reader.Paused)
            privacy.Items.Add(Option(UiText.Get("LiveNotes"), () => { reader.KeepNotes(!reader.RememberNotes); CheckStorage(); },reader.RememberNotes));
        marks.Items.Add(Option(UiText.Get("LiveSave"),()=>SaveReading("Marcador.json",System.Text.Encoding.UTF8.GetBytes(reader.BookmarkJson()))));
        marks.Items.Add(Option(UiText.Get("LiveOpen"),()=>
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
        menu.Items.Add(marks);
        if (_document!.Live?.Evidence is { } index)
            menu.Items.Add(Option(UiText.Get("SourceBrowse"),()=>ShowEvidence(index), icon: "\uE8F1"));
        if (_document.Live?.SourcePdf is { } pdf)
            menu.Items.Add(Option(UiText.Get("LivePdf"),()=>SaveReading("Original.pdf",_resources[pdf]), icon: "\uE896"));
        share.Items.Add(Option(UiText.Get("LiveSummary"),()=> {
            try { ExportLetter(reader.PageText(page)); }
            catch (InvalidDataException ex) { ShowError(ex.Message); }
        }));
        if (reader.HasSelections) share.Items.Add(Option(UiText.Get("LiveSelected"),()=> {
            try { ExportLetter(reader.SelectionText()); }
            catch (InvalidDataException ex) { ShowError(ex.Message); }
        }));
        if (_document.Pages.Length > 1) share.Items.Add(Option(UiText.Get("LiveReport"),()=> {
            try { ExportLetter(reader.ReportText()); }
            catch (InvalidDataException ex) { ShowError(ex.Message); }
        }));
        if (reader.CanShare(page)) share.Items.Add(Option(UiText.Get("LiveFields"),()=> {
            try { PickAnswers(reader.ExportFields(page)); }
            catch (InvalidDataException ex) { ShowError(ex.Message); }
        }));
        menu.Items.Add(share);
        privacy.Items.Add(Option(UiText.Get("LiveClear"),()=>
        {
            reader.Forget();
            if (reader.StorageError != null) ShowError(reader.StorageError);
            else ShowPage(page);
        }));
        privacy.Items.Add(Option(UiText.Get("LiveErase"),()=> {
            if (MessageBox.Show(Window.GetWindow(this),UiText.Get("LiveConfirm"),"Dinter",MessageBoxButton.YesNo,
                MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
            reader.ForgetAll();
            if (reader.StorageError!=null) ShowError(reader.StorageError);
            else ShowPage(page);
        }));
        menu.Items.Add(privacy);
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
