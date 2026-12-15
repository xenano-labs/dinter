using Dinter.Sdk;
using Documentos;
using System.Security.Cryptography;

static void Require(bool ok, string action)
{
    if (!ok) throw new InvalidDataException(action);
}

static void Reject(Action action)
{
    try { action(); }
    catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException) { return; }
    throw new Exception("Invalid operation succeeded.");
}

var examples = args[0];
var output = args[1];
var assets = Path.Combine(examples, "ladera", "recursos");
var path = Path.Combine(output, "sample.dint");
var book = new DinterDocument("La estación");
var page = book.AddPage("Llegada", "page2");
var next = book.AddPage("Salida");
page.AddHeading("Andén 1").AddText("¿Qué se oye?")
    .AddImage(Path.Combine(assets, "ladera.png"), "Ladera Solar")
    .AddAudio(Path.Combine(assets, "cover-description.wav"), "Ladera", "Descripción de la portada")
    .AddLink("Continuar", next.Id);
next.AddText("Fin");
Reject(() => book.AddPage("Duplicate", page.Id));
Require(book.Review().Length == 0, "Review");
book.Save(path);
var digest = SHA256.HashData(File.ReadAllBytes(path));
Reject(() => book.Save(path));
Require(digest.SequenceEqual(SHA256.HashData(File.ReadAllBytes(path))), "Overwrite");
var copy = DinterDocument.Open(path);
Require(copy.Title == book.Title && copy.Pages.Count == 2 && copy.Pages[0].Blocks.Count == 5, "Builder");
Require(copy.Resources.Count == 2 && copy.Resources.Values.Any(b => b.SequenceEqual(
    File.ReadAllBytes(Path.Combine(assets, "ladera.png")))), "Media round trip");
var invalid = new DinterDocument("Invalid");
invalid.AddPage("Start").AddLink("Next", "missing");
string badPath = Path.Combine(output, "invalid.dint");
Reject(() => invalid.Save(badPath));
Require(!File.Exists(badPath), "Invalid output left on disk");
var livePath = Path.Combine(output, "decision.dint");
DinterDocument.Pack(Path.Combine(examples, "v3", "Decision-es.json"), livePath);
var live = DinterDocument.Open(livePath);
var session = live.CreateSession();
session.SetValue("n", "40");
Require(session.Calculate("volume").Value is 40m, "Live calculation");
session.SetValue("n", "25");
Require(session.Calculate("volume").Value is 25m, "Recalculation");
foreach (var file in args.Skip(2))
{
    var read = DinterDocument.Open(file);
    var saved = Path.Combine(output, Path.GetFileName(file));
    read.Save(saved);
    var reopened = DinterDocument.Open(saved);
    Require(read.Title == reopened.Title && read.Definition.Version == reopened.Definition.Version &&
        read.Resources.All(pair => pair.Value.SequenceEqual(reopened.Resources[pair.Key])), file);
}
Console.WriteLine("OK Dinter.Sdk consumer, media, links, validation, calculations and round trips.");
