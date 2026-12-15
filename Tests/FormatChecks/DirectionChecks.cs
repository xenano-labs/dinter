using Documentos;

internal static class DirectionChecks
{
    private static void Check(bool test, string message)
    {
        if (!test) throw new InvalidOperationException(message);
    }

    private static void Reject(Action action, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
    {
        try { action(); } catch (InvalidDataException) { return; }
        throw new InvalidOperationException($"Invalid direction accepted at {line}");
    }

    private sealed class Recording(Action stop) : IDisposable
    {
        public void Dispose() => stop();
    }

    private sealed class Provider : IAuthoringProvider
    {
        public Task ConnectAsync(CancellationToken token) => Task.CompletedTask;
        public Task<AuthoringReply> GenerateAsync(AuthoringTurn turn, CancellationToken token)
        {
            Check(turn.RequireDocument, "Preservation requests need a document");
            var texts = turn.Context.GetProperty("originals").EnumerateArray()
                .Select(p => new Block("text", Text: p.GetProperty("Key").GetString())).ToArray();
            return Task.FromResult(new AuthoringReply("OK", new Document("interactive-document", 3, "Workshop",
                [new Page("panel", "Opening", texts)])));
        }
    }

    public static async Task Run()
    {
        var doc = AuthoringDraft.ParseManifest(File.ReadAllText("Skills/dinter-direccion-creativa/references/direction.json"));
        var dark = new Document(Contract.Format, 3, "Local fonts", [
            new Page("chapter", "Chapter", [
                new Block("text", Id:"intro", Text:"A paragraph"),
                new Block("group", Blocks:[
                    new Block("text", Text:"Inside"),
                    new Block("text", Text:"Override", Style:new(Foreground:"#AACCFF"))
                ], Style:new(Foreground:"#EEEEDD"))
            ], Style:new(Foreground:"#FFFFFF", Background:"#121212"))
        ], Theme:new(Text:new(FontFamily:"Georgia, serif")), Live:new(Bindings:new() { ["intro"] = new() }));
        Contract.Validate(dark);
        var reading = new ReaderSession(dark);
        var intro = dark.Pages[0].Blocks[0];
        var children = dark.Pages[0].Blocks[1].Blocks!;
        Check(reading.ReadingStyle(reading.Resolve(intro)) is { Foreground:"#FFFFFF", FontFamily:"Georgia, serif" }
            && reading.ReadingStyle(children[0])?.Foreground == "#EEEEDD"
            && reading.ReadingStyle(children[1])?.Foreground == "#AACCFF"
            && !PublicationReview.Issues(dark).Any() && intro.Style == null, "Inherited ink without changing the document");
        var (design, _) = AuthoringDesigner.IndexPage(dark.Pages[0]);
        reading.IndexDesignPage(design);
        var clones = design.Blocks[1].Blocks!;
        Check(!ReferenceEquals(clones[0], children[0]) &&
            reading.ReadingStyle(clones[0])?.Foreground == "#EEEEDD" &&
            reading.ReadingStyle(clones[1])?.Foreground == "#AACCFF" &&
            reading.ReadingStyle(reading.Resolve(intro))?.Foreground == "#FFFFFF" &&
            reading.ReadingPageStyle(design)?.Background == "#121212" && clones[0].Style == null,
            "The design canvas preserves page, group and anonymous paragraph colors without editing the source");
        foreach (var family in new[] { " ", "Arial, ", "a,,b", "Arial,https://example.org", "A#B", "a; b", new string('x', 101) })
            Reject(() => Contract.Validate(dark with { Theme = new(Text:new(FontFamily:family)) }));
        var home = doc.Pages[0];
        var box = doc.Pages[2];
        var key = home.Blocks.Single(b => b.Id == "key");
        var viewer = new ReaderSession(doc);
        using var audio = new PageSounds();
        int loops = 0, shots = 0, disposed = 0;
        IDisposable Start(Block block, bool loop)
        {
            if (loop) loops++; else shots++;
            return new Recording(() => disposed++);
        }
        using (var failed = new PageSounds())
        {
            int calls = 0, releases = 0;
            var track = new Recording(() => releases++);
            failed.Attach(new ReaderSession(doc), home, (_,_) => { calls++; return track; });
            failed.Toggle();
            Check(failed.ReleaseFailedTrack(track), "Report failed playback on the current page");
            failed.Refresh();
            Check(calls == 1 && releases == 1 && !failed.ReleaseFailedTrack(track),
                "No automatic retries, late errors or double disposal");
        }
        var dir = Directory.CreateTempSubdirectory("direction-");
        try
        {
            viewer.AttachMemory(new Dictionary<string,byte[]>(), dir.FullName);
            viewer.Visit("hall");
            Check(!viewer.Shown(key), "Do not reveal before visiting");
            audio.Attach(viewer, home, Start);
            audio.Refresh();
            Check(audio.HasVisibleCue && loops == 0 && !audio.Enabled, "Silent on open");
            audio.Toggle();
            audio.Refresh();
            audio.Attach(viewer, home, Start);
            audio.Refresh();
            Check(loops == 1, "Do not restart on redraw");
            viewer.Visit("archive");
            audio.Attach(viewer, doc.Pages[1], Start);
            Check(!audio.HasVisibleCue && audio.Enabled && disposed == 1 && viewer.Shown(key), "Stop on navigation and invalidate cached conditions");
            viewer.Visit("hall");
            Check(viewer.Shown(key), "Remember the return path");
            var fresh = new ReaderSession(doc);
            fresh.AttachMemory(new Dictionary<string,byte[]>(), dir.FullName);
            Check(!fresh.Visited("archive") && !fresh.SoundEnabled, "Visits and consent are private by default");
            viewer.Remember(true);
            var saved = new ReaderSession(doc);
            saved.AttachMemory(new Dictionary<string,byte[]>(), dir.FullName);
            Check(saved.Shown(key) && !saved.SoundEnabled, "Persist visits only by request");
            viewer.Visit("box");
            audio.Attach(viewer, box, Start);
            audio.Refresh();
            Check(!audio.HasVisibleCue && shots == 0, "Conditional effect starts hidden");
            viewer.SetValue("lift", "true");
            audio.Refresh();
            audio.Refresh();
            Check(audio.HasVisibleCue && shots == 1, "Single rising edge");
            viewer.SetValue("lift", "false");
            audio.Refresh();
            Check(!audio.HasVisibleCue && audio.Enabled, "Hide the speaker when the last cue disappears");
            viewer.SetValue("lift", "true");
            audio.Refresh();
            audio.Toggle();
            Check(shots == 2 && disposed == 3 && !audio.Enabled, "Re-arm and silence all tracks");
            viewer.Forget();
            Check(!viewer.Shown(key) && !dir.GetFiles().Any(), "Forget visits and cached results");
            Reject(() => viewer.Visit("missing"));
        }
        finally { dir.Delete(true); }

        var source = File.ReadAllText("Skills/dinter-direccion-creativa/references/direction.json");
        var rules = new Dictionary<string,Formula>(doc.Live!.Rules!) {
            ["found"] = new(System.Text.Json.JsonSerializer.SerializeToElement(new[]{"visited","missing"})) };
        Reject(() => Contract.Validate(doc with { Live = doc.Live with { Rules = rules } }));
        Reject(() => Contract.Validate(AuthoringDraft.ParseManifest(source.Replace("\"loop\"", "\"invalid\""))));
        var bad = new Dictionary<string, BindingSpec>(doc.Live!.Bindings!) { ["key"] = new(Sound:"once") };
        Reject(() => Contract.Validate(doc with { Live = doc.Live with { Bindings = bad } }));
        var nested = new Page("nested","Audio",[new Block("group", Blocks:[home.Blocks.Single(b=>b.Id=="station")])]);
        Reject(() => Contract.Validate(new Document("interactive-document",3,"Sample",[nested],
            Live:new(Bindings:new(){["station"]=new(Sound:"loop")}))));
        var cueDoc=doc with {Live=doc.Live with {Bindings=new(doc.Live.Bindings!) {
            ["station"]=new(Sound:"once",SoundAt:"hook")
        }}};
        Contract.Validate(cueDoc);
        var pageSession=new ReaderSession(cueDoc);
        pageSession.Visit(home.Id);
        Check(!pageSession.HasSelections && !pageSession.CanShare(home),"No unrelated exports in prose");
        using (var cueSound=new PageSounds())
        {
            int fired=shots;
            cueSound.Attach(pageSession,home,Start);
            cueSound.Toggle();
            cueSound.Observe(600, _ => null);
            cueSound.Observe(600, _ => 560);
            Check(shots==fired,"Wait for visible anchor");
            cueSound.Observe(600, _ => 400);
            cueSound.Observe(600, _ => 300);
            Check(shots==fired+1,"One cue per passage");
        }
        Reject(()=>Contract.Validate(doc with {Live=doc.Live with {Bindings=new(doc.Live.Bindings!) {
            ["station"]=new(Sound:"once",SoundAt:"answer")
        }}}));
        var annotated=new Document("interactive-document",3,"Sample",
            [new Page("page","Page",[new("text",Text:"Sun",Spans:[new("Sun",Note:"A star")])])]);
        Contract.Validate(annotated);
        var inspector=AuthoringPresentation.InlineNote(annotated,"page",0,0,3);
        Check(inspector.Fields[0].Value=="A star","Read the note under the selection");
        var revisedNote=inspector.Apply(["A nearby star"]);
        Check(revisedNote.Pages[0].Blocks[0].Spans![0].Note=="A nearby star","Replace note in place");
        var plain=AuthoringPresentation.InlineNote(revisedNote,"page",0,0,3).Apply([""]);
        Check(plain.Pages[0].Blocks[0].Text=="Sun" && plain.Pages[0].Blocks[0].Spans==null,"Clear a note without touching the prose");
        var legacy=plain with {Version=1};
        var upgraded=AuthoringPresentation.InlineNote(legacy,"page",0,0,3).Apply(["Legacy"]);
        Check(upgraded.Version==3 && upgraded.Pages[0].Blocks[0].Spans![0].Note=="Legacy","Upgrade for notes");
        Check(AuthoringEditorSession.NormalizePrompt("  import  ")=="import" &&
            AuthoringEditorSession.NormalizePrompt(" /preserve  ")=="/preserve  ","Trim only unprotected trailing spaces");
        var linked=AuthoringPresentation.Format(plain,"page",0,0,3,"link","page");
        var kept=AuthoringPresentation.InlineNote(linked,"page",0,0,3).Apply([""]);
        Check(kept.Pages[0].Blocks[0].Spans![0].Page=="page","An empty note preserves an existing link");
        Reject(()=>Contract.Validate(annotated with {Version=2}));
        Reject(()=>Contract.Validate(annotated with {Pages=[new Page("page","Page",
            [new("text",Text:"Sun",Spans:[new("Sun",Page:"page",Note:"A star")])])]}));
        var edited = LiveDesigner.Inspect(doc, "hall", 2).Apply(["", "", "once"]);
        Check(edited.Live!.Bindings!["station"].Sound == "once", "Edit audio from the visual inspector");

        foreach (var url in new[]{"file:///tmp/test", "javascript:void(0)", "https://user@site.test/",
            "https://site.test/a%2eEXE?x=1", "https://site.test/file.apk#here", "https://site.test/setup.msi",
            "https://example.org/dir;v=1/setup.exe", "https://example.org/dir%3Bv=1/setup%2EEXE%3Bx=2/",
            "https://example.org/dir;v=1/sub;lang=en/installer.apk;v=1?file=x.pdf", "https://example.org/a.cmd/;v=2"})
            Check(!ExternalDestination.TryCreate(url,out _), "Block unsafe web destinations");
        Check(ExternalDestination.TryCreate("https://example.org/dir;v=1/guide.pdf;lang=en",out _),
            "Allow web documents with path parameters");
        Check(ExternalDestination.TryCreate("https://example.org/guide", out var web) &&
            web.Warning.Contains("example.org"), "Preview the real external destination");

        using var editor = new AuthoringEditorSession();
        const string original = "  «Árbol».  \r\n\r\nOtra línea.\nOtra línea.  ";
        editor.Attach(new AuthoringAttachment("source.txt", original, null, null, null));
        await editor.SendAsync(new Provider(), "/conservar Añade una portada", false, CancellationToken.None, reviewChanges:true);
        editor.ApplyProposal();
        Check(string.Concat(editor.Document.AllBlocks().Select(b=>b.Text)) == original, "Exact original including spaces and repeats");
        using var inline = new AuthoringEditorSession();
        await inline.SendAsync(new Provider(), "/preserve Follow my stage directions\n" + original, false, CancellationToken.None);
        Check(inline.Document.AllBlocks().Single().Text == original, "Inline text preserves trailing spaces");
        using var draft = AuthoringDraft.CreateBlank();
        draft.Attach(new AuthoringAttachment("script.txt", "Acto I [[literal]]Texto A[[/literal]] ... [[literal]]Texto B[[/literal]]",null,null,null));
        const string request = "/preserve Add a cover";
        var turn = new AuthoringTurn(request, draft.BuildContext(false,out _,request:request), [],"test",[]);
        draft.Detach(draft.Attachments.Single());
        draft.Attach(new AuthoringAttachment("replacement.txt","Replacement text",null,null,null));
        var before = draft.Definition;
        AuthoringReply Reply(params string[] words) => new("ok", new Document("interactive-document",3,"Test",
            [new Page("one","One",words.Select(s=>new Block("text",Text:s)).ToArray())]));
        Reject(() => draft.ApplyProviderReply(Reply("Rewritten"), turn, false));
        Reject(() => draft.ApplyProviderReply(Reply("[[original-2]]","[[original-1]]"), turn, false));
        Reject(() => draft.ApplyProviderReply(Reply("[[original-1]]","[[original-1]]"), turn, false));
        Check(draft.Definition == before, "Failed directions leave draft untouched");
        draft.ApplyProviderReply(Reply("[[original-1]]","Bridge","[[original-2]]"), turn, false);
        Check(draft.Definition!.AllBlocks().Select(b=>b.Text).SequenceEqual(["Texto A","Bridge","Texto B"]), "Selective protection");
    }
}
