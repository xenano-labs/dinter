using Android.Widget;
using System.Text;
using Documentos;

namespace Dinter.Mobile;

public sealed partial class MainActivity
{
    private void ReadingOptions(Page page, string group)
    {
        var reader = _session!;
        var body = Column();
        if (group=="ReadingPrivacy")
        {
            var remember = new CheckBox(this) { Text = UiText.Get("LiveMemory"), Checked = reader.RememberAnswers };
            remember.CheckedChange += (_,args) => reader.Remember(args.IsChecked);
            body.AddView(Action(UiText.Get(reader.Paused?"ReviewResume":"LiveStop"),()=>{
                reader.Pause(!reader.Paused);
                if(reader.StorageError!=null) Toast.MakeText(this,reader.StorageError,ToastLength.Long)?.Show();
                else { body.RemoveAllViews(); body.AddView(Label(UiText.Get(reader.Paused?"ReviewIdle":"LiveRead"),14)); }
            }));
            if(!reader.Paused && reader.HasAnswers) body.AddView(remember);
            if (reader.CanProtect && !reader.Paused && reader.HasNotes)
            {
                var notes=new CheckBox(this) { Text=UiText.Get("LiveNotes"),Checked=reader.RememberNotes };
                notes.CheckedChange+=(_,args)=> {
                    reader.KeepNotes(args.IsChecked);
                    if (reader.StorageError!=null) Toast.MakeText(this,reader.StorageError,ToastLength.Long)?.Show();
                };
                body.AddView(notes);
            }
            body.AddView(Action(UiText.Get("LiveClear"),()=> { reader.Forget(); body.Enabled=false; ShowPage(page); }));
            body.AddView(Action(UiText.Get("LiveErase"),()=> {
                new global::Android.App.AlertDialog.Builder(this).SetTitle(UiText.Get("LiveConfirm"))!
                    .SetNegativeButton(UiText.Get("Cancel"),(_,_)=>{})!
                    .SetPositiveButton(UiText.Get("LiveErase"),(_,_)=> {
                        reader.ForgetAll();
                        if(reader.StorageError!=null) Toast.MakeText(this,reader.StorageError,ToastLength.Long)?.Show();
                        else ShowPage(page);
                    })!.Show();
            }));
        }
        if (group=="ReadingAppearance")
        {
            body.AddView(Choose(ReaderSession.ColorOptions,reader.ReadingColors,i=>{
                if(i<0 || i==reader.ReadingColors) return;
                reader.SetReadingColors(i);
                ShowPage(page,_scroll.ScrollY);
            },UiText.Get("ReaderColors")));
            body.AddView(Choose(["75%","100%","125%","150%","175%","200%"],(int)(reader.Zoom*4)-3,index=>{
                double value=(index+3)/4d;
                if (value==reader.Zoom) return;
                reader.SetZoom(value);
                ShowPage(page,_scroll.ScrollY);
            },UiText.Get("LiveZoom")));
        }
        if (group=="ReadingBookmarks")
        {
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
        }
        if (group=="ReadingShare")
        {
            if (_publication!.Definition.Live?.Evidence is { } index)
                body.AddView(Action(UiText.Get("SourceBrowse"),()=>ShowEvidence(index)));
            if (_publication.Definition.Live?.SourcePdf is { } pdf)
                body.AddView(Action(UiText.Get("LivePdf"),()=>_ = SaveReading("Original.pdf","application/pdf",_publication.Resources[pdf])));
            body.AddView(Action(UiText.Get("LiveSummary"),()=> {
                try { ReviewText(reader.PageText(page)); }
                catch (InvalidDataException ex) { Toast.MakeText(this,ex.Message,ToastLength.Long)?.Show(); }
            }));
            if (reader.HasSelections) body.AddView(Action(UiText.Get("LiveSelected"),()=> {
                try { ReviewText(reader.SelectionText()); }
                catch (InvalidDataException ex) { Toast.MakeText(this,ex.Message,ToastLength.Long)?.Show(); }
            }));
            if (_publication.Definition.Pages.Length>1) body.AddView(Action(UiText.Get("LiveReport"),()=> {
                try { ReviewText(reader.ReportText()); }
                catch (InvalidDataException ex) { Toast.MakeText(this,ex.Message,ToastLength.Long)?.Show(); }
            }));
            if (reader.CanShare(page)) body.AddView(Action(UiText.Get("LiveFields"),()=> {
                try { PickAnswers(reader.ExportFields(page)); }
                catch (InvalidDataException ex) { Toast.MakeText(this,ex.Message,ToastLength.Long)?.Show(); }
            }));
        }
        DialogContent(UiText.Get(group),body);
    }
    private void ShowEvidence(SourceIndex index,Citation? cite=null)
    {
        var body=Column();
        var text=Label("",15);
        void Show(int i) => text.Text=(cite!=null && cite.Page==i+1 ? cite.Quote+"\n\n" : "")+index.Content(i+1);
        body.AddView(Choose(Enumerable.Range(1,index.Pages.Length).Select(index.Label).ToArray(),
            (cite?.Page ?? 1)-1,Show,UiText.Get("SourcePage")));
        Show((cite?.Page ?? 1)-1);
        body.AddView(text);
        DialogContent(UiText.Get("SourceBrowse"),body);
    }

    private void ReviewText(string text,string? id=null)
    {
        var body = Column();
        var box = new EditText(this) { Text=text };
        box.SetSingleLine(false);
        if(id!=null)
        {
            var session=_session!;
            var draft=session.Review(id,text);
            box.Text=draft.Text;
            box.TextChanged+=(_,_)=>session.EditReview(id,text,box.Text ?? "");
            if(draft.Changes.Length>0)
            {
                var differences=Column();
                differences.AddView(Label(draft.Changes,14));
                box.Enabled=false;
                void Select(string replacement)
                {
                    box.Enabled=true;
                    box.Text=replacement;
                    session.EditReview(id,text,replacement);
                    differences.Visibility=global::Android.Views.ViewStates.Gone;
                    for(int i=1;i<body.ChildCount;i++) body.GetChildAt(i)!.Enabled=true;
                }
                differences.AddView(Action(UiText.Get("ReviewKeep"),()=>Select(draft.Text)));
                differences.AddView(Action(UiText.Get("ReviewMerge"),()=>Select(draft.Merged)));
                differences.AddView(Action(UiText.Get("ReviewNew"),()=>Select(text)));
                body.AddView(differences);
            }
        }
        body.AddView(box);
        body.AddView(Action(UiText.Get("LiveTxt"),()=>_ = SaveReading("Dinter.txt","text/plain",Encoding.UTF8.GetBytes(box.Text ?? ""))));
        body.AddView(Action(UiText.Get("LivePrint"),()=> {
            try { _=SaveReading("Dinter.pdf","application/pdf",ReaderSession.PrintPdf(box.Text ?? "")); }
            catch (InvalidDataException ex) { Toast.MakeText(this,ex.Message,ToastLength.Long)?.Show(); }
        }));
        if(!box.Enabled) for(int i=1;i<body.ChildCount;i++) body.GetChildAt(i)!.Enabled=false;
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
