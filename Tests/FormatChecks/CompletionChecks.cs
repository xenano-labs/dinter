using Documentos;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

internal static class CompletionChecks
{
    static void Check(bool valid,string message)
    {
        if(!valid) throw new InvalidOperationException(message);
    }

    private static void Reject(Action action)
    {
        try {action();}
        catch(InvalidDataException){return;}
        throw new InvalidOperationException("Expected rejection");
    }

    public static void Run(Document cinema)
    {
        static string[] Values(PresentationInspector step,string? first=null) =>
            step.Fields.Select((field,i)=>i==0 && first!=null ? first : field.Value).ToArray();
        static PresentationInspector Next(PresentationInspector step,string selected) =>
            step.Next!(Values(step,selected));
        Check(ColumnDesigner.Uses(cinema,"budget","fixed").Any(),"References before deletion");
        var fields=ColumnDesigner.Start(cinema,"budget");
        var used=Next(fields,"fixed");
        Check(!used.Fields[0].Choices!.Contains("remove"),"Cannot delete a referenced field");
        Reject(()=>Next(used,"remove"));
        var budget=cinema.Datasets["budget"];
        var extended=cinema with {Data=new(cinema.Datasets) {["budget"]=budget with {
            Fields=[..budget.Fields,new("extra","Extra","number")]}}};
        var extra=Next(ColumnDesigner.Start(extended,"budget"),"extra");
        var cleared=Next(extra,"remove").Apply([]);
        Check(AuthoringDraft.Manifest(cleared)==AuthoringDraft.Manifest(cinema),"Remove only unused column");
        var computed=Next(extra,"formula");
        var modified=computed.Apply(Values(computed));
        Check(modified.Live!.Datasets!["budget"].Columns!.ContainsKey("extra"),"New calculated column");
        Check(AuthoringPresentation.PreviewWidths.SequenceEqual(new[]{0,320,390,768,1024,1440}),"Preview widths");
        var form=FormulaDesigner.Start(cinema).Next!(["","budget"]);
        form=Next(Next(form,"0"),"if");
        form=Next(Next(form,"1"),"gt");
        var references=Next(Next(form,"2"),"ref");
        var choice=Array.FindIndex(references.Fields[0].ChoiceLabels!,s=>s.EndsWith(" · n",StringComparison.Ordinal));
        Check(choice>=0,"Named input");
        form=Next(references,choice.ToString());
        form=Next(Next(Next(form,"3"),"number"),"100");
        form=Next(Next(Next(form,"4"),"number"),"25,50");
        var sample=Next(form,"test");
        var result=sample.Next!(Values(sample));
        var edited=result.Apply(Values(result));
        var player=new ReaderSession(edited);
        Check(player.Calculate("budget").Value is 25.5m,"Branch and decimal via the shared visual form");
        player.SetValue("n","100");
        Check(player.Calculate("budget").Value is 0m && cinema.Live?.Rules?.ContainsKey("budget")==false,
            "False branch and isolation");
        var existing=FormulaDesigner.Start(edited).Next!(["budget",""]);
        Check(existing.Fields[0].Choices!.Length==7,"Reopen nested expression");
        form=Next(Next(existing,"1"),"number");
        form=Next(form,"42");
        Reject(()=>form.Apply(Values(form)));
        Check(PublicationReview.Issues(edited).Any(w=>w.Contains("budget",StringComparison.Ordinal)),"Unreferenced rule");
        var faint=cinema with {Pages=[new Page("home","Test",[new Block("text",Text:"Low contrast",
            Style:new("#FFFFFF","#FFFFFF"))])],Live=null,Data=null};
        Check(PublicationReview.Issues(faint).Any(),"Low contrast review");
        var draft=player.Review("letter","Hello\nA\nB\nBye");
        player.EditReview("letter",draft.Text,"Dear team\nA\nB\nBye");
        var change=player.Review("letter","Hello\nB\nC\nBye");
        Check(change.Merged.ReplaceLineEndings("\n")=="Dear team\nB\nC\nBye" &&
            change.Changes.Contains("− A") && change.Changes.Contains("+ C"),"Review changes without losing edits");
        var folder=Directory.CreateTempSubdirectory("dinter-completion-");
        try
        {
            string? secret=null;
            var protect=ReadingProtection.Create(()=>secret,s=>secret=s)!;
            player.AttachMemory(new Dictionary<string,byte[]>(),folder.FullName,protect);
            player.Visit("plan");
            player.SetReadingColors(2);
            player.SetValue("note","Private text");
            Check(secret==null,"No key before opt in");
            player.KeepNotes(true);
            Check(secret!=null && player.StorageError==null,"Key stored");
            var resumed=new ReaderSession(edited);
            resumed.AttachMemory(new Dictionary<string,byte[]>(),folder.FullName,ReadingProtection.Create(()=>secret,_=>throw new IOException()));
            Check(resumed.ReadingColors==2 && resumed.Input(edited.AllBlocks().First(b=>b.Id=="note"))=="Private text",
                "Restored protected notes");
            resumed.Pause(true);
            var another=new ReaderSession(edited);
            another.AttachMemory(new Dictionary<string,byte[]>(),folder.FullName);
            another.Visit("plan");
            Check(another.Paused && !another.RememberNotes && folder.GetFiles("*.json").Length==0,"Persistent opt out");
            another.Pause(false);
            Check(another.StorageError==null && folder.GetFiles("*.json").Length==1,"Resume memory");
            another.ForgetAll();
            Check(folder.GetFiles().Length==0,"Clean all memory");
            var tableText="Concepto\tPrecio\n"+string.Join("\n",Enumerable.Repeat("Sala\t100",60));
            var printed=SourceIndex.Create(ReaderSession.PrintPdf(tableText),CancellationToken.None);
            Check(printed.Pages.Length==2 && printed.Pages.All(s=>s.Contains("Concepto")),"Repeat table headings");
            var bytes=ReaderSession.PrintPdf("Page one\n\nEvidence 42 euros.");
            var index=SourceIndex.Create(bytes,CancellationToken.None);
            const string pdf="recursos/source.pdf";
            var cite=new Citation(1,"Evidence 42 euros.");
            Document Cited(Citation quoted) => faint with {
                Pages=[new("home","Intro",[new Block("text","fact",Text:"42")])],
                Live=new(SourcePdf:pdf,Evidence:index,Bindings:new(){["fact"]=new(Cite:quoted)})};
            var file=Path.Combine(folder.FullName,"evidence.dint");
            Package.Pack(Cited(cite),new Dictionary<string,byte[]>{{pdf,bytes}},file);
            Check(new ReaderSession(Package.Open(file).Definition).Evidence(cite).Contains("Page one"),"Offline page");
            Reject(()=>Contract.Validate(Cited(cite with { Page=0 })));
            Reject(()=>Contract.Validate(Cited(cite with { Quote="43 euros" })));
            Reject(()=>Package.Pack(Cited(cite),new Dictionary<string,byte[]>{{pdf,ReaderSession.PrintPdf("Other")}},
                Path.Combine(folder.FullName,"wrong.dint")));
        }
        finally {folder.Delete(true);}
        Console.WriteLine("OK: visual formula editor, linked PDF evidence, review, protected notes, draft merge and reading preferences.");
    }
}
