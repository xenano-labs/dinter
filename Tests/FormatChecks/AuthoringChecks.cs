using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Documentos;

internal static class AuthoringChecks
{
    private static async Task VerifyIndexedAttachmentsAsync()
    {
        const string request = "Change only cell plans row 0 rate using attached change.csv";
        using var draft = AuthoringDraft.CreateBlank();
        draft.Apply(Package.Open("Examples/v3/Decision-es.dint").Definition);
        foreach (string csv in new[] { "rate\n750", "rate\n900" })
        {
            var file = new AuthoringAttachment("change.csv", csv, null, null, null);
            draft.Attach(file);
            var context = draft.BuildContext(false, out var images, request: request);
            var turn = new AuthoringTurn(request, context, images, "test", []);
            using var client = new HttpClient(new Stub(async message =>
            {
                using var body = JsonDocument.Parse(await message.Content!.ReadAsStringAsync());
                var content = body.RootElement.GetProperty("messages").EnumerateArray().Last().GetProperty("content");
                using var input = JsonDocument.Parse(content.GetString()!);
                Require(input.RootElement.TryGetProperty("sourceData", out var data) &&
                    data.GetProperty("mode").GetString() == "patch" &&
                    data.GetProperty("revision").GetString() == context.GetProperty("revision").GetString() &&
                    data.GetProperty("files")[0].GetProperty("Text").GetString() == csv,
                    "The Ollama request preserves the attached CSV and the scoped edit index");
                return Json(new { message = new { content = "{\"message\":\"OK\"}" } });
            }));
            var provider = new OllamaAuthoringProvider("http://127.0.0.1:11434", "test-model", client);
            await provider.GenerateAsync(turn, CancellationToken.None);
            draft.Detach(file);
        }
    }

    private static async Task VerifyOpenBriefsAsync()
    {
        using var client = new HttpClient(new Stub(async request =>
        {
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            var messages = body.RootElement.GetProperty("messages");
            string system = messages[0].GetProperty("content").GetString()!;
            Require(!system.Contains("deliver.py") && !system.Contains("authoring.md") && !system.Contains("<!-- external"),
                "The editor never asks the model to operate an external delivery channel");
            var schema = body.RootElement.GetProperty("format");
            var manifest = schema.GetProperty("properties").GetProperty("manifest").GetProperty("anyOf")[0];
            Require(manifest.GetProperty("properties").TryGetProperty("pages", out _) &&
                manifest.GetProperty("properties").GetProperty("version").GetProperty("const").GetInt32() == Contract.LiveVersion,
                "An ordinary brief keeps the full document grammar, even with a single attachment");
            const string response = """
                {"message":"OK","manifest":{"format":"interactive-document","version":3,"title":"Una carta",
                "pages":[{"id":"a","title":"A","blocks":[{"type":"text","text":"Una frase."}]},
                         {"id":"b","title":"B","blocks":[{"type":"text","text":"Otra frase."}]}]}}
                """;
            return Json(new { message = new { content = response } });
        }));
        var provider = new OllamaAuthoringProvider("http://127.0.0.1:11434", "test-model", client);
        using var draft = AuthoringDraft.CreateBlank();
        foreach (var request in new[] {
            "Crea dos cartas sobre decidir entre 2 o 3 caminos sin gráficos.",
            "Crea dos cartas sobre un tablero de casillas.",
            "Titula las dos cartas Preguntas y respuestas.",
            "Crea dos cartas que acompañen a esta imagen." })
        {
            if (request.Contains("imagen")) draft.Attach(AuthoringAttachment.Read("Examples/ladera/recursos/ladera.png"));
            var context = draft.BuildContext(false, out var images, includeDraft: false, request: request);
            var result = await provider.GenerateAsync(new AuthoringTurn(request, context, images, "test", [], true), default);
            Require(result.Document?.Pages.Length == 2, "A word or attachment cannot silently force a one-page preset");
        }
    }

