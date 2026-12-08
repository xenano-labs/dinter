using System.Text;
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
    }

    private static void Reject(Action run, string check)
    {
        try { run(); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException(check);
    }
}
