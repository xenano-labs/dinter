using Documentos;
using System.Text;
using System.Text.Json;

internal static class LiveChecks
{
    private static void Check(bool test, string message)
    {
        if (!test) throw new InvalidOperationException(message);
    }
    private static void Reject(Action action)
    {
        try { action(); } catch (InvalidDataException) { return; }
        throw new InvalidOperationException("Accepted an invalid v3 document or operation");
    }
    public static void Run()
    {
        var publication = Package.Open("Examples/v3/Decision-es.dint");
        var doc = publication.Definition;
        var blocks = doc.AllBlocks().Where(b=>b.Id!=null).ToDictionary(b=>b.Id!);
        var table = blocks["rates"];
        var chart = blocks["price"];
        var rules = new Dictionary<string,Formula>(doc.Live!.Rules!)
        {
            ["cheapest"] = new(JsonSerializer.SerializeToElement(new[]{"aggregate","min","rates","cost"}),"€"),
            ["gap"] = new(JsonSerializer.SerializeToElement(new object[]{"sub",new[]{"aggregate","max","rates","cost"},new[]{"rule","cheapest"}})),
            ["days"] = new(JsonSerializer.SerializeToElement(new object[]{"days",new[]{"date","2028-02-29"},new[]{"date","2027-11-30"}})),
            ["sample"] = new(JsonSerializer.SerializeToElement(new object[]{"round",new object[]{"mul",12345.67m,0.2m},2})),
            ["missing"] = new(JsonSerializer.SerializeToElement(new[]{"missing","excluded"})),
            ["bad"] = new(JsonSerializer.SerializeToElement(new object[]{"div",1,0})),
            ["cell"] = new(JsonSerializer.SerializeToElement(new[]{"cell","plans","Alba","days"})),
            ["protected"] = new(JsonSerializer.SerializeToElement(new object[]{"if",true,1,new[]{"rule","bad"}}))
        };
        doc = doc with { Live = doc.Live with { Rules=rules }};
        Contract.Validate(doc);
        var reader = new ReaderSession(doc);
        Check(reader.Calculate("days").Value is 91m && reader.Calculate("sample").Value is 2469.13m,"Dates and money");
        Check(reader.Calculate("missing") is {Status:"excluded",Value:null} && reader.Calculate("bad").Value==null &&
            reader.Calculate("protected").Value is 1m,"Missing values and conditional errors");
        Check(reader.Calculate("cell").Value is 3m,"Stable key lookup");
        Check(reader.Calculate("cheapest").Value is 82m && reader.Calculate("gap").Value is 28m,"Aggregate on computed fields");
        reader.SetValue("days","3");
        Check(reader.Visible(table).Count==2 && reader.Chart(chart).Points.Count==2 &&
            reader.Calculate("cheapest").Value is 90m,"Filtered table, chart and aggregate");
        reader.SetValue("n","12,5");
        Check(reader.Visible(table)[0].Value("cost").GetDecimal()==55.63m &&
            reader.Calculate("cheapest").Value is 55.63m,"Dependent column invalidation");
        reader.Select(table,0,true);
        reader.Select(table,2,true);
        reader.SetValue("diff","true");
        Check(reader.ComparisonFields(table).All(f=>f.Id!="rate"),"Only differences");
        reader.SearchTable(table,"Cima");
        Check(reader.Selected(table).Count==1 && reader.Calculate("gap").Value is 0m,"Hidden selections excluded");
        reader.SearchTable(table,"nothing");
        Check(reader.Chart(chart).Points.Count==0 && reader.Calculate("gap").Value==null,"Empty view");
        void Invalid(string json)
        {
            var broken = new Dictionary<string,Formula>(rules) {["volume"]=new(JsonSerializer.Deserialize<JsonElement>(json))};
            Reject(()=>Contract.Validate(doc with {Live=doc.Live with {Rules=broken}}));
        }
        Invalid("""["rule","volume"]""");
        Invalid("""["rule","cheapest"]""");
        Invalid("""["add",false,2]""");
        Invalid("""["input","absent"]""");
        Invalid("""["execute","x"]""");
        Invalid("""["cell","plans","Alba","missingField"]""");
        var incompatible = new Dictionary<string,Formula>(rules)
        {
            ["currency"]=new(JsonSerializer.SerializeToElement(10),"USD"),
            ["badCurrency"]=new(JsonSerializer.Deserialize<JsonElement>("""["add",["rule","currency"],["rule","cheapest"]]"""))
        };
        Reject(()=>Contract.Validate(doc with {Live=doc.Live with {Rules=incompatible}}));
        Invalid("""["if",true,2,"bad"]""");
        Reject(()=>Contract.Validate(doc with {Version=2}));
        Reject(()=>DocumentPresentation.ToVersion1(doc));
        var calc = LiveDesigner.Calculator(doc).Apply(["test","n","mul","2","€","sample"]);
        Check(new ReaderSession(calc).Calculate("test").Value is 80m,"Visual formula");
        var bound = LiveDesigner.Inspect(calc,"home",1).Apply(["accent","","test",""]);
        Check(new ReaderSession(bound).Resolve(bound.Pages[0].Blocks[1]).Text!.Contains("80"),"Visual binding");

        var folder = Directory.CreateTempSubdirectory("live-dinter-");
        try
        {
            doc = doc with {Pages=[doc.Pages[0] with {Blocks=[..doc.Pages[0].Blocks,
                new Block("tabs",Blocks:[new("group",Title:"First",Blocks:[new("text",Text:"One")]),
                    new("group",Title:"Next",Blocks:[new("text",Text:"Two")])]),
                new Block("input","note","Private",InputKind:"multiline")]},new Page("second","Second",[new("text",Text:"Body")])]};
            reader = new ReaderSession(doc);
            reader.AttachMemory(publication.Resources,folder.FullName);
            reader.Visit("second");
            reader.SetValue("note","do-not-share");
            reader.SetValue("n","401");
            var tabs = doc.Pages[0].Blocks[^2];
            reader.OpenTab(tabs,1);
            reader.Select(table,0,true);
            var fields = reader.ExportFields(doc.Pages[0]);
            string reviewed = ReaderSession.ReviewJson(fields.Where(f=>f.Id is "n" or "rates.cost"));
            using var payload = JsonDocument.Parse(reviewed);
            var exported = payload.RootElement.GetProperty("fields");
            Check(exported.GetArrayLength()==2 && exported[0].GetProperty("value").GetDecimal()==401m &&
                exported[1].GetProperty("unit").GetString()=="€" && !reviewed.Contains("do-not-share") &&
                fields.All(f=>f.Id!="note"),"Explicit answers and selected units only");
            string report = reader.ReportText();
            Check(report.Contains("Second") && report.Contains("401") && !report.Contains("do-not-share"),"Full report and privacy");
            string mark=reader.BookmarkJson();
            Check(!mark.Contains("share") && !File.ReadAllText(folder.GetFiles().Single().FullName).Contains("\"401\""),"Private by default");
            var defaultReader = new ReaderSession(doc);
            defaultReader.AttachMemory(publication.Resources,folder.FullName);
            Check(defaultReader.Tab(tabs)==1 && !defaultReader.IsSelected(table,0),"Tabs without private answers");
            reader.Remember(true);
            Check(!File.ReadAllText(folder.GetFiles().Single().FullName).Contains("do-not-share"),"Free text is never persisted");
            var restored = new ReaderSession(doc);
            restored.AttachMemory(publication.Resources,folder.FullName);
            Check(restored.ReadBookmark(mark)=="second" && restored.PageId=="second" &&
                restored.Tab(tabs)==1 && restored.IsSelected(table,0) && restored.Calculate("volume").Value is 401m,"Remember answers and page");
            var other = new ReaderSession(doc with {Title="other"});
            other.AttachMemory(publication.Resources,folder.FullName);
            Reject(()=>other.ReadBookmark(mark));
            restored.Visit("home");
            reader.SetValue("n","801");
            reader.SaveProgress();
            Check(reader.StorageError!=null,"Conflicting session must not overwrite progress");
            restored.Forget();
            Check(folder.GetFiles().Length==0,"Forget locally");
            using var draft = AuthoringDraft.CreateBlank();
            draft.Apply(doc);
            var context = draft.BuildContext(false,out var images);
            string revision = context.GetProperty("revision").GetString()!;
            var patch = JsonSerializer.SerializeToElement(new { revision,operations=new object[] {
                new {op="title",value="After"},new {op="cell",dataset="plans",row=0,field="rate",value=10}
            }});
            var turn = new AuthoringTurn("Edit",context,images,"1",[]);
            draft.ApplyProviderReply(new("OK",null,patch),turn,false);
            Check(draft.Definition!.Title=="After" && draft.Definition.Data!["plans"].Rows[0]["rate"].GetInt32()==10,"Atomic patch");
            Reject(()=>draft.ApplyProviderReply(new("stale",null,patch),turn,false));
            Check(draft.Undo() && ReferenceEquals(draft.Definition,doc),"Undo patch");
            Reject(()=>draft.ApplyProviderReply(new("replacement",doc),turn,false));
            var source = new AuthoringAttachment("change.csv", "cost,750", null, null, null);
            var picture = AuthoringAttachment.Read("Examples/ladera/recursos/ladera.png");
            draft.Attach(source);
            draft.Attach(picture);
            var indexed = draft.BuildContext(false, out var withheld);
            Check(indexed.TryGetProperty("files", out var files) && files.GetArrayLength() == 2 &&
                files[0].GetProperty("Text").GetString() == source.Text &&
                files[1].GetProperty("Resource").GetString() == picture.Resource &&
                withheld.Length == 0 && !indexed.GetRawText().Contains(Convert.ToBase64String(picture.Image!)),
                "Indexed edits keep the attachment text and resource names without sending image bytes");
            draft.BuildContext(true, out var shared);
            Check(shared is [var image] && image == picture, "Indexed edits respect explicit image sharing");
            draft.Detach(picture);
            draft.Detach(source);
            var oversized = source with { Text = new string('x', AuthoringDraft.ContextLimit) };
            draft.Attach(oversized);
            Reject(() => draft.BuildContext(false, out _));
            draft.Detach(oversized);
            var big = doc with { Description=new string('x',230000) };
            draft.Apply(big);
            Check(Encoding.UTF8.GetByteCount(draft.BuildContext(false,out _).GetRawText())<64001,"Indexed request");
        }
        finally { folder.Delete(true); }
        Console.WriteLine("OK: live v3 calculations, linked views, reader state, visual rules and scoped authoring.");
    }
}
