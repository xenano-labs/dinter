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
        Reject(() => Contract.Deserialize(Encoding.UTF8.GetBytes("""{"format":"interactive-document","version":3}""")), "incompatible");
    }

    private static void VerifyEditing(string directory)
    {
        var editor = new AuthoringEditorSession(recoveryDirectory: Path.Combine(directory, "drafts"));
        string id = editor.Document.Pages[0].Id;
        const string text = "Inicio\n\ne\u0301👩‍🔬 fin";
        editor.UpdateContent("Mi documento", id, "Capítulo", 0, text);
        editor.Edit(doc => AuthoringPresentation.Format(doc, id, 0, 0, 6, "bold"));
        editor.Edit(doc => AuthoringPresentation.Format(doc, id, 0, 9, 12, "link", id));
        Block formatted = editor.Document.Pages[0].Blocks[0];
        Require(formatted.Spans is [ { Text: "Inicio", Bold: true }, { Text: "\n\n" },
            { Text: "e\u0301👩‍🔬", Page: not null }, { Text: " fin" } ], "Formatting expands to grapheme boundaries");
        editor.UpdateContent("Mi documento", id, "Capítulo", 0, text.Replace(" fin", " final\r\n"));
        var revised = editor.Document;
        Require(revised.Pages[0].Blocks[0].Spans![0].Bold == true &&
            revised.Pages[0].Blocks[0].Spans!.Any(span => span.Page == id && span.Text == "e\u0301👩‍🔬") &&
            revised.Pages[0].Blocks[0].Text!.EndsWith(" final\n", StringComparison.Ordinal), "Text edits keep surrounding styles and normalise newlines");
        editor.Undo();
        Require(editor.Document.Pages[0].Blocks[0] == formatted, "Undo restores rich text");
        editor.Redo();
        Require(editor.Document == revised, "Redo restores the full document");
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
        var recovered = new AuthoringEditorSession(recoveryDirectory: Path.Combine(directory, "drafts"));
        Require(recovered.RecoverLatest() && recovered.IsDirty &&
            recovered.Document.Datasets[dataset].Rows[0]["value"].GetDecimal() == -12.75m, "Recover a fully typed checkpoint");
        string save = Path.Combine(directory, "reopened.dint");
        recovered.Save(save);
        recovered.MarkSaved();
        Require(Package.Open(save).Definition.Pages[0].Blocks.Single().Blocks!.Last().Type == "chart",
            "Reopen after composition and chart editing");
        Require(!new AuthoringEditorSession(recoveryDirectory: Path.Combine(directory, "drafts")).RecoverLatest(),
            "An exported checkpoint is retired");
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
