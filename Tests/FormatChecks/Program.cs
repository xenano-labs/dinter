using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Documentos;
using Dinter.Faithful;

string sample = args.Length == 0 ? "Examples/ladera/Ladera-Solar.dint" : args[0];
byte[] original = SHA256.HashData(File.ReadAllBytes(sample));
byte[] header = File.ReadAllBytes(sample);
Need(header.AsSpan().StartsWith("DINT\r\n\u001a\n\u0001"u8), "A published Dint has its own signature");
try
{
    using var zipProbe = new ZipArchive(new MemoryStream(header), ZipArchiveMode.Read);
    throw new InvalidOperationException("The ZIP reader accepted a current Dint file");
}
catch (InvalidDataException) { }
var document = Package.Open(sample);
var session = new ReaderSession(document.Definition);
Need(document.Definition.AllBlocks().Count(block => block.Type == "video") == 1 &&
    document.Definition.Pages.Single(page => page.Id == "video").Blocks.Any(block => block.Type == "video"),
    "Video has a dedicated view");
Need(document.Definition.Pages.Single(page => page.Id == "video").Blocks
    .Any(block => block.Type == "link" && YouTubeVideo.FromLink(block.Url) is not null), "The sample contains a YouTube link");
Need(document.Definition.AllBlocks().Single(block => block.Type == "video").OfflineBytes == 1128375,
    "The sample declares the size of the downloadable MDN MP4");
await VideoChecks.RunAsync();
var audio = document.Definition.Pages[0].Blocks.Single(block => block.Type == "audio");
Need(audio.Text is { Length: > 0 } && document.Resources[audio.Resource!].AsSpan(8, 4).SequenceEqual("WAVE"u8),
    "The cover has a transcript and a packaged WAV recording");
Block ById(string id) => document.Definition.AllBlocks().Single(block => block.Id == id);
Need(document.Resources.Count == 2 && document.Definition.Pages.Length == 4, "Cover, production, methodology and video");
Need(session.Visible(ById("sectores")).Count == 6 && session.Measure(ById("energia")) == "776 MWh", "Initial indicators");
session.Choose(ById("estado"), 2);
Need(session.Visible(ById("sectores")).Count == 2 && session.Measure(ById("energia")) == "223 MWh", "Filtered total");
session.Sort(ById("sectores"), session.Columns(ById("sectores"))[2], false);
Need(session.Visible(ById("sectores"))[0].Value("sector").GetString() == "Sur 1", "Numeric sorting");
session.SearchTable(ById("sectores"), "norte");
Need(session.Measure(ById("energia")) == "118 MWh", "Search updates indicators");
Need(SHA256.HashData(File.ReadAllBytes(sample)).SequenceEqual(original), "Read-only source document");

string extensionChecks = Directory.CreateTempSubdirectory("dinter-extension-").FullName;
try
{
    var legacy = Path.Combine(extensionChecks, "legacy.DINTER");
    File.Copy(sample, legacy);
    Need(Package.Open(legacy).Definition.Title == document.Definition.Title, "Legacy extension reads the same document");
    string invalid = Path.Combine(extensionChecks, "unrelated.zip");
    File.Copy(sample, invalid);
    Need(!Contract.IsDocumentPath(invalid) && Contract.IsDocumentPath("report.DINT"), "Document extension matching");
}
finally { Directory.Delete(extensionChecks, recursive: true); }

byte[] fieldManifest = File.ReadAllBytes("Examples/inputs/manifest.es.json");
Document fieldDocument = Contract.Deserialize(fieldManifest);
Need(Contract.Validate(fieldDocument).Contains("recursos/dinter.png"), "Input icon is a packaged resource");
var fields = fieldDocument.AllBlocks().Where(block => block.Id is not null).ToDictionary(block => block.Id!);
var fieldSession = new ReaderSession(fieldDocument);
Block fieldTable = fields["readings-table"];
Need(fieldSession.Visible(fieldTable).Count == 2, "Empty text and numeric inputs leave both rows visible");
fieldSession.SetInput(fields["sector-filter"], "Norte");
Need(fieldSession.Visible(fieldTable).Single().Index == 0, "Text input filters using its stable ID");
fieldSession.SetInput(fields["sector-filter"], "");
fieldSession.SetInput(fields["production-filter"], "105");
Need(fieldSession.Visible(fieldTable).Single().Index == 1, "Numeric input filters using the dataset type");
fieldSession.SetInput(fields["production-filter"], "incomplete");
Need(fieldSession.Visible(fieldTable).Count == 2, "Incomplete numeric input keeps the reader interactive");
Need(fieldSession.Input(fields["threshold"]) == "100", "Range input initial value");
fieldSession.SetInput(fields["included"], "true");
Need(fieldSession.Input(fields["included"]) == "true" &&
    new ReaderSession(fieldDocument).Input(fields["included"]) == "false", "Input values belong to the reading session");

using var buffer = new MemoryStream();
using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
{
    Add(zip, "manifest.json", """
        {"format":"interactive-document","version":2,"mode":"fixed-layout","title":"Synthetic fixed page",
         "sourceSha256":"","pages":[{"image":"paginas/001.png","width":1,"height":1,
         "rows":[{"text":"Línea de ejemplo","box":[0.1,0.2,0.8,0.3]}]}],
         "index":[{"title":"Index","page":1}]}
        """);
    using var image = zip.CreateEntry("paginas/001.png").Open();
    image.Write(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAusB9Y9lH8QAAAAASUVORK5CYII="));
}
buffer.Position = 0;
using var fixedDocument = new FixedPackage(buffer);
using var nativeFixed = new MemoryStream();
DintContainer.Write(nativeFixed, fixedDocument.Document.Pages.Length + 1, fixedDocument.NativeEntries());
using var reopenedFixed = new FixedPackage(nativeFixed);
Need(reopenedFixed.ReadPageImage(1).SequenceEqual(fixedDocument.ReadPageImage(1)), "Fixed pages survive native repackaging");
var hit = reopenedFixed.Find("linea de ejemplo").Single();
Need(hit.Page == 1 && hit.Box.SequenceEqual(new[] { 0.1, 0.2, 0.8, 0.3 })
     && fixedDocument.ReadPageImage(1).Length > 8, "Fixed-page search and source coordinates");
string? priorLocale = Environment.GetEnvironmentVariable("DINTER_LANGUAGE");
try
{
    Environment.SetEnvironmentVariable("DINTER_LANGUAGE", "en");
    Need(UiText.Get("OpenDocument") == "Open document" && UiText.Get("ImportHtml") == "Import HTML", "English catalogue");
    Environment.SetEnvironmentVariable("DINTER_LANGUAGE", "es");
    Need(UiText.Get("OpenDocument") == "Abrir documento" && UiText.Get("ImportHtml") == "Importar HTML", "Spanish catalogue");
    Environment.SetEnvironmentVariable("DINTER_LANGUAGE", "fr");
    Need(UiText.Get("OpenDocument") == "Open document", "Neutral fallback");
}
finally { Environment.SetEnvironmentVariable("DINTER_LANGUAGE", priorLocale); }
BoundaryChecks.Run();
Console.WriteLine("OK: package, interactive calculations, search, fixed-page navigation, input boundaries and localised UI catalogues.");

static void Add(ZipArchive zip, string name, string text)
{
    using var stream = zip.CreateEntry(name).Open();
    stream.Write(Encoding.UTF8.GetBytes(text));
}

static void Need(bool condition, string check)
{
    if (!condition) throw new InvalidOperationException(check);
}
