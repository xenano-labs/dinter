using Documentos;
using System.Security.Cryptography;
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
            var original = Package.Open(source);
            Package.WriteNativeFile(destination, original.Resources.Count + 1,
                original.Resources.Select(pair => (pair.Key, pair.Value)).Prepend((Package.Manifest, original.Manifest)),
                path => Package.Open(path));
            Console.Error.WriteLine($"Documento creado: {destination}");
            break;
        case ["review",var reviewFile]:
            var issues=PublicationReview.Issues(Package.Open(reviewFile).Definition).ToArray();
            Contract.WriteJson(Console.OpenStandardOutput(),new {warnings=issues});
            break;
        case ["index-pdf",var documentFile,var indexedFile]:
            var content=Package.Open(documentFile);
            if(content.Definition.Live is not {SourcePdf: { } path} live)
                throw new InvalidDataException(UiText.Get("SourceInvalid"));
            using(var limit=new CancellationTokenSource(TimeSpan.FromSeconds(20)))
            {
                var index=SourceIndex.Create(content.Resources[path],limit.Token);
                Package.Pack(content.Definition with {Live=live with {Evidence=index}},content.Resources,indexedFile);
            }
            break;
        case ["evaluate", var file, .. var inputs]:
            var doc = Package.Open(file).Definition;
            var session = new ReaderSession(doc);
            bool assignmentsOnly = false;
            foreach (var item in inputs)
            {
                if (!assignmentsOnly && item == "--") { assignmentsOnly = true; continue; }
                var pair = item.Split('=',2);
                if (pair.Length != 2) throw new InvalidDataException("Use campo=valor.");
                if (!assignmentsOnly && pair[0] == "--visit") session.Visit(pair[1]);
                else session.SetValue(pair[0],pair[1]);
            }
            Contract.WriteJson(Console.OpenStandardOutput(),new {
                rules = doc.Live?.Rules?.Keys.ToDictionary(k=>k,session.Calculate),
                page = session.PageId,
                visible = doc.Pages.FirstOrDefault(p => p.Id == session.PageId)?.Blocks
                    .Where(b => b.Id != null && session.Shown(b)).Select(b => b.Id),
                tables = doc.AllBlocks().Where(b=>b.Type=="table").ToDictionary(b=>b.Id!,b=>session.Visible(b).Select(r=>r.Values)),
                texts = doc.AllBlocks().Where(b=>b.Type=="text" && session.Binding(b)!=null && session.Shown(b))
                    .ToDictionary(b=>b.Id!,b=>session.Resolve(b).Text)
            });
            break;
        case ["validar" or "validate", var file]:
            if (!Contract.IsDocumentPath(file)) throw new InvalidDataException("Se esperaba un documento Dinter.");
            Console.WriteLine($"Válido: {Package.Open(file).Definition.Title}");
            break;
        case ["export-v1" or "exportar-v1", var input, var output]:
            var publicationV2 = Package.Open(input);
            Package.Pack(DocumentPresentation.ToVersion1(publicationV2.Definition), publicationV2.Resources, output);
            Console.Error.WriteLine($"Documento v1 creado: {output}");
            break;
        case ["inspeccionar" or "inspect", var file, .. var options]
            when options.Length == 0 || options.SequenceEqual(["--json"]) || options.SequenceEqual(["--canonical"]):
            PublishedDocument publication = Package.Open(file);
            if (options.SequenceEqual(["--canonical"]))
            {
                Contract.WriteJson(Console.OpenStandardOutput(), new
                {
                    manifest = publication.Definition,
                    resources = publication.Resources.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair =>
                        new { path = pair.Key, sha256 = Convert.ToHexStringLower(SHA256.HashData(pair.Value)) })
                });
                Console.WriteLine();
                break;
            }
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
                dinter review <archivo.dint>
                dinter index-pdf <origen.dint> <destino.dint>
                dinter evaluate <archivo.dint> [--visit=página ...] [--] [campo=valor ...]
                dinter exportar-v1 <origen.dint> <destino.dint>
                dinter inspeccionar <archivo.dint> [--json|--canonical]
                """);
            return args.Length == 0 || args.SequenceEqual(["--help"]) ? 0 : 2;
    }
    return 0;
}
catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or JsonException or OperationCanceledException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
