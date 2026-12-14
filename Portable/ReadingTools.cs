using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Documentos;
using System.Text;

namespace Dinter.Portable;

public sealed partial class ReaderView
{
    private Control ReadingTools(Page page)
    {
        var reader = _session!;
        var panel = new WrapPanel();
        var remember = new CheckBox { Content = UiText.Get("LiveMemory"),IsChecked = reader.RememberAnswers };
        remember.IsCheckedChanged += (_,_) => reader.Remember(remember.IsChecked == true);
        panel.Children.Add(remember);
        panel.Children.Add(Text(UiText.Get("LiveSession"),13));
        panel.Children.Add(Choose(["75%","100%","125%","150%","175%","200%"],(int)(reader.Zoom*4)-3,index=>{
            reader.SetZoom((index+3)/4d);
            if (_readingPage is LayoutTransformControl host) host.LayoutTransform=new Avalonia.Media.ScaleTransform(reader.Zoom,reader.Zoom);
        }));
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
        if (_interactive!.Definition.Live?.SourcePdf is { } pdf)
            panel.Children.Add(Button(UiText.Get("LivePdf"),()=>_ = SaveReading("Original.pdf",_interactive.Resources[pdf])));
        var review = new StackPanel { Spacing=6 };
        panel.Children.Add(Button(UiText.Get("LiveSummary"),()=> {
            try { review.Children.Clear(); review.Children.Add(ReviewText(reader.PageText(page))); }
            catch (InvalidDataException ex) { Notice(ex.Message); }
        }));
        panel.Children.Add(Button(UiText.Get("LiveSelected"),()=> {
            try { review.Children.Clear(); review.Children.Add(ReviewText(reader.SelectionText())); }
            catch (InvalidDataException ex) { Notice(ex.Message); }
        }));
        panel.Children.Add(Button(UiText.Get("LiveReport"),()=> {
            try { review.Children.Clear(); review.Children.Add(ReviewText(reader.ReportText())); }
            catch (InvalidDataException ex) { Notice(ex.Message); }
        }));
        panel.Children.Add(Button(UiText.Get("LiveFields"),()=> {
            review.Children.Clear();
            try { PickAnswers(review,reader.ExportFields(page)); }
            catch (InvalidDataException ex) { Notice(ex.Message); }
        }));
        panel.Children.Add(Button(UiText.Get("LiveClear"),()=> { reader.Forget(); review.Children.Clear(); panel.IsVisible = false; }));
        panel.Children.Add(Button(UiText.Get("LiveErase"),()=> {
            review.Children.Clear();
            review.Children.Add(Button(UiText.Get("LiveConfirm"),()=> {
                reader.ForgetAll();
                if (reader.StorageError!=null) Notice(reader.StorageError);
                else {panel.IsVisible=false; review.Children.Clear();}
            }));
        }));
        return new Expander { Header = reader.StorageError ?? UiText.Get("LiveRead"), Content = new StackPanel { Children = { panel,review } } };
    }
    private Control ReviewText(string text)
    {
        var box = new TextBox { Text=text, AcceptsReturn=true, MaxHeight=320,
            TextWrapping=Avalonia.Media.TextWrapping.Wrap };
        return new Expander { Header=UiText.Get("LiveReview"), IsExpanded=true,
            Content=new StackPanel { Children = { box,Button(UiText.Get("LiveTxt"), () =>
                _ = SaveReading("Dinter.txt",Encoding.UTF8.GetBytes(box.Text ?? ""))), Button(UiText.Get("LivePrint"),()=> {
                    try { _=SaveReading("Dinter.pdf",ReaderSession.PrintPdf(box.Text ?? "")); }
                    catch (InvalidDataException ex) { Notice(ex.Message); }
                }) } } };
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
