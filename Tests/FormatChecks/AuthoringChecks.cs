using System.Net;
using System.Text;
using System.Text.Json;
using Documentos;

internal static class AuthoringChecks
{
    public static async Task RunAsync(PublishedDocument sample)
    {
        var providers = typeof(IAuthoringProvider).Assembly.GetExportedTypes()
            .Where(type => !type.IsInterface && typeof(IAuthoringProvider).IsAssignableFrom(type));
        Require(providers.SequenceEqual([typeof(OllamaAuthoringProvider)]), "The distribution includes only its advertised provider");
        string directory = Directory.CreateTempSubdirectory("dinter-authoring-").FullName;
        try
        {
            string source = Path.Combine(directory, "manual.html");
            string png = Path.Combine(directory, "figura.png");
            File.WriteAllBytes(png, sample.Resources.First(item => item.Key.EndsWith(".png", StringComparison.Ordinal)).Value);
            File.WriteAllText(source, """
                <!doctype html><meta charset="utf-8"><title>Manual de pruebas</title>
                <h1>Manual de pruebas</h1><a href="#tema">Sección</a>
                <a href="#segunda">Segunda sección</a>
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
            try
            {
                draft.ApplyHtmlConversion(imported with { Pages = [imported.Pages[2]] });
                throw new InvalidOperationException("Accepted an import proposal that lost the index and image");
            }
            catch (InvalidDataException) { }
            Require(ReferenceEquals(draft.Definition, imported), "An incomplete AI conversion keeps the imported draft");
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

            using (var ollama = new HttpClient(new Stub(async request =>
            {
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
                using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
                Require(body.RootElement.GetProperty("model").GetString() == "test-model", "The chosen Ollama model is used");
                Require(body.RootElement.GetProperty("options").GetProperty("num_ctx").GetInt32() is >= 8192 and <= 12_288 &&
                    !body.RootElement.GetProperty("think").GetBoolean(), "Authoring reserves enough context without a separate reasoning response");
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
                await provider.ConnectAsync(CancellationToken.None);
                draft.Apply((await provider.GenerateAsync(turn, CancellationToken.None)).Document!);
            }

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
        }
        finally { Directory.Delete(directory, recursive: true); }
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
