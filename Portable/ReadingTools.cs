using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Documentos;
using System.Text;

namespace Dinter.Portable;

public sealed partial class ReaderView
{
    private Control Appearance(Page page)
    {
        var reader=_session!;
        var panel=new StackPanel { Spacing=6 };
        var colors=Choose(ReaderSession.ColorOptions,reader.ReadingColors,i=>{reader.SetReadingColors(i);ShowPage(page);});
        Avalonia.Automation.AutomationProperties.SetName(colors,UiText.Get("ReaderColors"));
        panel.Children.Add(colors);
        panel.Children.Add(Choose(["75%","100%","125%","150%","175%","200%"],(int)(reader.Zoom*4)-3,index=>{
            reader.SetZoom((index+3)/4d);
            if (_readingPage is LayoutTransformControl host) host.LayoutTransform=new Avalonia.Media.ScaleTransform(reader.Zoom,reader.Zoom);
        }));
        return panel;
    }

    private Control ReadingTools(Page page)
    {
        var reader = _session!;
        var panel = new StackPanel { Spacing=6 };
        var remember = new CheckBox { Content = UiText.Get("LiveMemory"),IsChecked = reader.RememberAnswers };
        remember.IsCheckedChanged += (_,_) => reader.Remember(remember.IsChecked == true);
        panel.Children.Add(Button(UiText.Get(reader.Paused?"ReviewResume":"LiveStop"),()=>{
            reader.Pause(!reader.Paused);
            if(reader.StorageError!=null) Notice(reader.StorageError); else ShowPage(page);
        }));
        if(!reader.Paused && reader.HasAnswers) panel.Children.Add(remember);
        if(reader.CanProtect && !reader.Paused && reader.HasNotes)
        {
            var notes=new CheckBox { Content=UiText.Get("LiveNotes"),IsChecked=reader.RememberNotes };
            notes.IsCheckedChanged+=(_,_)=>{
                if(reader.RememberNotes==(notes.IsChecked==true)) return;
                reader.KeepNotes(notes.IsChecked==true);
                if(reader.StorageError!=null) Notice(reader.StorageError);
                notes.IsChecked=reader.RememberNotes;
            };
            panel.Children.Add(notes);
        }

        var privateOptions=panel;
        panel=new StackPanel { Spacing=6 };
        panel.Children.Add(Button(UiText.Get("LiveSave"),()=>_ = SaveReading("Marcador.json",Encoding.UTF8.GetBytes(reader.BookmarkJson()))));
        panel.Children.Add(Button(UiText.Get("LiveOpen"),async ()=>
        {
            if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage) return;
            try
            {
                var files = await storage.OpenFilePickerAsync(new() { AllowMultiple=false });
                if (files.Count == 0) return;
                await using var stream = await files[0].OpenReadAsync();
                var bytes = new byte[16385];
                int size = await stream.ReadAtLeastAsync(bytes,bytes.Length,false);
                if (size == bytes.Length) throw new InvalidDataException("Marcador demasiado grande.");
                Navigate(reader.ReadBookmark(Encoding.UTF8.GetString(bytes,0,size)));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
            { Notice(ex.Message); }
        }));
        if (_interactive!.Definition.Live?.Evidence is { } index)
            panel.Children.Add(EvidenceView(index));
        if (_interactive.Definition.Live?.SourcePdf is { } pdf)
            panel.Children.Add(Button(UiText.Get("LivePdf"),()=>_ = SaveReading("Original.pdf",_interactive.Resources[pdf])));
        var marks=panel;
        panel=new StackPanel { Spacing=6 };
        var review = new StackPanel { Spacing=6 };
        panel.Children.Add(Button(UiText.Get("LiveSummary"),()=> {
            try { review.Children.Clear(); review.Children.Add(ReviewText(reader.PageText(page))); }
            catch (InvalidDataException ex) { Notice(ex.Message); }
        }));
        if (reader.HasSelections) panel.Children.Add(Button(UiText.Get("LiveSelected"),()=> {
            try { review.Children.Clear(); review.Children.Add(ReviewText(reader.SelectionText())); }
            catch (InvalidDataException ex) { Notice(ex.Message); }
        }));
        if (_interactive.Definition.Pages.Length>1) panel.Children.Add(Button(UiText.Get("LiveReport"),()=> {
            try { review.Children.Clear(); review.Children.Add(ReviewText(reader.ReportText())); }
            catch (InvalidDataException ex) { Notice(ex.Message); }
        }));
        if (reader.CanShare(page)) panel.Children.Add(Button(UiText.Get("LiveFields"),()=> {
            review.Children.Clear();
            try { PickAnswers(review,reader.ExportFields(page)); }
            catch (InvalidDataException ex) { Notice(ex.Message); }
        }));
        privateOptions.Children.Add(Button(UiText.Get("LiveClear"),()=> { reader.Forget(); if(reader.StorageError!=null) Notice(reader.StorageError); else ShowPage(page); }));
        privateOptions.Children.Add(Button(UiText.Get("LiveErase"),()=> {
            review.Children.Clear();
            review.Children.Add(Button(UiText.Get("LiveConfirm"),()=> {
                reader.ForgetAll();
                if (reader.StorageError!=null) Notice(reader.StorageError);
                else ShowPage(page);
            }));
        }));
        return new StackPanel { Children = {
            new Expander { Header=UiText.Get("ReadingBookmarks"),Content=marks },
            new Expander { Header=UiText.Get("ReadingShare"),Content=panel },
            new Expander { Header=reader.StorageError ?? UiText.Get("ReadingPrivacy"),Content=privateOptions },review } };
    }
    private Control EvidenceView(SourceIndex index,Citation? cite=null)
    {
        var section=new Expander {Header=UiText.Get(cite==null ? "SourceBrowse" : "SourceShow")};
        var text=Text("",14);
        var pages=Choose(Enumerable.Range(1,index.Pages.Length).Select(index.Label).ToArray(),
            (cite?.Page ?? 1)-1,Show);
        Avalonia.Automation.AutomationProperties.SetName(pages,UiText.Get("SourcePage"));
        void Show(int i) => text.Text=(cite!=null && cite.Page==i+1 ? cite.Quote+"\n\n" : "")+index.Content(i+1);
        Show((cite?.Page ?? 1)-1);
        section.Content=new StackPanel {Children={pages,new ScrollViewer {MaxHeight=460,Content=text}}};
        return section;
    }

