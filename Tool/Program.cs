using Documentos;
using System.Text.Json;

try
{
    switch (args)
    {
        case ["empaquetar" or "pack", var manifest, var file]:
            Package.Pack(manifest, file);
            Console.Error.WriteLine($"Documento creado: {file}");
            break;
        case ["validar" or "validate", var file]:
            Console.WriteLine($"Válido: {Package.Open(file).Definition.Title}");
            break;
        case ["inspeccionar" or "inspect", var file, .. var options]
            when options.Length == 0 || options.SequenceEqual(["--json"]):
            PublishedDocument publication = Package.Open(file);
            using (var manifest = JsonDocument.Parse(publication.Manifest))
            Contract.WriteJson(Console.OpenStandardOutput(), new
            {
                manifest = manifest.RootElement,
                resources = publication.Resources.Select(pair => new { path = pair.Key, bytes = pair.Value.Length })
            });
            Console.WriteLine();
            break;
        default:
            Console.WriteLine("""
                dinter empaquetar <manifest.json> <archivo.dinter>
                dinter validar <archivo.dinter>
                dinter inspeccionar <archivo.dinter> [--json]
                """);
            return args.Length == 0 || args.SequenceEqual(["--help"]) ? 0 : 2;
    }
    return 0;
}
catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
