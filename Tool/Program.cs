using Documentos;
using Dinter.Faithful;
using System.Text.Json;

try
{
    switch (args)
    {
        case ["empaquetar" or "pack", var manifest, var file]:
            Package.Pack(manifest, file);
            Console.Error.WriteLine($"Documento creado: {file}");
            break;
        case ["reempacar" or "repack", var source, var destination]:
            if (!Contract.IsDocumentPath(source)) throw new InvalidDataException("Se esperaba un documento Dinter.");
            if (Package.IsFixedLayout(source))
            {
                using var original = new FixedPackage(source);
                Package.WriteNativeFile(destination, original.Document.Pages.Length + 1, original.NativeEntries(),
                    path => { using var result = new FixedPackage(path); });
            }
            else
            {
                var original = Package.Open(source);
                Package.WriteNativeFile(destination, original.Resources.Count + 1,
                    original.Resources.Select(pair => (pair.Key, pair.Value)).Prepend((Package.Manifest, original.Manifest)),
                    path => Package.Open(path));
            }
            Console.Error.WriteLine($"Documento creado: {destination}");
            break;
        case ["validar" or "validate", var file]:
            if (!Contract.IsDocumentPath(file)) throw new InvalidDataException("Se esperaba un documento Dinter.");
            if (Package.IsFixedLayout(file))
            {
                using var fixedDocument = new FixedPackage(file);
                for (int i = 1; i <= fixedDocument.Document.Pages.Length; i++) fixedDocument.ReadPageImage(i);
                Console.WriteLine($"Válido: {fixedDocument.Document.Title}");
            }
            else Console.WriteLine($"Válido: {Package.Open(file).Definition.Title}");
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
                dinter empaquetar <manifest.json> <archivo.dint>
                dinter reempacar <origen.dint> <destino.dint>
                dinter validar <archivo.dint>
                dinter inspeccionar <archivo.dint> [--json]
                """);
            return args.Length == 0 || args.SequenceEqual(["--help"]) ? 0 : 2;
    }
    return 0;
}
catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or JsonException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