    public static async Task RunAsync(PublishedDocument sample)
    {
        await VerifyIndexedAttachmentsAsync();
        await VerifyOpenBriefsAsync();
        using(var model=new HttpClient(new Stub(_=>Task.FromResult(Json(new {message=new {
            content=JsonSerializer.Serialize(new{title="Material",inputLabel="Unidades",resultLabel="Total"})}})))))
        {
            var local=new OllamaAuthoringProvider("http://127.0.0.1:11434","test-model",model);
            using var editor=new AuthoringEditorSession();
            await editor.SendAsync(local,"/interactive Calcula 8 lotes de 1,5 metros cada uno",false,CancellationToken.None);
            var session=new ReaderSession(editor.Document);
            Require(session.Calculate("total").Value is 12m && editor.Document.Live!.Rules!["total"].Unit=="metros",
                "Explicit unit rate takes precedence over generated prose");
            session.SetValue("quantity","3");
            Require(session.Calculate("total").Value is 4.5m,"Recompute quantity in original units");
        }
        var providers = typeof(IAuthoringProvider).Assembly.GetExportedTypes()
            .Where(type => !type.IsInterface && typeof(IAuthoringProvider).IsAssignableFrom(type));
        Require(providers.ToHashSet().SetEquals([typeof(OllamaAuthoringProvider), typeof(CloudAuthoringProvider)]),
            "The distribution includes only its advertised providers");
        string directory = Directory.CreateTempSubdirectory("dinter-authoring-").FullName;
        try
        {
            VerifyLooks(directory);
            string source = Path.Combine(directory, "manual.html");
            string png = Path.Combine(directory, "figura.png");
            File.WriteAllBytes(png, sample.Resources.First(item => item.Key.EndsWith(".png", StringComparison.Ordinal)).Value);
            File.WriteAllText(source, """
                <!doctype html><meta charset="utf-8"><title>Manual de pruebas</title>
                <body style="background: #101010; color: #F5F6F1">
                <h1>Manual de pruebas</h1>
                <ol start="4"><li>Primera</li><li><a href="#tema">Sección</a></li></ol>
                <ul><li><a href="#segunda">Segunda sección</a></li></ul>
                <a href="https://example.test/guia">Referencia</a>
                <script>NeverSendThis()</script>
                <h2 id="tema" onclick="NeverSendThis()">Tema</h2>
                <img src="figura.png" alt="Figura original">
                <div id="segunda"><h2>Segunda sección</h2><p>Texto de la segunda sección.</p></div>
                """);
            var draft = new AuthoringDraft();
            draft.Open(source);
            var imported = draft.Definition!;
            Require(imported.Pages.Select(page => page.Id).SequenceEqual(["contenido", "tema", "segunda"]) &&
                imported.Pages[0].Blocks.Any(block => block.Type == "link" && block.Page == "tema") &&
                imported.Pages[1].Blocks.Any(block => block.Type == "image") &&
                imported.AllBlocks().Any(block => block.Text == "Texto de la segunda sección."),
                "HTML authoring keeps native links, heading and container destinations, and packaged images");
            Require(HtmlImport.Read(source).Definition.Pages.Length == 1, "Offline import keeps its original flow");
            Require(imported.Pages[1].Style?.Background == "#101010" && imported.Pages[2].Style?.Background == "#101010" &&
                imported.Pages[1].Blocks.Any(block => block.Style?.Foreground == "#F5F6F1"),
                "Extracted pages preserve the background behind inherited light text");
            Require(imported.Pages[0].Blocks.Any(block => block.Text == "4. Primera") &&
                imported.Pages[0].Blocks.Any(block => block.Title == "5. Sección" && block.Page == "tema") &&
                imported.Pages[0].Blocks.Any(block => block.Title == "• Segunda sección" && block.Page == "segunda"),
                "Ordered and unordered items keep their markers when using native links");
            try
            {
                draft.ApplyHtmlConversion(imported with { Pages = [imported.Pages[2]] });
                throw new InvalidOperationException("Accepted an import proposal that lost the index and image");
            }
            catch (InvalidDataException) { }
            Require(ReferenceEquals(draft.Definition, imported), "An incomplete AI conversion keeps the imported draft");
            var lostLink = imported.Pages[0] with { Blocks = imported.Pages[0].Blocks.Where(block => block.Url is null).ToArray() };
            try
            {
                draft.ApplyHtmlConversion(imported with { Pages = [lostLink, .. imported.Pages.Skip(1)] });
                throw new InvalidOperationException("Accepted an import proposal that lost an external link");
            }
            catch (InvalidDataException) { }
            Require(ReferenceEquals(draft.Definition, imported), "A lost external destination preserves the imported draft");
            VerifyPageIdCollisions(directory);
            VerifyDocumentAttachments(directory);
            var attachment = AuthoringAttachment.Read(png);
            draft.Attach(attachment);
            var context = draft.BuildContext(shareImages: false, out var images);
            Require(images.Length == 0 && !context.GetRawText().Contains("NeverSendThis", StringComparison.Ordinal),
                "Scripts and unapproved image bytes stay out of provider context");
            Require(context.GetProperty("source").GetProperty("Text").GetString()!.Contains("href=\"#tema\"", StringComparison.Ordinal),
                "The provider sees the index destination");
            Require(draft.BuildContext(shareImages: true, out images).GetProperty("schema").GetProperty("$defs")
                .TryGetProperty("block", out _) && images.Single() == attachment, "The skill uses the shipped schema and opt-in images");

            var original = draft.Definition!;
            var authored = original with
            {
                Title = "Manual convertido",
                Pages = [
                    new Page("inicio", "Índice", [new Block("link", Title: "Tema", Page: "tema")]),
                    new Page("tema", "Tema", [new Block("image", Text: "Figura", Resource: attachment.Resource)])
                ]
            };
            string reply = JsonSerializer.Serialize(new
            {
                message = "Índice preparado.",
                manifest = JsonSerializer.Deserialize<JsonElement>(AuthoringDraft.Manifest(authored))
            });
            var turn = new AuthoringTurn("Convierte el manual.", context, [], Guid.NewGuid().ToString("N"), []);

            int chatRequests = 0;
            using (var ollama = new HttpClient(new Stub(async request =>
            {
                if (request.RequestUri!.AbsolutePath == "/api/tags")
                    return Json(new { models = new object[] { new { name = "test-model" }, new { name = "other:cloud" },
                        new { name = "remote-alias", remote_host = "https://ollama.com" }, new { name = "local-embed" }, new { name = "test-model" } } });
                if (request.RequestUri!.AbsolutePath == "/api/show")
                    return Json(new
                    {
                        capabilities = new[] { "completion", "thinking" },
                        model_info = new Dictionary<string, object>
                        {
                            ["general.architecture"] = "test",
                            ["test.context_length"] = 12_288
                        }
                    });
                Require(request.RequestUri!.AbsolutePath == "/api/chat", "Ollama native chat route");
                chatRequests++;
                using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
                Require(body.RootElement.GetProperty("model").GetString() == "test-model", "The chosen Ollama model is used");
                Require(body.RootElement.GetProperty("options").GetProperty("num_ctx").GetInt32() is >= 8192 and <= 12_288 &&
                    !body.RootElement.GetProperty("think").GetBoolean(), "Authoring reserves enough context without a separate reasoning response");
                Require(!body.RootElement.GetProperty("truncate").GetBoolean() && !body.RootElement.GetProperty("shift").GetBoolean(),
                    "Ollama cannot silently drop source text or shift out history");
                var definitions = body.RootElement.GetProperty("format").GetProperty("$defs");
                var pageShape = definitions.GetProperty("page");
                Require(!pageShape.GetProperty("additionalProperties").GetBoolean() &&
                    !pageShape.GetProperty("properties").TryGetProperty("default", out _) &&
                    definitions.GetProperty("block").GetProperty("properties").GetProperty("default")
                        .GetProperty("type").ValueEquals("integer"),
                    "Ollama receives the page grammar and constrains defaults in all blocks to integers");
                Require(body.RootElement.GetProperty("messages")[0].GetProperty("content").GetString()!.Contains("Dinter documents", StringComparison.Ordinal),
                    "The built-in skill is sent to Ollama as system instructions");
                Require(body.RootElement.GetProperty("messages")[1].GetProperty("content").GetString()!.Contains("Sección", StringComparison.Ordinal),
                    "The model sees the source text without unnecessary escapes");
                return Json(new { message = new { content = reply } });
            })))
            {
                var provider = new OllamaAuthoringProvider("http://127.0.0.1:11434", "test-model", ollama);
                var installed = await OllamaAuthoringProvider.ListModelsAsync("http://127.0.0.1:11434", CancellationToken.None, ollama);
                Require(installed.Select(model => model.Id).SequenceEqual(["test-model", "local-embed"]),
                    "Ollama lists installed models once and excludes cloud models, including aliases");
                await provider.ConnectAsync(CancellationToken.None);
                try
                {
                    await provider.GenerateAsync(turn with { Images = images }, CancellationToken.None);
                    throw new InvalidOperationException("Sent an image to a model without vision");
                }
                catch (InvalidDataException error) when (error.Message == UiText.Get("AuthoringOllamaVisionRequired")) { }
                try
                {
                    var tooLarge = JsonSerializer.SerializeToElement(new { source = new string('a', 150_000) });
                    await provider.GenerateAsync(turn with { Context = tooLarge }, CancellationToken.None);
                    throw new InvalidOperationException("An oversized authoring request reached Ollama");
                }
                catch (InvalidDataException) { }
                Require(chatRequests == 0, "Oversized Ollama input is rejected before sending it");
                draft.Apply((await provider.GenerateAsync(turn, CancellationToken.None)).Document!);
            }

            await VerifyCloudAsync(turn with { Images = images, History = [new("user", "Hola"), new("assistant", "Bienvenido")] }, reply);
            await VerifyDraftReplyRecoveryAsync(turn, reply);

            try
            {
                draft.Apply(authored with { Pages = [authored.Pages[0]] });
                throw new InvalidOperationException("Accepted an invalid destination");
            }
            catch (InvalidDataException) { }
            Require(draft.Definition!.Pages.Length == 2, "A rejected proposal preserves the existing draft");

            string output = Path.Combine(directory, "editado.dint");
            draft.Save(output);
            var saved = Package.Open(output);
            Require(saved.Definition.Title == authored.Title && saved.Resources.Count == 1 &&
                saved.Resources[attachment.Resource!].SequenceEqual(attachment.Image!), "Save and reopen embed the referenced image");
            draft.Apply(authored with { Title = "Título revisado" });
            draft.Save(output, replace: true);
            Require(Package.Open(output).Definition.Title == "Título revisado", "Replace validates and saves the revised document");
            await VerifyEditorSessionAsync(directory, imported, source, attachment, sample);
            await VerifyMediaAuthoringAsync(directory, attachment);
            await VerifyProviderSessionAsync(directory);
            await VerifyAssistedEditingAsync();
            VerifySpreadsheetImport(directory);
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    private static void VerifyLooks(string directory)
    {
        var source = new Document(Contract.Format, 2, "Cuaderno",
            [new Page("start", "Inicio", [new Block("group", Blocks: [
                new Block("text", Text: "Más información", Spans: [new TextSpan("Más información", Page: "end")],
                    Style: new BlockStyle(Alignment: "center"))], Style: new BlockStyle(Layout: new FlowLayout(2, 220, 12)))]),
             new Page("end", "Destino", [new Block("text", Text: "Destino")])]);
        var themes = AuthoringLooks.Theme(source);
        Require(ReferenceEquals(source, themes.Apply(["PresentationKeep"])), "No-op theme");
        foreach (var theme in themes.Fields.Single().Choices!.Skip(1))
        {
            var themed = themes.Apply([theme]);
            Contract.Validate(themed);
            var styles = AuthoringLooks.Paragraph(themed, "start", 1);
            foreach (var role in styles.Fields.Single().Choices!.Skip(1))
            {
                var doc = styles.Apply([role]);
                var path = Path.Combine(directory, $"{theme}-{role}.dint");
                Package.Pack(doc, new Dictionary<string, byte[]>(), path);
                var saved = Package.Open(path).Definition;
                var group = saved.Pages[0].Blocks[0];
                var paragraph = group.Blocks!.Single();
                Require(group.Style?.Layout?.Columns == 2 && paragraph.Style?.Alignment == "center" &&
                    paragraph.Text == "Más información" && paragraph.Spans?.Single().Page == "end" &&
                    DocumentPresentation.PageStyle(saved, saved.Pages[0])?.Background == themed.Theme!.Page!.Background &&
                    DocumentPresentation.BlockStyle(saved, paragraph)?.FontSize > 0, "Saved theme and paragraph " + role);
            }
        }
        using var draft = AuthoringDraft.CreateBlank();
        draft.Apply(source);
        draft.Apply(themes.Apply(["PresentationAtlas"]));
        Require(draft.Undo() && draft.Definition?.Theme is null && draft.Redo() && draft.Definition?.Theme is not null,
            "Undo and redo presentation changes");
    }

    private static async Task VerifyMediaAuthoringAsync(string directory, AuthoringAttachment image)
    {
        using var editor = new AuthoringEditorSession(startEmpty: true);
        var audio = AuthoringAttachment.Read(Path.Combine("Examples", "ladera", "recursos", "cover-description.wav"), imagesOnly: false);
        var video = AuthoringAttachment.Read(Path.Combine("Examples", "media", "ladera-solar.mp4"), imagesOnly: false);
        editor.Attach(audio);
        editor.Attach(video);
        editor.Attach(image);

        var provider = new TurnProvider(turn =>
        {
            var files = turn.Context.GetProperty("files").EnumerateArray().ToArray();
            Require(turn.RequireDocument && turn.Context.GetProperty("draft").ValueKind == JsonValueKind.Null &&
                turn.Context.GetProperty("source").ValueKind == JsonValueKind.Null &&
                turn.Message.Contains("120 MWh", StringComparison.Ordinal),
                "A short request can author a document from pasted content with no source document");
            Require(files.Select(file => file.GetProperty("Resource").GetString()).SequenceEqual([audio.Resource, video.Resource, image.Resource]) &&
                files.Take(2).Select(file => file.GetProperty("MimeType").GetString()).SequenceEqual(["audio/wav", "video/mp4"]) &&
                files.Take(2).All(file => file.GetProperty("Text").ValueKind == JsonValueKind.Null && !file.TryGetProperty("Image", out _)) &&
                turn.Images.SequenceEqual([image]),
                "The assistant receives media references and only the opted-in photo bytes");
            return new("Visita preparada.", new Document(Contract.Format, 2, "Visita", [
                new Page("visita", "Visita", [
                    new Block("text", Text: "Norte produjo 120 MWh."),
                    new Block("image", Text: "Ilustración de la planta", Resource: image.Resource),
                    new Block("audio", Title: "Audiodescripción", Text: "Descripción de la ilustración", Resource: audio.Resource),
                    new Block("video", Title: "Vídeo de la instalación", Resource: video.Resource)
                ])
            ]));
        }, supportsImageInput: true);
        await editor.SendAsync(provider, "Crea un .dint para la visita. Norte: 120 MWh. Incluye estos medios.",
            shareImages: true, CancellationToken.None);
        string destination = Path.Combine(directory, "visita.dint");
        editor.Save(destination);
        var saved = Package.Open(destination);
        Require(saved.Resources.Count == 3 && new[] { image, audio, video }.All(attachment =>
            saved.Resources[attachment.Resource!].SequenceEqual(attachment.Image!)),
            "The saved document reopens with the supplied photo, audio and video bytes");
    }

    private static void VerifySpreadsheetImport(string directory)
    {
        string csv = Path.Combine(directory, "sales.csv");
        File.WriteAllText(csv, "Product;Quantity;Confirmed\nDesk;12.5;true\nChair;2;false\n");
        var imported = AuthoringSpreadsheet.Read(csv, 0, CancellationToken.None);
        Require(imported.Fields.Select(field => field.Type).SequenceEqual(["text", "number", "boolean"]) &&
            imported.Rows[0]["column-2"].GetDecimal() == 12.5m, "CSV produces typed cells without a provider");
        string path = AuthoringDocumentFixtures.WriteTableWorkbook(Path.Combine(directory, "sales.xlsx"));
        var sheets = AuthoringSpreadsheet.Sheets(path, CancellationToken.None);
        var worksheet = AuthoringSpreadsheet.Read(path, 1, CancellationToken.None);
        Require(sheets.SequenceEqual(["Notes", "Sales"]) && worksheet.Rows[0]["column-2"].GetDecimal() == 7.5m &&
            worksheet.Rows[0]["column-3"].GetBoolean(), "Excel preserves the selected sheet and types");
        var combined = AuthoringSpreadsheet.Append(imported, worksheet, [0, 1, 2]);
        Require(combined.Rows.Length == 3 && combined.Rows[2]["column-1"].GetString() == "Desk" &&
            imported.Rows.Length == 2, "Appending Excel data to an existing table keeps the previous rows");
    }

    private static void VerifyDocumentAttachments(string directory)
    {
        string pdf = AuthoringDocumentFixtures.WritePdf(Path.Combine(directory, "report.PDF"));
        string word = AuthoringDocumentFixtures.WriteWord(Path.Combine(directory, "guide.docx"));
        string sheet = AuthoringDocumentFixtures.WriteSpreadsheet(Path.Combine(directory, "data.xlsx"));
        string slides = AuthoringDocumentFixtures.WritePresentation(Path.Combine(directory, "checklist.pptx"));
        string tsv = Path.Combine(directory, "data.tsv");
        File.WriteAllText(tsv, "Pump\t12");
        var draft = new AuthoringDraft();
        foreach (string path in new[] { pdf, word, sheet, slides, tsv })
            draft.Attach(AuthoringAttachment.Read(path));
        var files = draft.BuildContext(shareImages: true, out var images).GetProperty("files");
        string Text(int index) => files[index].GetProperty("Text").GetString()!;
        Require(Text(0).Contains(AuthoringDocumentFixtures.PdfText, StringComparison.Ordinal) &&
            Text(0).Contains("Company\tPremium", StringComparison.Ordinal) &&
            Text(0).Contains("First insurer\t1482.32", StringComparison.Ordinal) &&
            Text(0).Contains(AuthoringDocumentFixtures.PdfLink, StringComparison.Ordinal),
            $"PDF context retains the text, table geometry and annotated destination. Extracted:\n{Text(0)}");
        Require(images.Length == 0 &&
            Text(1).Contains(AuthoringDocumentFixtures.WordText, StringComparison.Ordinal) &&
            Text(1).Contains("Checklist\tready", StringComparison.Ordinal) &&
            Text(2).Contains($"\"{AuthoringDocumentFixtures.SheetText}\",,12", StringComparison.Ordinal) &&
            Text(3).IndexOf(AuthoringDocumentFixtures.SlideText, StringComparison.Ordinal) is >= 0 and < 20 &&
            Text(3).Contains("Second slide", StringComparison.Ordinal) &&
            Text(4) == "Pump\t12", "Office and TSV attachments send extracted text in reading order");

        string empty = AuthoringDocumentFixtures.WritePdf(Path.Combine(directory, "empty.pdf"), includeText: false);
        try
        {
            AuthoringAttachment.Read(word, imagesOnly: true);
            throw new InvalidOperationException("Accepted Word through the image picker");
        }
        catch (InvalidDataException error) when (error.Message == UiText.Format("AuthoringUnsupportedImage", "guide.docx")) { }
        try
        {
            AuthoringAttachment.Read(empty);
            throw new InvalidOperationException("Accepted a PDF without readable text");
        }
        catch (InvalidDataException error) when (error.Message == UiText.Format("AuthoringPdfNoText", "empty.pdf")) { }
    }

    private static async Task VerifyEditorSessionAsync(string directory, Document imported, string html,
        AuthoringAttachment image, PublishedDocument sample)
    {
        var empty = new AuthoringEditorSession(startEmpty: true);
        Require(!empty.HasDocument && !empty.IsDirty, "Opening an empty editor creates no document or example page");
        const string onlyPage = "first";
        empty.Apply(AuthoringDraft.Manifest(new Document(Contract.Format, Contract.Version, "Draft",
            [new(onlyPage, "First page", [new("text", Text: "Text entered by the author")])])));
        try
        {
            empty.RemoveBlock(onlyPage, 0, addPlaceholder: false);
            throw new InvalidOperationException("Removing the last block inserted example content");
        }
        catch (InvalidDataException) { }
        Require(empty.Preview().Definition.Pages.Single().Blocks.Single().Text == "Text entered by the author",
            "An incomplete edit preserves the existing page");

        var editor = new AuthoringEditorSession();
        var firstPage = editor.Document.Pages[0];
        Require(firstPage.Blocks.Single().Text == "", "A new page contains no instructional text");
        editor.UpdateContent("New interactive document", firstPage.Id, "Entry", 0, "Start here");
        string secondId = editor.AddPage();
        int paragraph = editor.AddText(secondId);
        Require(paragraph == 0 && editor.Document.Pages[1].Blocks is [{ Text: "" }],
            "The first insertion replaces the empty page instead of adding sample content");
        editor.UpdateContent(editor.Document.Title, secondId, "Second page", paragraph, "Revised text");
        editor.Attach(image);
        editor.InsertImage(secondId, image);
        editor.Detach(image);
        string path = Path.Combine(directory, "cross-platform.dint");
        editor.Save(path);
        editor.MarkSaved();
        var publication = Package.Open(path);
        Require(publication.Definition.Pages[1].Blocks[paragraph].Text == "Revised text" &&
            publication.Resources.ContainsKey(image.Resource!) && !editor.IsDirty,
            "The shared editor creates, revises and saves documents with referenced attachments offline");
        using (var designer = new AuthoringEditorSession())
        {
            string page = designer.Document.Pages[0].Id;
            int section = designer.InsertTool(page, -1, "section");
            int group = designer.InsertTool(page, section, "group");
            int tableIndex = designer.InsertTool(page, group, "table");
            int selector = designer.InsertTool(page, tableIndex, "selector", before: true);
            Require(section == 0 && group == 1 && tableIndex == 2 && selector == 2 &&
                designer.Document.Pages[0].Blocks is [{ Blocks: [{ Blocks: [{ Type: "selector" }, { Type: "table" }] }] }],
                "The portable designer inserts into visible containers and respects the insertion slot");
            var (designPage, indices) = AuthoringDesigner.IndexPage(designer.Document.Pages[0]);
            Require(indices[designPage.Blocks[0].Blocks![0].Blocks![1]] == 3,
                "The canvas and properties use the same depth-first block indices");
        }
        editor.Open(sample);
        editor.Apply(AuthoringDraft.Manifest(editor.Document with { Title = "Existing document revised" }));
        editor.Save(path, replace: true);
        Require(Package.Open(path).Resources.Count == sample.Resources.Count && editor.Preview().Definition.Title == "Existing document revised",
            "The shared editor opens, previews and revises existing packages without losing their resources");

        editor.Open(html);
        try
        {
            await editor.SendAsync(new EditorProvider(imported with { Pages = [imported.Pages[^1]] }), "Convert", false,
                CancellationToken.None);
            throw new InvalidOperationException("The shared editor accepted a conversion with missing pages");
        }
        catch (InvalidDataException) { }
        Require(editor.Document.Pages.Length == imported.Pages.Length, "The original import survives a lossy AI reply");
        var provider = new EditorProvider(imported with { Title = "Imported guide revised" });
        await editor.SendAsync(provider, "Keep all links and images", false, CancellationToken.None);
        Require(editor.History.Count == 2 && editor.Document.Title == "Imported guide revised",
            "A valid reply updates the draft and keeps the conversation");
        editor.Attach(image);
        var next = new EditorProvider(editor.Document);
        await editor.SendAsync(next, "Continue with the new provider", false, CancellationToken.None);
        Require(editor.History.Count == 4 && editor.Attachments.Single() == image &&
            next.Turn is { History.Count: 0 } && next.Turn.ConversationId != provider.Turn!.ConversationId,
            "Switching retains the visible conversation and attachments without forwarding previous turns");

        editor.NewDocument();
        var pdf = AuthoringAttachment.Read(Path.Combine(directory, "report.PDF"));
        editor.Attach(pdf);
        var references = new Document(Contract.Format, Contract.Version, "References",
        [
            new("references", "References", [new("section", Title: "Sources", Blocks:
            [
                new("link", Title: "Genuine PDF link", Url: AuthoringDocumentFixtures.PdfLink),
                new("link", Title: "Missing attachment", Url: "https://example.com/resources/source.pdf"),
                new("link", Title: "Changes the real destination", Url: AuthoringDocumentFixtures.PdfLink + "#invented"),
                new("link", Title: "User supplied", Url: "https://www.iana.org/about"),
                new("link", Title: "Internal", Page: "details"),
                new("link", Title: "Empty sources page", Page: "fake-sources")
            ])]),
            new("details", "Details", [new("text", Text: "Preserved")]),
            new("fake-sources", "Placeholder sources", [new("link", Title: "Fake", Url: "https://example.net/fake.pdf")])
        ]);
        editor.Attach(image);
        int calls = 0;
        var stages = new List<string>();
        var retrying = new TurnProvider(turn =>
        {
            calls++;
            Require(turn.RequireDocument && turn.RetryDocument == (calls == 2) && turn.Images.Count == 0 &&
                turn.Context.GetProperty("files")[0].GetProperty("Text").GetString()!.Contains(AuthoringDocumentFixtures.PdfText, StringComparison.Ordinal),
                "A PDF conversion requires a draft from the extracted text. Images stay out of an unconfirmed provider.");
            return calls == 1 ? new AuthoringReply("Puedo preparar el documento si quieres.", null) : new("Prepared", references);
        });
        var grounded = await editor.SendAsync(retrying, "¿Puedes crearme un .dint a partir de este PDF? Include https://www.iana.org/about.",
            true, CancellationToken.None, stages.Add);
        Require(calls == 2 && stages.Contains(UiText.Get("AuthoringRetryingDocument")) && editor.Attachments.Contains(image),
            "The editor automatically retries a conversational reply once and keeps the image available in the draft");
        var question = new TurnProvider(turn =>
        {
            Require(!turn.RequireDocument, "A question about the PDF may be answered without creating another draft");
            return new("Question answered.", null);
        });
        Require((await editor.SendAsync(question, "¿Qué datos contiene este PDF?", false, CancellationToken.None)).Document is null,
            "Questions do not require a manifest");
        editor.Save(path, replace: true);
        var savedReferences = Package.Open(path).Definition.AllBlocks().ToArray();
        Require(grounded.Message.Contains(UiText.Get("AuthoringUnsupportedReferences"), StringComparison.Ordinal) &&
            savedReferences.Where(block => block.Type == "link").Select(block => block.Url ?? block.Page)
                .SequenceEqual([AuthoringDocumentFixtures.PdfLink, "https://www.iana.org/about", "details"]) &&
            savedReferences.All(block => block.Type != "text" || block.Text == "Preserved") &&
            Package.Open(path).Definition.Pages.All(page => page.Id != "fake-sources"),
            "AI preserves grounded links and removes ungrounded references, empty pages and links to them");

        var editorData = new Dataset([new("company", "Company", "text"), new("price", "Price", "number")],
            [new() { ["company"] = JsonSerializer.SerializeToElement("First"), ["price"] = JsonSerializer.SerializeToElement(125) }]);
        var editableTable = new Document(Contract.Format, Contract.Version, "Manual changes",
            [new("overview", "Overview", [new("group", Blocks:
            [new("table", Id: "comparison", Title: "Original", Dataset: "quotes"),
             new("link", Title: "Old link", Url: AuthoringDocumentFixtures.PdfLink)])])],
            new() { ["quotes"] = editorData });
        editor.Apply(AuthoringDraft.Manifest(editableTable));
        editor.UpdateContent("Manual changes", "overview", "Overview", 1, "", "Revised", row: 0, cells: ["Updated", "140.50"]);
        editor.RemoveBlock("overview", 2);
        editor.Save(path, replace: true);
        var manual = Package.Open(path).Definition;
        Require(manual.AllBlocks().Single(block => block.Type == "table").Title == "Revised" &&
            manual.Datasets["quotes"].Rows[0]["price"].GetDecimal() == 140.50m &&
            manual.AllBlocks().All(block => block.Type != "link"), "Draft users can edit typed table data and remove a nested link without a provider");
        var layout = new FlowLayout(MinimumWidth: 140, Gap: 16);
        Require(layout.FittingColumns(451, 4) == 2 && layout.FittingColumns(452, 4) == 3 &&
            layout.FittingColumns(230, 4) == 1, "Flow columns respect the available width and both gaps");
        var table = TableLayout.Columns([new Field("company", "Company", "text"), new Field("cost", "Cost", "number")], true);
        var tight = TableLayout.Widths(table, 240);
        var wide = TableLayout.Widths(table, 900);
        Require(tight.SequenceEqual(table.Select(column => column.MinimumWidth)) && Math.Abs(wide.Sum() - 900) < 0.1 &&
            wide[^2] == tight[^2] && wide[^1] == tight[^1], "Table layout preserves column widths on narrow and wide readers");

        using var client = new HttpClient(new Stub(request =>
        {
            Require(request.RequestUri!.AbsoluteUri == "https://ollama.example.test/api/tags", "A remote Ollama address uses HTTPS");
            return Task.FromResult(Json(new { models = new[] { new { name = "installed" } } }));
        }));
        var models = await OllamaAuthoringProvider.ListModelsAsync("https://ollama.example.test", CancellationToken.None, client,
            allowHttpsEndpoint: true);
        Require(models.Single().Id == "installed", "Portable editors can list models on a trusted HTTPS Ollama instance");
        try
        {
            _ = new OllamaAuthoringProvider("http://ollama.example.test", "installed", client, allowHttpsEndpoint: true);
            throw new InvalidOperationException("Accepted a remote cleartext Ollama address");
        }
        catch (InvalidDataException) { }
    }

    private sealed class EditorProvider(Document document) : IAuthoringProvider
    {
        public AuthoringTurn? Turn { get; private set; }
        public Task ConnectAsync(CancellationToken token) => Task.CompletedTask;
        public Task<AuthoringReply> GenerateAsync(AuthoringTurn turn, CancellationToken token)
        {
            Turn = turn;
            return Task.FromResult(new AuthoringReply("Updated", document));
        }
    }

    private sealed class TurnProvider(Func<AuthoringTurn, AuthoringReply> respond, bool supportsImageInput = false) : IAuthoringProvider
    {
        public bool SupportsImageInput => supportsImageInput;
        public Task ConnectAsync(CancellationToken token) => Task.CompletedTask;
        public Task<AuthoringReply> GenerateAsync(AuthoringTurn turn, CancellationToken token) => Task.FromResult(respond(turn));
    }

    private static async Task VerifyProviderSessionAsync(string directory)
    {
        const string key = "test-key-not-a-credential";
        var storage = new EditorKeys();
        string path = Path.Combine(directory, "authoring-provider.json");
        var profiles = new AuthoringProviderProfileStore(path);
        int requests = 0;
        using var client = new HttpClient(new Stub(request =>
        {
            requests++;
            bool valid = request.Headers.Authorization?.Parameter == key;
            return Task.FromResult(valid
                ? Json(new { data = new[] { new { id = "gpt-5.7-mini" } } })
                : new HttpResponseMessage(HttpStatusCode.Unauthorized));
        }));
        var connection = new AuthoringProviderSession(storage, client, profiles);
        var openai = AuthoringProviderSession.Services.Single(option => option.Cloud == CloudAuthoringService.OpenAI);
        var catalog = await connection.ConfigureAsync(openai, "", key, "", connect: false, CancellationToken.None);
        Require(catalog.Count == 1 && storage.Value is null && connection.Provider is null && !File.Exists(path),
            "Refreshing models does not persist the entered key or activate a connection");
        await connection.ConfigureAsync(openai, "", key, "", connect: true, CancellationToken.None);
        Require(connection.Provider is not null && connection.Model == "gpt-5.7-mini" && storage.Value == key,
            "Connecting chooses an available model and stores the key after success");
        try
        {
            await connection.ConfigureAsync(openai, "", "wrong-test-key", "", connect: true, CancellationToken.None);
            throw new InvalidOperationException("Accepted a rejected key");
        }
        catch (HttpRequestException) { }
        Require(storage.Value == key && connection.Provider is not null, "A failed connection preserves the previous key and provider");
        Require(!File.ReadAllText(path).Contains(key, StringComparison.Ordinal), "The profile stores no API key");
        var restarted = new AuthoringProviderSession(storage, client, new AuthoringProviderProfileStore(path));
        Require(restarted.Service == openai && restarted.Model == "gpt-5.7-mini" && restarted.Provider is null,
            "A new session remembers the service and model before connecting");
        int before = requests;
        await restarted.RestoreAsync(CancellationToken.None);
        Require(restarted.Provider is not null && requests == before,
            "Reopening the assistant restores the saved cloud provider and key without a network request");
        await restarted.ForgetAsync(CloudAuthoringService.OpenAI, CancellationToken.None);
        Require(storage.Value is null && restarted.Provider is null && profiles.Load() is null,
            "Forgetting the active key removes its profile so later sessions stay disconnected");
    }

    private sealed class EditorKeys : IAuthoringKeyStore
    {
        public string? Value { get; private set; }
        public Task<string?> ReadAsync(CloudAuthoringService service, CancellationToken token) => Task.FromResult(Value);
        public Task SaveAsync(CloudAuthoringService service, string secret, CancellationToken token)
        {
            Value = secret;
            return Task.CompletedTask;
        }
        public Task DeleteAsync(CloudAuthoringService service, CancellationToken token)
        {
            Value = null;
            return Task.CompletedTask;
        }
    }

    private static async Task VerifyAssistedEditingAsync()
    {
        using var editor = new AuthoringEditorSession();
        string page = editor.Document.Pages[0].Id;
        editor.UpdateContent("Draft", page, "First page", 0, "Manual starting text");
        var proposed = editor.Document with { Title = "AI proposal" };
        var provider = new PendingEditorProvider();
        var turn = editor.SendAsync(provider, "Suggest a title", false, CancellationToken.None, reviewChanges: true);
        var request = await provider.Request.Task;
        Require(request.Context.GetProperty("draft").GetProperty("title").GetString() == "Draft", "The assistant sees the active manual draft");
        editor.UpdateContent("Manual edit during response", page, "First page", 0, "New text");
        provider.Reply.SetResult(new("Title suggestion", proposed));
        await turn;
        Require(editor.Proposal?.Preview().Definition.Title == "AI proposal" && editor.Document.Title == "Manual edit during response",
            "Previewing a proposal leaves the current draft intact");
        try
        {
            editor.ApplyProposal();
            throw new InvalidOperationException("Accepted an outdated proposal");
        }
        catch (InvalidDataException error) when (error.Message == UiText.Get("AuthoringProposalStale")) { }
        editor.DiscardProposal();
        var latest = editor.Document with { Title = "Confirmed suggestion" };
        await editor.SendAsync(new EditorProvider(latest), "Suggest another title", false, CancellationToken.None, reviewChanges: true);
        editor.ApplyProposal();
        Require(editor.Proposal is null && editor.Document.Title == "Confirmed suggestion" && editor.Undo() &&
            editor.Document.Title == "Manual edit during response", "Only applying a current proposal writes to the shared, undoable draft");
    }

    private sealed class PendingEditorProvider : IAuthoringProvider
    {
        public TaskCompletionSource<AuthoringTurn> Request { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<AuthoringReply> Reply { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task ConnectAsync(CancellationToken token) => Task.CompletedTask;
        public Task<AuthoringReply> GenerateAsync(AuthoringTurn turn, CancellationToken token)
        {
            Request.SetResult(turn);
            return Reply.Task.WaitAsync(token);
        }
    }

    private static void VerifyPageIdCollisions(string directory)
    {
        string source = Path.Combine(directory, "collisions.html");
        string[] ids = ["--", "---2", "甲乙", "丙丁", "戊己"];
        string anchors = string.Concat(ids.Select(id => $"<a href='#{id}'>Go</a>"));
        string topics = string.Concat(ids.Select(id => $"<h2 id='{id}'>{id}</h2><p>Topic.</p>"));
        File.WriteAllText(source, $"<meta charset='utf-8'>{anchors}{topics}");
        var draft = new AuthoringDraft();
        draft.Open(source);
        var pages = draft.Definition!.Pages;
        Require(pages.Select(page => page.Id).SequenceEqual(["contenido", "--", "---2", "---3", "---4", "---5"]) &&
            pages.All(page => page.Style?.Background is null), "Colliding IDs skip reserved suffixes and unstyled pages keep their default background");
        Contract.Validate(draft.Definition);
    }

    private static async Task VerifyCompatibleAsync(AuthoringTurn turn, string reply)
    {
        const string custom = "https://api.example.org/team/v1";
        const string qwen = "https://workspace.ap-southeast-1.maas.aliyuncs.com/compatible-mode/v1";
        var endpoints = new Dictionary<CloudAuthoringService, string>
        {
            [CloudAuthoringService.OpenRouter] = "https://openrouter.ai/api/v1",
            [CloudAuthoringService.DeepSeek] = "https://api.deepseek.com",
            [CloudAuthoringService.Mistral] = "https://api.mistral.ai/v1",
            [CloudAuthoringService.Qwen] = qwen,
            [CloudAuthoringService.Kimi] = "https://api.moonshot.ai/v1",
            [CloudAuthoringService.Groq] = "https://api.groq.com/openai/v1",
            [CloudAuthoringService.Xai] = "https://api.x.ai/v1",
            [CloudAuthoringService.OpenCode] = "https://opencode.ai/inference/openai/v1",
            [CloudAuthoringService.LMStudio] = "http://127.0.0.1:1234/v1",
            [CloudAuthoringService.CompatibleChat] = custom,
            [CloudAuthoringService.CompatibleResponses] = custom
        };
        var options = AuthoringProviderSession.Services;
        Require(options.Count == endpoints.Count + 4 && options.Select(o => o.Cloud).Distinct().Count() == options.Count &&
            options.Count == Enum.GetValues<CloudAuthoringService>().Length + 1, "Every service has one selectable profile");
        foreach (var (service, url) in endpoints)
        {
            var option = AuthoringServiceOption.For(service);
            bool responses = service is CloudAuthoringService.Xai or CloudAuthoringService.CompatibleResponses;
            string key = service == CloudAuthoringService.LMStudio ? "" : "test-token";
            int generations = 0;
            using var client = new HttpClient(new Stub(async request =>
            {
                Require(request.Headers.Authorization?.Parameter == (key.Length == 0 ? null : key), "Expected bearer or no authentication");
                if (request.Method == HttpMethod.Get)
                {
                    Require(request.RequestUri!.AbsoluteUri == (service == CloudAuthoringService.OpenCode
                        ? "https://opencode.ai/inference/v1/models" : url + "/models"), "Model listing route");
                    return Json(new { data = new object[] {
                        new { id = "embedding-v1" }, new { id = "inactive", active = false },
                        new { id = "paint", architecture = new { output_modalities = new[] { "image" } } },
                        new { id = "classifier", capabilities = new { completion_chat = false } },
                        new { id = "vendor/vision", architecture = new { input_modalities = new[] { "text", "image" } },
                            supported_parameters = new[] { "response_format" }, context_length = 8192,
                            top_provider = new { max_completion_tokens = 2048 } },
                        new { id = "local:7b" }, new { id = "local:7b" }
                    } });
                }
                generations++;
                Require(request.RequestUri!.AbsoluteUri == url + (responses ? "/responses" : "/chat/completions"), "Generation route");
                using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
                var root = body.RootElement;
                bool vision = root.GetProperty("model").ValueEquals("vendor/vision");
                var messages = root.GetProperty(responses ? "input" : "messages");
                Require(messages.GetRawText().Contains("Bienvenido") &&
                    messages.GetRawText().Contains("data:image/") == vision, "Only approved media accompanies the history");
                Require(root.TryGetProperty(responses ? "text" : "response_format", out _) == vision, "Respect advertised JSON support");
                if (vision)
                    Require(root.GetProperty(responses ? "max_output_tokens" : service == CloudAuthoringService.Groq ?
                        "max_completion_tokens" : "max_tokens").GetInt32() == 2048, "Respect output limit");
                if (responses) return Json(new { status = generations == 3 ? "incomplete" : "completed",
                    output = new[] { new { type = "message", content = new[] { new { type = "output_text", text = reply } } } } });
                return Json(new { choices = new[] { new { finish_reason = generations == 3 ? "length" : "stop",
                    message = new { content = reply } } } });
            }));
            var provider = new CloudAuthoringProvider(service, key, client: client, endpoint: option.EditableEndpoint ? url : custom);
            var models = await provider.ListModelsAsync(default);
            Require(models.Count == 2 && models[0] is { SupportsImageInput: true, ContextLimit: 8192, OutputTokenLimit: 2048 } &&
                !models[1].SupportsImageInput, "Filter non-authoring models and read metadata");
            var vision = provider.WithModel(models[0].Id);
            await vision.ConnectAsync(default);
            Require((await vision.GenerateAsync(turn, default)).Document?.Title == "Manual convertido", "Valid compatible draft");
            var plain = provider.WithModel(models[1].Id);
            try { await plain.GenerateAsync(turn, default); throw new Exception("Unapproved image upload"); }
            catch (InvalidDataException e) when (e.Message == UiText.Get("AuthoringImagesLocalOnly")) { }
            await plain.GenerateAsync(turn with { Images = [] }, default);
            try { await vision.GenerateAsync(turn, default); throw new Exception("Accepted truncated response"); }
            catch (InvalidDataException e) when (e.Message == UiText.Get("AuthoringIncompleteResponse")) { }
            Require(generations == 3, "No hidden generation or automatic retry");
        }
        foreach (string value in new[] { "", "http://public.example/v1", "https://user:pass@example.org",
                     "https://example.org/v1?token=key", "https://example.org/#path", "file:///test" })
        {
            try { _ = new CloudAuthoringProvider(CloudAuthoringService.CompatibleChat, "", endpoint: value);
                throw new Exception("Accepted invalid base URL"); }
            catch (InvalidDataException) { }
        }
        var keys = new EditorKeys();
        await keys.SaveAsync(CloudAuthoringService.OpenAI, "original", default);
        using var loopback = new HttpClient(new Stub(request =>
        {
            Require(request.Headers.Authorization?.Parameter == (request.RequestUri!.Port == 1235 ? "temporary" : null),
                "A custom URL never receives a previously stored key");
            return Task.FromResult(Json(new { data = new[] { new { id = "local" } } }));
        }));
        var session = new AuthoringProviderSession(keys, loopback);
        var compatible = AuthoringServiceOption.For(CloudAuthoringService.CompatibleChat);
        await session.ConfigureAsync(compatible, "http://127.0.0.1:1235/v1", "temporary", "local", true, default);
        await session.ConfigureAsync(compatible, "http://localhost:1236/v1/", "", "local", true, default);
        Require(keys.Value == "original", "Custom connections never overwrite account keys");
    }

    private static async Task VerifyCloudAsync(AuthoringTurn turn, string reply)
    {
        const string key = "fixture-not-a-real-key";
        await VerifyCompatibleAsync(turn, reply);
        foreach (var service in new[] { CloudAuthoringService.OpenAI, CloudAuthoringService.Anthropic, CloudAuthoringService.Gemini })
        {
            var (host, generationPath, expected) = service switch
            {
                CloudAuthoringService.OpenAI => ("api.openai.com", "/v1/responses", "gpt-5.4-mini"),
                CloudAuthoringService.Anthropic => ("api.anthropic.com", "/v1/messages", "claude-sonnet-5"),
                _ => ("generativelanguage.googleapis.com", "/v1beta/models/gemini-2.5-flash:generateContent", "gemini-2.5-flash")
            };
            int catalogRequests = 0;
            int generations = 0;
            bool reject = false;
            using var client = new HttpClient(new Stub(async request =>
            {
                var uri = request.RequestUri!;
                Require(uri.Scheme == "https" && uri.Host == host && !uri.Query.Contains(key, StringComparison.Ordinal),
                    "Cloud requests send credentials only to the configured HTTPS host");
                if (service == CloudAuthoringService.Gemini)
                    Require(request.Headers.GetValues("x-goog-api-key").Single() == key, "Gemini uses the API key header");
                else Require(request.Headers.Authorization?.Parameter == key, "Cloud authenticates with the bearer header");
                if (request.Method == HttpMethod.Get)
                {
                    Require(request.Content is null && uri.AbsolutePath.EndsWith("/models", StringComparison.Ordinal),
                        "Connecting reads the catalogue without sending draft data");
                    catalogRequests++;
                    if (reject)
                    {
                        var denied = Json(new { error = new { message = key } });
                        denied.StatusCode = HttpStatusCode.Unauthorized;
                        return denied;
                    }
                    return service switch
                    {
                        CloudAuthoringService.OpenAI => Json(new { data = new[] { new { id = "gpt-image-2" },
                            new { id = "gpt-5.7-mini-preview" }, new { id = expected }, new { id = "gpt-5.7-pro" } } }),
                        CloudAuthoringService.Anthropic when catalogRequests == 1 => Json(new { data = new[] { new { id = "claude-opus-5" } },
                            has_more = true, last_id = "after/id" }),
                        CloudAuthoringService.Anthropic when uri.Query.Contains("after_id=after%2Fid", StringComparison.Ordinal) =>
                            Json(new { data = new[] { new { id = expected, capabilities = new { image_input = new { supported = true } } } }, has_more = false }),
                        CloudAuthoringService.Gemini when catalogRequests == 1 => Json(new { models = new[]
                            { new { name = "models/gemini-embedding", supportedGenerationMethods = new[] { "embedContent" } } }, nextPageToken = "page+2" }),
                        CloudAuthoringService.Gemini when uri.Query.Contains("pageToken=page%2B2", StringComparison.Ordinal) => Json(new { models = new[]
                            { new { name = "models/" + expected, supportedGenerationMethods = new[] { "generateContent" } } } }),
                        _ => throw new InvalidOperationException("Expected the encoded pagination cursor")
                    };
                }

                generations++;
                Require(uri.AbsolutePath == generationPath, "The chosen provider's generation route is used");
                using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
                string payload = JsonSerializer.Serialize(body.RootElement, new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
                Require(!payload.Contains("requireDocument", StringComparison.OrdinalIgnoreCase) &&
                    !payload.Contains("retryDocument", StringComparison.OrdinalIgnoreCase),
                    "Provider requests do not expose internal recovery flags as permissions");
                Require(payload.Contains("Dinter documents", StringComparison.Ordinal) && payload.Contains("Bienvenido", StringComparison.Ordinal) &&
                    payload.Contains(Convert.ToBase64String(turn.Images[0].Image!), StringComparison.Ordinal) && !payload.Contains(key, StringComparison.Ordinal),
                    "Generation forwards the skill, history and approved image without including the API key in context");
                if (service != CloudAuthoringService.Gemini)
                    Require(body.RootElement.GetProperty("model").ValueEquals(expected), "Generation uses the recommended model");
                return service switch
                {
                    CloudAuthoringService.OpenAI => Json(new { status = "completed", output = new[] {
                        new { type = "message", content = new[] { new { type = "output_text", text = reply } } } } }),
                    CloudAuthoringService.Anthropic => Json(new { stop_reason = "end_turn", content = new[] { new { type = "text", text = reply } } }),
                    _ => Json(new { candidates = new[] { new { finishReason = "STOP", content = new { parts = new[] {
                        new { thought = true, text = "Ignore this reasoning trace" }, new { thought = false, text = reply } } } } } })
                };
            }));
            var connector = new CloudAuthoringProvider(service, key, client: client);
            var models = await connector.ListModelsAsync(CancellationToken.None);
            Require(models[0].Id == expected, "Automatic selection prefers a stable suitable model from the account catalogue");
            var selected = connector.WithModel(models[0].Id);
            await selected.ConnectAsync(CancellationToken.None);
            Require(selected.SupportsImageInput, "Explicitly confirmed models authorize the image-input option");
            if (service != CloudAuthoringService.Gemini)
            {
                var other = connector.WithModel(models.First(candidate => !candidate.SupportsImageInput).Id);
                Require(!other.SupportsImageInput, "Unconfirmed models do not expose image input");
                try
                {
                    await other.GenerateAsync(turn, CancellationToken.None);
                    throw new InvalidOperationException("The image crossed the transport guard");
                }
                catch (InvalidDataException error) when (error.Message == UiText.Get("AuthoringImagesLocalOnly")) { }
            }
            Require(generations == 0 && catalogRequests == (service == CloudAuthoringService.OpenAI ? 1 : 2),
                "Selecting a model reuses the loaded catalogue and does not generate content");
            Require((await selected.GenerateAsync(turn, CancellationToken.None)).Document?.Title == "Manual convertido",
                "The editor can validate each provider's draft");
            reject = true;
            try
            {
                await connector.ListModelsAsync(CancellationToken.None);
                throw new InvalidOperationException("An invalid key was accepted");
            }
            catch (HttpRequestException error)
            {
                Require(error.StatusCode == HttpStatusCode.Unauthorized && !error.Message.Contains(key, StringComparison.Ordinal),
                    "Cloud errors do not echo secrets in the editor");
            }
        }
    }

    private static async Task VerifyDraftReplyRecoveryAsync(AuthoringTurn turn, string draft)
    {
        foreach (string request in new[]
        {
            "Generate a document from this PDF", "Please create a .dinter", "Convert this PDF to a .dint",
            "Convierte Relato.docx en un .dint de siete páginas.",
            "Respeta el guion. Entrégame el archivo .dint terminado y validado.",
            "Turn my screenplay into a .dint with the attached audio.",
            "¿Puedes crearme un .dint a partir de este PDF?", "Convierte este PDF en un borrador",
            "Convierte este informe en un .dint", "Quiero un .dint con estos datos",
            "I need a .dint with this text and audio", "Genérame un .dint", "Prepárame un .dint", "Crea un . dint con este texto"
        }) Require(AuthoringGeneration.WantsDocument(request), $"Expected a draft for {request}");

        foreach (string request in new[]
        {
            "Generate five questions about the .dint format.", "Genera cinco preguntas sobre el formato .dint.",
            "Describe el informe. Crea una lista de problemas del archivo .dint.",
            "Generate five questions about this PDF", "Create a list of concerns about this report",
            "¿Cómo puedo crear un .dint?", "How do I create a .dint?",
            "Generate an outline for a report from this PDF", "Genera cinco preguntas sobre este PDF",
            "¿Puedes preparar un resumen de este documento?", "Necesito saber qué es un .dint", "I want to learn about .dint files"
        }) Require(!AuthoringGeneration.WantsDocument(request), $"Expected a conversational answer for {request}");

        foreach (string first in new[] { "Puedo preparar el documento si quieres.", "{\"message\":\"Puedo prepararlo.\"}" })
        {
            int calls = 0;
            using var client = new HttpClient(new Stub(async request =>
            {
                calls++;
                using var payload = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
                using var input = JsonDocument.Parse(payload.RootElement.GetProperty("messages").EnumerateArray().Last()
                    .GetProperty("content")[0].GetProperty("text").GetString()!);
                Require(!input.RootElement.TryGetProperty("requireDocument", out _) &&
                    !input.RootElement.TryGetProperty("retryDocument", out _) &&
                    payload.RootElement.GetProperty("system").GetString()!.Contains("La respuesta anterior quedó sin manifiesto", StringComparison.Ordinal) == (calls == 2),
                    "Retry guidance stays in the system instructions and never exposes a false permission");
                return AnthropicReply(calls == 1 ? first : draft);
            }));
            var provider = new CloudAuthoringProvider(CloudAuthoringService.Anthropic, "fixture", "test", client);
            var result = await AuthoringGeneration.GenerateAsync(provider, turn with { RequireDocument = true }, CancellationToken.None);
            Require(calls == 2 && result.Document?.Title == "Manual convertido", "Completed text-only responses reach the draft retry");
        }

        foreach (bool partial in new[] { false, true })
        {
            using var editor = new AuthoringEditorSession();
            if (partial) editor.Attach(new AuthoringAttachment("notes.txt", "Notes", null, null, null));
            int calls = 0;
            var provider = new TurnProvider(t =>
            {
                calls++;
                if (calls <= 2) return new("Adjunta los archivos del guion.", null);
                Require(t.RequireDocument && t.History.Count == 2 && t.Context.GetProperty("files").GetArrayLength() == (partial ? 2 : 1),
                    "The attachment handoff resumes the previous creation request");
                return calls == 3 ? new("Ya tengo el archivo.", null) :
                    new("Preparado", new Document(Contract.Format, 3, "Relato", [new("inicio", "Inicio", [new("text", Text: "Relato")])]));
            });
            await editor.SendAsync(provider, "Convierte Relato.docx en un .dint de siete páginas.",
                false, CancellationToken.None);
            Require(editor.Proposal is null && editor.History.Count == 2, "Missing sources keep the original request in the conversation");
            editor.Attach(new AuthoringAttachment("guion.txt", "Relato", null, null, null));
            await editor.SendAsync(provider, "aquí las tienes", false, CancellationToken.None, reviewChanges: true);
            Require(calls == 4 && editor.Proposal != null, "The handoff produces a proposal for review");
        }

        int localCalls = 0;
        using (var client = new HttpClient(new Stub(async request =>
        {
            localCalls++;
            using var payload = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            var choices = payload.RootElement.GetProperty("format").GetProperty("properties")
                .GetProperty("manifest").GetProperty("anyOf").EnumerateArray().ToArray();
            Require(choices.Any(item => item.GetProperty("type").GetString() == "null") &&
                choices.Any(item => item.TryGetProperty("properties", out var fields) &&
                    fields.GetProperty("version").GetProperty("const").GetInt32() == 3),
                "A local model can request a missing source or return a v3 document");
            return Json(new { message = new { content = """{"message":"Adjunta datos.csv","manifest":null}""" } });
        })))
        {
            var provider = new OllamaAuthoringProvider("http://127.0.0.1:11434", "test-model", client);
            var context = JsonSerializer.SerializeToElement(new { draft = (object?)null, source = (object?)null,
                files = Array.Empty<object>(), resources = Array.Empty<object>() });
            var reply = await AuthoringGeneration.GenerateAsync(provider, turn with
                { Message = "Convierte datos.csv en un .dint", Context = context, RequireDocument = true }, CancellationToken.None);
            Require(localCalls == 2 && reply.Document == null && reply.Message.Contains("datos.csv"),
                "A local missing-source clarification survives recovery");
        }

        int questions = 0;
        using (var client = new HttpClient(new Stub(_ =>
        {
            questions++;
            return Task.FromResult(AnthropicReply("Here are five questions."));
        })))
        {
            const string question = "Generate five questions about this PDF";
            var provider = new CloudAuthoringProvider(CloudAuthoringService.Anthropic, "fixture", "test", client);
            var result = await AuthoringGeneration.GenerateAsync(provider,
                turn with { Message = question, RequireDocument = AuthoringGeneration.WantsDocument(question) }, CancellationToken.None);
            Require(questions == 1 && result.Document is null && result.Message == "Here are five questions.",
                "A request for questions receives its conversational response on the first attempt");
        }

        foreach (string invalid in new[] { "{\"message\":", "{\"message\":\"Here it is\",\"manifest\":{\"format\":\"wrong\"}}" })
        {
            int calls = 0;
            using var client = new HttpClient(new Stub(_ =>
            {
                calls++;
                return Task.FromResult(AnthropicReply(invalid));
            }));
            var provider = new CloudAuthoringProvider(CloudAuthoringService.Anthropic, "fixture", "test", client);
            try
            {
                await AuthoringGeneration.GenerateAsync(provider, turn with { RequireDocument = true }, CancellationToken.None);
                throw new InvalidOperationException("Accepted an invalid structured response");
            }
            catch (InvalidDataException error) when (error.Message != UiText.Get("AuthoringDocumentMissing")) { }
            Require(calls == 1, "Invalid JSON and invalid manifests stay distinct from missing drafts");
        }

        int transportCalls = 0;
        using (var client = new HttpClient(new Stub(_ =>
        {
            transportCalls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway));
        })))
        {
            var provider = new CloudAuthoringProvider(CloudAuthoringService.Anthropic, "fixture", "test", client);
            try
            {
                await AuthoringGeneration.GenerateAsync(provider, turn with { RequireDocument = true }, CancellationToken.None);
                throw new InvalidOperationException("Accepted a transport failure");
            }
            catch (HttpRequestException error) when (error.StatusCode == HttpStatusCode.BadGateway) { }
            Require(transportCalls == 1, "A transport failure does not retry draft generation");
        }

        static HttpResponseMessage AnthropicReply(string answer) =>
            Json(new { stop_reason = "end_turn", content = new[] { new { type = "text", text = answer } } });
    }

    private static HttpResponseMessage Json(object value) => new(HttpStatusCode.OK)
        { Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json") };

    private static void Require(bool expected, string message)
    {
        if (!expected) throw new InvalidOperationException(message);
    }

    private sealed class Stub(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request);
    }
}