    private Control ReviewText(string text,string? id=null)
    {
        var box = new TextBox { Text=text, AcceptsReturn=true, MaxHeight=320,
            TextWrapping=Avalonia.Media.TextWrapping.Wrap };
        var session=_session!;
        var draft=id==null ? null : session.Review(id,text);
        if(id!=null && draft!=null)
        {
            box.Text=draft.Text;
            box.PropertyChanged+=(_,e)=>{
                if(e.Property==TextBox.TextProperty) session.EditReview(id,text,box.Text ?? "");
            };
        }
        var controls=new StackPanel { Children = { box,Button(UiText.Get("LiveTxt"), () =>
                _ = SaveReading("Dinter.txt",Encoding.UTF8.GetBytes(box.Text ?? ""))), Button(UiText.Get("LivePrint"),()=> {
                    try { _=SaveReading("Dinter.pdf",ReaderSession.PrintPdf(box.Text ?? "")); }
                    catch (InvalidDataException ex) { Notice(ex.Message); }
                }) } };
        var body=new StackPanel();
        if(id!=null && draft is {Changes.Length:>0})
        {
            controls.IsEnabled=false;
            var differences=new StackPanel();
            void Select(string replacement)
            {
                box.Text=replacement;
                session.EditReview(id,text,replacement);
                differences.IsVisible=false;
                controls.IsEnabled=true;
            }
            differences.Children.Add(Text(draft.Changes,14));
            differences.Children.Add(Button(UiText.Get("ReviewKeep"),()=>Select(draft.Text)));
            differences.Children.Add(Button(UiText.Get("ReviewMerge"),()=>Select(draft.Merged)));
            differences.Children.Add(Button(UiText.Get("ReviewNew"),()=>Select(text)));
            body.Children.Add(differences);
        }
        body.Children.Add(controls);
        return new Expander { Header=UiText.Get("LiveReview"), IsExpanded=true,Content=body };
    }
    private void PickAnswers(StackPanel review,IReadOnlyList<ReadingField> fields)
    {
        if (fields.Count==0) { Notice(UiText.Get("LiveEmpty")); return; }
        var json = new TextBox { IsReadOnly=true, MaxHeight=340, AcceptsReturn=true, TextWrapping=Avalonia.Media.TextWrapping.Wrap };
        var chosen = new List<ReadingField>();
        string reviewed = "";
        var save = Button(UiText.Get("LiveJson"),()=>_ = SaveReading("Dinter.json",Encoding.UTF8.GetBytes(reviewed)));
        save.IsEnabled=false;
        foreach (var field in fields)
        {
            var check = new CheckBox { Content=field.Label };
            check.IsCheckedChanged += (_,_) =>
            {
                if (check.IsChecked==true) chosen.Add(field); else chosen.Remove(field);
                save.IsEnabled=chosen.Count>0;
                json.Text=reviewed=ReaderSession.ReviewJson(chosen);
            };
            review.Children.Add(check);
        }
        review.Children.Add(json);
        review.Children.Add(save);
    }
    private async Task SaveReading(string name,byte[] content)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage) return;
        try
        {
            var file = await storage.SaveFilePickerAsync(new() { SuggestedFileName = name });
            if (file == null || Contract.IsDocumentPath(file.Name)) return;
            await using var stream = await file.OpenWriteAsync();
            if (stream.CanSeek) stream.SetLength(0);
            await stream.WriteAsync(content);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        { Notice(ex.Message); }
    }
}
