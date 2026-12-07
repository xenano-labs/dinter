using System.IO.Compression;
using System.Text;
using Dinter.Faithful;
using Documentos;

internal static class BoundaryChecks
{
    internal static void Run()
    {
        string folder = Path.Combine("Tests", "FormatChecks", "obj", "validation-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string html = Path.Combine(folder, "example.html");
        try
        {
            File.WriteAllText(html, """
                <!doctype html><title>Import fixture</title><p>Visible content</p>
                <script type="application/json">{"text":"Internal metadata"}</script>
                """);
            string[] contents = HtmlImport.Read(html).Definition.AllBlocks().Select(block => block.Text ?? "").ToArray();
            if (!contents.Contains("Visible content") || contents.Any(text => text.Contains("Internal metadata")))
                throw new InvalidOperationException("The importer must keep prose and discard script blocks.");

            var nested = new StringBuilder("<!doctype html><title>Nested document</title>");
            for (int i = 0; i < 80; i++) nested.Append("<div>");
            nested.Append("<p>Synthetic example</p>");
            for (int i = 0; i < 80; i++) nested.Append("</div>");
            File.WriteAllText(html, nested.ToString());
            Reject(() => HtmlImport.Read(html), "HTML nesting limit");
        }
        finally
        {
            File.Delete(html);
            Directory.Delete(folder);
        }

        Reject(() => { using var unused = new FixedPackage(FixedDocument(extraEntry: true)); }, "Undeclared fixed archive entry");
        using var wrongDimensions = new FixedPackage(FixedDocument(width: 2));
        Reject(() => wrongDimensions.ReadPageImage(1), "PNG dimensions must match the declared page");
    }

    private static MemoryStream FixedDocument(bool extraEntry = false, int width = 1)
    {
        var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            using (var writer = new StreamWriter(zip.CreateEntry(Package.Manifest).Open()))
                writer.Write($$"""
                    {"format":"interactive-document","version":2,"mode":"fixed-layout","title":"Synthetic fixed page",
                     "sourceSha256":"","pages":[{"image":"paginas/001.png","width":{{width}},"height":1,"rows":[]}],"index":[]}
                    """);
            using (Stream image = zip.CreateEntry("paginas/001.png").Open())
                image.Write(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAusB9Y9lH8QAAAAASUVORK5CYII="));
            if (extraEntry)
            {
                using var writer = new StreamWriter(zip.CreateEntry("notes.txt").Open());
                writer.Write("Supplementary notes");
            }
        }
        buffer.Position = 0;
        return buffer;
    }

    private static void Reject(Action run, string check)
    {
        try { run(); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException(check);
    }
}
