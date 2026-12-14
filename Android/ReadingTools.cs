using Android.Widget;
using System.Text;
using Documentos;

namespace Dinter.Mobile;

public sealed partial class MainActivity
{
    private void ReadingOptions(Page page)
    {
        var reader = _session!;
        var body = Column();
        var remember = new CheckBox(this) { Text = UiText.Get("LiveMemory"), Checked = reader.RememberAnswers };
        remember.CheckedChange += (_,args) => reader.Remember(args.IsChecked);
        body.AddView(remember);
        body.AddView(Action(UiText.Get("LiveSave"),()=>_ = SaveReading("Marcador.json","application/json",Encoding.UTF8.GetBytes(reader.BookmarkJson()))));
        body.AddView(Action(UiText.Get("LiveOpen"),async ()=>
        {
            try
            {
                if (await PickForEditorAsync("application/json") is not { } file) return;
                using var stream = ContentResolver!.OpenInputStream(file) ?? throw new IOException();
                var bytes = new byte[16385];
                int size = await stream.ReadAtLeastAsync(bytes,bytes.Length,false);
                if (size == bytes.Length) throw new InvalidDataException("Marcador demasiado grande.");
                string id = reader.ReadBookmark(Encoding.UTF8.GetString(bytes,0,size));
                if (reader == _session) Navigate(id);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException or Java.Lang.SecurityException)
            { Toast.MakeText(this,ex.Message,ToastLength.Long)?.Show(); }
        }));
        if (_publication!.Definition.Live?.SourcePdf is { } pdf)
            body.AddView(Action(UiText.Get("LivePdf"),()=>_ = SaveReading("Original.pdf","application/pdf",_publication.Resources[pdf])));
        body.AddView(Action(UiText.Get("LiveSummary"),()=> {
            try { ReviewText(reader.PageText(page)); }
            catch (InvalidDataException ex) { Toast.MakeText(this,ex.Message,ToastLength.Long)?.Show(); }
        }));
        body.AddView(Action(UiText.Get("LiveReport"),()=> {
            try { ReviewText(reader.ReportText()); }
            catch (InvalidDataException ex) { Toast.MakeText(this,ex.Message,ToastLength.Long)?.Show(); }
        }));
        body.AddView(Action(UiText.Get("LiveFields"),()=> {
            try { PickAnswers(reader.ExportFields(page)); }
            catch (InvalidDataException ex) { Toast.MakeText(this,ex.Message,ToastLength.Long)?.Show(); }
        }));
        body.AddView(Action(UiText.Get("LiveClear"),()=> { reader.Forget(); body.Enabled=false; ShowPage(page); }));
        DialogContent(UiText.Get("LiveRead"),body);
    }
    private void ReviewText(string text)
    {
        var body = Column();
        var box = new EditText(this) { Text=text };
        box.SetSingleLine(false);
        body.AddView(box);
        body.AddView(Action(UiText.Get("LiveTxt"),()=>_ = SaveReading("Dinter.txt","text/plain",Encoding.UTF8.GetBytes(box.Text ?? ""))));
        DialogContent(UiText.Get("LiveReview"),body);
    }
    private void PickAnswers(IReadOnlyList<ReadingField> fields)
    {
        if (fields.Count==0) { Toast.MakeText(this,UiText.Get("LiveEmpty"),ToastLength.Long)?.Show(); return; }
        var body = Column();
        var json = Label("",14);
        var chosen = new List<ReadingField>();
        string reviewed = "";
        var save = Action(UiText.Get("LiveJson"),()=>_ = SaveReading("Dinter.json","application/json",Encoding.UTF8.GetBytes(reviewed)));
        save.Enabled=false;
        foreach (var field in fields)
        {
            var check = new CheckBox(this) { Text=field.Label };
            check.CheckedChange += (_,args) =>
            {
                if (args.IsChecked) chosen.Add(field); else chosen.Remove(field);
                save.Enabled=chosen.Count>0;
                json.Text=reviewed=ReaderSession.ReviewJson(chosen);
            };
            body.AddView(check);
        }
        body.AddView(json);
        body.AddView(save);
        DialogContent(UiText.Get("LiveFields"),body);
    }
    private async Task SaveReading(string name,string mime,byte[] bytes)
    {
        try
        {
            var uri = (await PickEditorFilesAsync(mime,true,fileName:name)).FirstOrDefault();
            if (uri == null || Contract.IsDocumentPath(EditorFileName(uri))) return;
            using var stream = ContentResolver!.OpenOutputStream(uri,"wt") ?? throw new IOException();
            await stream.WriteAsync(bytes);
        }
        catch (Exception ex) when (ex is IOException or Java.IO.IOException or Java.Lang.SecurityException or UnauthorizedAccessException)
        { Toast.MakeText(this,ex.Message,ToastLength.Long)?.Show(); }
    }
}
