using System.Text;
using System.Text.Json;
using Documentos;

internal static class PresentationChecks
{
    internal static void Run()
    {
        var old = Package.Open("Examples/ladera/Ladera-Solar.dint");
        Require(old.Definition.Version == 1, "The original package opens as v1");
        var upgraded = DocumentPresentation.Upgrade(old.Definition);
        Require(upgraded.Version == 2 && Contract.Validate(upgraded).SetEquals(old.Resources.Keys) &&
            DocumentPresentation.ToVersion1(upgraded).Version == 1, "A compatible upgraded document exports losslessly");

        string directory = Directory.CreateTempSubdirectory("dinter-presentation-tests-").FullName;
        try
        {
            foreach (var name in new[] { "Manual-Puesta-en-Marcha", "Dossier-Ribera", "Informe-Energia" })
            {
                var packaged = Package.Open($"Examples/presentacion/{name}.dint");
                Require(packaged.Definition.Version == 2, $"Reopen {name}");
                Reject(() => DocumentPresentation.ToVersion1(packaged.Definition), "theme");
            }
            foreach (var name in new[] { "Examples/Prueba-Dinter.html", "Examples/authoring/guia.html" })
            {
                var imported = new AuthoringDraft();
                imported.Open(name);
                string path = Path.Combine(directory, Path.GetFileNameWithoutExtension(name) + ".dint");
                imported.Save(path);
                Require(Package.Open(path).Definition.Pages.Length > 0, $"Open and convert {name}");
            }

            var report = Package.Open("Examples/presentacion/Informe-Energia.dint");
            VerifyCharts(report.Definition);
            VerifyEditing(directory);
            VerifyAssetHistory(old);
            VerifyLargeTextEdit();
            VerifyInlineCorrection();
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
        Console.WriteLine("OK: v1/v2, rich text, chart geometry and editor recovery.");
    }

    private static void VerifyCharts(Document report)
    {
        var chart = report.AllBlocks().First(block => block.Id == "desviacion");
        var display = DocumentPresentation.Chart(report, chart);
        Require(display.Zero is > 0 and < 1 && display.Points.Count == 4, "Mixed chart has an interior zero axis");
        var points = display.Points;
        Require(points[0].Start == display.Zero && points[0].End == 1 && points[0].Value.Contains("MWh") &&
            points[1].Start == 0 && points[1].End == display.Zero &&
            points[2].Sign == 0 && points[2].Value != points[3].Value && points[3].Value == "—",
            "Positive, negative, zero and missing values stay distinct and keep their units");
        var empty = DocumentPresentation.Chart(report, report.AllBlocks().Single(block => block.Id == "pendientes"));
        Require(empty.Points.Count == 0 && empty.Zero == 0.5, "An empty chart keeps a defined scale");
        var limited = DocumentPresentation.Chart(report, chart with { Chart = chart.Chart! with { Limit = 1 } });
        Require(limited.Points.Count == 1 && limited.HiddenRows == 3 && limited.Zero == 0, "Limits count omitted rows");
        var negative = report with { Data = new(report.Datasets, StringComparer.Ordinal) };
        negative.Data![chart.Dataset!] = report.Datasets[chart.Dataset!] with
        {
            Rows = [new() { ["diferencia"] = JsonSerializer.SerializeToElement(-3) }]
        };
        var one = DocumentPresentation.Chart(negative, chart);
        Require(one.Zero == 1 && one.Points.Single() is { Start: 0, End: 1, Sign: -1 }, "Negative-only scale");
        var zero = report with { Data = new(negative.Datasets, StringComparer.Ordinal) };
        zero.Data![chart.Dataset!] = negative.Datasets[chart.Dataset!] with
        {
            Rows = [new() { ["diferencia"] = JsonSerializer.SerializeToElement(0) }]
        };
        Require(DocumentPresentation.Chart(zero, chart).Points.Single() is { Start: 0.5, End: 0.5, Sign: 0 }, "Zero-only scale");
        Reject(() => Contract.Validate(AuthoringPresentation.Replace(report, "balance", 2,
            block => block with { Chart = block.Chart! with { Value = "sector" } })), "medida numérica");
        Reject(() => Contract.Validate(report with { Version = 1 }), "chart");
        Reject(() => Contract.Deserialize(Encoding.UTF8.GetBytes("""{"format":"interactive-document","version":4}""")), "incompatible");
    }

    private static void VerifyEditing(string directory)
    {
        string drafts = Path.Combine(directory, "drafts");
        using var editor = new AuthoringEditorSession(recoveryDirectory: drafts);
        Require(!editor.Undo() && !editor.Redo() && !editor.IsDirty, "Empty history reports no change");
        string id = editor.Document.Pages[0].Id;
        const string text = "Inicio\n\ne\u0301👩‍🔬 fin";
        editor.UpdateContent("Mi documento", id, "Capítulo", 0, text);
        editor.Edit(DocumentPresentation.ToVersion1);
        editor.Edit(doc => AuthoringPresentation.Format(doc, id, 0, 0, 6, "bold"));
        Require(editor.Document.Version == 1, "Bold keeps v1");
        foreach (string command in new[] { "italic", "code", "highlight", "link" })
        {
            var formattedV1 = AuthoringPresentation.Format(editor.Document, id, 0, 0, 6, command);
            Require(formattedV1.Version == 1, $"{command} without a destination keeps v1");
            Contract.Validate(formattedV1);
        }
        editor.Edit(doc => AuthoringPresentation.Format(doc, id, 0, 9, 12, "link", id));
        Require(editor.Document.Version == 2, "An inline destination upgrades to v2");
        Block formatted = editor.Document.Pages[0].Blocks[0];
        Require(formatted.Spans is [ { Text: "Inicio", Bold: true }, { Text: "\n\n" },
            { Text: "e\u0301👩‍🔬", Page: not null }, { Text: " fin" } ], "Formatting expands to grapheme boundaries");
        editor.UpdateContent("Mi documento", id, "Capítulo", 0, text.Replace(" fin", " final\r\n"));
        var revised = editor.Document;
        Require(revised.Pages[0].Blocks[0].Spans![0].Bold == true &&
            revised.Pages[0].Blocks[0].Spans!.Any(span => span.Page == id && span.Text == "e\u0301👩‍🔬") &&
            revised.Pages[0].Blocks[0].Text!.EndsWith(" final\n", StringComparison.Ordinal), "Text edits keep surrounding styles and normalise newlines");
        Require(editor.Undo() && editor.Document.Pages[0].Blocks[0] == formatted, "Undo restores rich text");
        Require(editor.Redo() && editor.Document == revised, "Redo restores the full document");
        Reject(() => editor.Edit(doc => AuthoringPresentation.Format(doc, id, 0, 0, 6, "link", "file:///test")), "HTTP");
        Require(editor.Document == revised, "Rejected formatting is atomic");
        editor.UpdateContent("Mi documento", id, "Capítulo", 0, "");
        Require(editor.Document.Pages[0].Blocks[0].Text == "", "Blank paragraph is preserved");
        Reject(() => DocumentPresentation.ToVersion1(editor.Document), "texto vacío");
        editor.Undo();
        editor.Edit(doc => AuthoringPresentation.AddDataBlock(doc, id, -1, chart: true));
        editor.Edit(doc => AuthoringPresentation.GroupWithNext(doc, id, 0));
        var dataset = editor.Document.Datasets.Keys.Single();
        editor.Edit(doc => AuthoringPresentation.ChangeRow(doc, dataset, 0, add: true));
        editor.Edit(doc => AuthoringTable.Edit(doc, dataset, 0, ["Dato: α", "-12.75"]));
        Require(!editor.CanRedo, "A new edit clears the redo branch");
        using var recovered = new AuthoringEditorSession(recoveryDirectory: drafts);
        Require(!recovered.RecoverLatest(), "Another open editor cannot recover a live checkpoint");
        editor.Dispose();
        Require(recovered.RecoverLatest() && recovered.IsDirty &&
            recovered.Document.Datasets[dataset].Rows[0]["value"].GetDecimal() == -12.75m, "Recover a fully typed checkpoint");
        Require(!editor.RecoverLatest(), "A disposed editor cannot take another session's checkpoint");
        using var observer = new AuthoringEditorSession(recoveryDirectory: drafts);
        Require(!observer.RecoverLatest(), "The recovering editor owns the checkpoint until its session ends");
        string save = Path.Combine(directory, "reopened.dint");
        recovered.Save(save);
        recovered.MarkSaved();
        Require(Package.Open(save).Definition.Pages[0].Blocks.Single().Blocks!.Last().Type == "chart",
            "Reopen after composition and chart editing");
        Require(!observer.RecoverLatest(),
            "An exported checkpoint is retired");
    }

    private static void VerifyAssetHistory(PublishedDocument sample)
    {
        var image = sample.Resources.First(resource => resource.Key.EndsWith(".png", StringComparison.Ordinal));
        var attachment = new AuthoringAttachment("test.png", null, image.Key, "image/png", image.Value);
        var plain = new Document(Contract.Format, 1, "Draft", [new Page("page", "Page", [new("text", Text: "Text")])]);
        var illustrated = plain with { Pages = [plain.Pages[0] with
        {
            Blocks = [..plain.Pages[0].Blocks, new("image", Resource: image.Key, Text: "Illustration")]
        }] };
        using var editor = new AuthoringDraft();
        editor.Apply(plain);
        editor.Attach(attachment);
        editor.Apply(illustrated);
        editor.Apply(plain);
        editor.Detach(attachment);
        Require(editor.Undo() && editor.AssetsFor(editor.Definition!).ContainsKey(image.Key), "Undo retains image bytes");
        Require(editor.Redo(), "Return to the text-only draft");
        for (int index = 0; index < 41; index++) editor.Apply(plain with { Title = $"Draft {index}" });
        Reject(() => editor.AssetsFor(illustrated), image.Key);

        editor.Attach(attachment);
        editor.Apply(illustrated);
        Require(editor.Undo(), "Image moves to redo history");
        editor.Detach(attachment);
        Require(editor.AssetsFor(illustrated).ContainsKey(image.Key), "Redo retains image bytes");
        editor.Apply(plain with { Title = "New branch" });
        Reject(() => editor.AssetsFor(illustrated), image.Key);
    }

    private static void VerifyInlineCorrection()
    {
        var block = new Block("text", Text: "La estacón cierra", Spans:
            [new("La "), new("estacón", Bold: true, Note: "Andén 3"), new(" cierra")]);
        var corrected = RichTextEditing.Replace(block, "La estación cierra");
        Require(corrected.Spans is [_, { Text: "estación", Bold: true, Note: "Andén 3" }, _],
            "Correcting a typo within a note keeps its text and formatting together");
        var revised = RichTextEditing.Replace(corrected, "La estaci👩‍🔬n cierra");
        Require(revised.Spans is [_, { Text: "estaci👩‍🔬n", Bold: true, Note: "Andén 3" }, _],
            "Replacement inside a formatted run preserves graphemes and the note");
        var edge = RichTextEditing.Replace(corrected, "La estación! cierra");
        Require(edge.Spans is [_, { Text: "estación", Note: "Andén 3" }, { Text: "! cierra", Note: null }],
            "Typing after a note does not extend its interactive target");
        const string url = "https://example.org";
        foreach (var repeated in new[] { "a", "ab", "👩‍🔬" })
        {
            var linked = new TextSpan(repeated + "b", Url: url);
            var pair = new Block("text", Spans: [new(repeated), linked]);
            var inserted = RichTextEditing.Replace(pair, repeated + repeated + linked.Text);
            Require(inserted.Spans is [var plain, var target] &&
                plain == new TextSpan(repeated + repeated) && target == linked,
                "Ambiguous repeated text at the beginning of a link stays outside it");
        }
        var internalRepeat = RichTextEditing.Replace(new Block("text", Spans: [new("baa!", Url: url)]), "baaa!");
        Require(internalRepeat.Spans is [{ Text: "baaa!", Url: url }],
            "Equivalent positions strictly inside one link retain the link");
        var replaced = RichTextEditing.Replace(corrected, "La sala cierra");
        Require(replaced.Spans is [_, { Text: "sala", Bold: true, Note: null }, _],
            "Replacing the entire label keeps formatting without inheriting an unrelated note");
    }

    private static void VerifyLargeTextEdit()
    {
        const int length = 80_000;
        var block = new Block("text", Text: new string('a', length),
            Spans: Enumerable.Repeat(new TextSpan("a", Bold: true), length).ToArray());
        long before = GC.GetAllocatedBytesForCurrentThread();
        var revised = RichTextEditing.Replace(block, block.Text + "!");
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated < 128 * 1024 * 1024 && revised.Spans is [{ Bold: true } first, { Text: "!" }] &&
            first.Text.Length == length, "Large runs compact with bounded allocation and preserve formatting");
    }

    private static void Reject(Action operation, string message)
    {
        try { operation(); }
        catch (InvalidDataException error) when (error.Message.Contains(message, StringComparison.Ordinal)) { return; }
        throw new InvalidOperationException("Expected validation mentioning " + message);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
