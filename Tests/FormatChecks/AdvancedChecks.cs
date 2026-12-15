using Documentos;
using System.Security.Cryptography;
using System.Text.Json;
using UglyToad.PdfPig;

internal static class AdvancedChecks
{
    private static void Check(bool condition,string label)
    {
        if(!condition) throw new InvalidOperationException(label);
    }
    private static void Reject(Action action)
    {
        try { action(); } catch(InvalidDataException) { return; }
        throw new InvalidOperationException("Invalid proposal accepted");
    }

    private sealed class Fixture(Document proposal) : IAuthoringProvider
    {
        public Task ConnectAsync(CancellationToken token) => Task.CompletedTask;
        public Task<AuthoringReply> GenerateAsync(AuthoringTurn turn,CancellationToken token)
        {
            Check(turn.RequireDocument && turn.Context.GetProperty("composition").GetString()==AgentComposition.Command(turn.Message),
                "Command must reach provider as an explicit creation request");
            return Task.FromResult(new AuthoringReply("Proposal",proposal));
        }
    }

    public static async Task Run()
    {
        var cinema=Package.Open("Examples/v3/Cinema-es.dint").Definition;
        CompletionChecks.Run(cinema);
        var doc=Package.Open("Examples/v3/Decision-es.dint").Definition;
        Check(AgentComposition.Command("Mention /interactive in the text")==null &&
            AgentComposition.Command("/interactiveXYZ")==null,"Never run embedded commands");
        foreach (var command in AgentComposition.Commands)
        {
            using var editor=new AuthoringEditorSession();
            await editor.SendAsync(new Fixture(cinema),command+" Cine",false,CancellationToken.None,reviewChanges:true);
            Check(editor.Proposal!=null && editor.Document.Pages.Length==1,"Review before application");
            var appended=AgentComposition.Append(doc,cinema,command);
            Check(appended.Pages.Length==4 && ReferenceEquals(appended.Pages[0],doc.Pages[0]),"Preserve original");
        }
        Reject(()=>AgentComposition.Append(doc,doc,"/mindmap"));
        var twice=AgentComposition.Append(cinema,cinema,"/interactive");
        Check(twice.Pages.Length==6 && twice.Datasets.Count==2,"Isolated IDs even on repeated composition");
        var viewer=new ReaderSession(cinema);
        Check(viewer.Calculate("net").Value is 20m,"Initial balance");
        var attendance=cinema.AllBlocks().Single(b=>b.Id=="n");
        Check(viewer.Binding(attendance)?.Step==1,"Attendance counts whole people");
        Reject(()=>viewer.SetValue("n","99.9"));
        viewer.SetValue("n","100");
        Check(viewer.Calculate("net").Value is -100m,"Exact selected attendance");
        viewer.SetValue("n","120");
        Reject(()=>Contract.Validate(cinema with {Live=cinema.Live! with {
            Bindings=new(cinema.Live.Bindings!) {["n"]=new(Step:7)} }}));
        viewer.SetValue("category","1");
        Check(viewer.Calculate("visible").Value is 700m && viewer.Calculate("net").Value is 20m,"Filtered subtotal");
        for(int i=0;i<200;i++)
        {
            int guests=i%181;
            viewer.SetValue("n",guests.ToString());
            var fresh=new ReaderSession(cinema);
            fresh.SetValue("n",guests.ToString());
            Check(viewer.Calculate("net").Value is decimal v && v==guests*6m-700m &&
                Equals(fresh.Calculate("net").Value,v),"Incremental calculations");
        }
        var original=doc.AllBlocks().ToArray();
        int at=Array.FindIndex(original,b=>b.Id=="rates");
        doc=AdvancedDesigner.Filter(doc,"home",at).Apply(["carrier"]);
        var filter=doc.AllBlocks().Single(b=>b.Type=="selector");
        var data=AdvancedDesigner.Import(doc,"plans").Apply(["carrier;days;fixed;rate\nEcho;3;0;1,40"]);
        var r=new ReaderSession(data);
        var table=data.AllBlocks().Single(b=>b.Id=="rates");
        Check(r.Options(filter).Length==6,"Dynamic selector with a fifth row");
        r.Select(table,1,true);
        r.Choose(filter,5);
        var echo=r.Visible(table).Single();
        Check(echo.Value("cost").GetDecimal()==56m && r.Selected(table).Count==0 && r.HiddenSelection(table).Contains("Brisa"),
            "Filtered rows, hidden choice and decimal import");
        r.Choose(filter,0);
        Check(r.Selected(table).Count==1 && r.SelectionText().Contains("Brisa"),"Restore selection");
        Reject(()=>AdvancedDesigner.Import(data,"plans").Apply(["carrier;days\nEcho;4"]));
        Reject(()=>AdvancedDesigner.Import(data,"plans").Apply(["carrier;cost\nOther;50"]));
        var six=AdvancedDesigner.Import(data,"plans").Apply(["""[{"carrier":"Foxtrot","days":2,"fixed":4,"rate":1}]"""]);
        Check(new ReaderSession(six).Options(filter).Length==7,"JSON import");
        var duplicate=AdvancedDesigner.Duplicate(cinema,"plan",0);
        Check(duplicate.AllBlocks().Count(b=>b.Type=="input")==5,"Duplicate group and remap IDs");
        var conditional=AdvancedDesigner.Condition(data).Apply(["branch","input:diff","rule:volume","0","","test"]);
        var selected=new ReaderSession(conditional);
        selected.SetValue("diff","true");
        Check(selected.Calculate("branch").Value is 40m,"Conditional formula references");
        var ctx=AuthoringPatch.Context(data,"volume");
        var patch=JsonSerializer.SerializeToElement(new { revision=AuthoringPatch.Revision(data),
            operations=new object[]{new {op="rule",id="volume",value=3},new {op="variant",id="subtitle",value="warning"}} });
        var edited=AuthoringPatch.Apply(data,patch,ctx);
        Check(new ReaderSession(edited).Calculate("volume").Value is 3m &&
            edited.Live!.Bindings!["subtitle"].Variant=="warning","Scoped rule and design edits");
        var folder=Directory.CreateTempSubdirectory("reading-v3-");
        try
        {
            byte[] key=RandomNumberGenerator.GetBytes(32);
            byte[] Protect(byte[] bytes,byte[] id,bool encrypt)
            {
                using var aes=new AesGcm(key,16);
                if (encrypt)
                {
                    byte[] encrypted=new byte[bytes.Length+28];
                    RandomNumberGenerator.Fill(encrypted.AsSpan(0,12));
                    aes.Encrypt(encrypted.AsSpan(0,12),bytes,encrypted.AsSpan(28),encrypted.AsSpan(12,16),id);
                    return encrypted;
                }
                byte[] plain=new byte[bytes.Length-28];
                aes.Decrypt(bytes.AsSpan(0,12),bytes.AsSpan(28),bytes.AsSpan(12,16),plain,id);
                return plain;
            }
            viewer.AttachMemory(new Dictionary<string,byte[]>(),folder.FullName,Protect);
            viewer.Visit("plan");
            viewer.ScrollPosition(135);
            viewer.SetZoom(1.5);
            viewer.SetValue("note","Private-text");
            viewer.KeepNotes(true);
            Check(!File.ReadAllText(folder.GetFiles().Single().FullName).Contains("Private-text"),"Encrypted storage");
            var fresh=new ReaderSession(cinema);
            fresh.AttachMemory(new Dictionary<string,byte[]>(),folder.FullName,Protect);
            Check(fresh.Input(cinema.AllBlocks().Single(b=>b.Id=="note"))=="Private-text" &&
                fresh.Offset==135 && fresh.Zoom==1.5,"Protected notes and position");
            Check(!fresh.BookmarkJson().Contains("Private-text") && !fresh.ReportText().Contains("Private-text"),"No private notes");
            File.WriteAllText(Path.Combine(folder.FullName,"keep.json"),"{}");
            fresh.ForgetAll();
            Check(folder.GetFiles().Single().Name=="keep.json","Only remove reader records");
        }
        finally {folder.Delete(true);}
        using var pdf=PdfDocument.Open(ReaderSession.PrintPdf(viewer.ReportText()+"\n"+string.Join("\n",Enumerable.Repeat("Proyección 12,25 €",100))));
        Check(pdf.NumberOfPages>=3 && pdf.GetPages().Any(p=>p.Text.Contains("12,25")),"Paginated reviewed PDF");
        Console.WriteLine("OK: agent proposals, connected filters, imports, editing, privacy and PDF output.");
    }
}
