using System.Buffers.Binary;
using System.Text.Json;

namespace Documentos;

public static class Package
{
    public const string Manifest = "manifest.json";
    public const long MaxArchiveBytes = 256L * 1024 * 1024;
    private const int MaxManifest = 4 * 1024 * 1024;
    public const int MaxResource = 24 * 1024 * 1024;
    public const int MaxTotal = 64 * 1024 * 1024;

    public static (uint Width, uint Height) ReadPngDimensions(ReadOnlySpan<byte> png)
    {
        Contract.Need(png.Length >= 33 && png.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) &&
            BinaryPrimitives.ReadUInt32BigEndian(png[8..]) == 13 && png[12..16].SequenceEqual("IHDR"u8),
            UiText.Get("InvalidPngHeader"));
        return (BinaryPrimitives.ReadUInt32BigEndian(png[16..]), BinaryPrimitives.ReadUInt32BigEndian(png[20..]));
    }

    public static PublishedDocument Open(string path)
    {
        Contract.Need(Contract.IsDocumentPath(path),
            $"El archivo debe tener la extensión {Contract.Extension} o {Contract.LegacyExtension}.");
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Read(file);
    }

    internal static PublishedDocument Read(Stream file)
    {
        Contract.Need(file.Length <= MaxTotal, "El archivo supera el límite de 64 MiB.");
        using var archive = new DintContainer(file);
        IReadOnlyDictionary<string, long> index = archive.Entries;
        long total = 0;
        foreach ((string name, long length) in index)
        {
            Contract.Need(name == Manifest || IsSourcePdf(name) || Contract.ResourcePath(name) || Contract.ResourcePath(name, audio: true, video: true),
                $"Entrada de paquete no admitida: {name}.");
            Contract.Need(length <= MaxTotal - total, "El contenido supera el límite de 64 MiB.");
            total += length;
        }
        byte[] manifestContent = archive.ReadEntry(Manifest, MaxManifest);
        Document definition = Contract.Deserialize(manifestContent);
        HashSet<string> expected = Contract.Validate(definition);
        Contract.Need(index.Count == expected.Count + 1 && expected.All(index.ContainsKey),
            "Los recursos del paquete no coinciden con la definición del documento.");
        var resources = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (string name in expected)
        {
            byte[] content = archive.ReadEntry(name, MaxResource);
            ValidateResource(name, content);
            resources.Add(name, content);
        }
        if(definition.Live?.Evidence is { } indexText)
            Contract.Need(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(resources[definition.Live.SourcePdf!]))
                .Equals(indexText.Sha256,StringComparison.OrdinalIgnoreCase),UiText.Get("SourceInvalid"));
        return new PublishedDocument(definition, resources, manifestContent);
    }

    public static void Pack(string manifestPath, string destination)
    {
        RequireExtension(destination);
        var input = new FileInfo(manifestPath);
        Contract.Need(input.Length <= MaxManifest, "La definición supera el límite de 4 MiB.");
        byte[] manifest = File.ReadAllBytes(input.FullName);
        Document definition = Contract.Deserialize(manifest);
        HashSet<string> resources = Contract.Validate(definition);
        var assets = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        long total = manifest.Length;
        foreach (string name in resources)
        {
            string file = SafeResourceFile(input.DirectoryName!, name);
            long length = new FileInfo(file).Length;
            Contract.Need(length <= MaxResource && length <= MaxTotal - total, $"El tamaño de {name} excede el límite.");
            byte[] content = File.ReadAllBytes(file);
            ValidateResource(name, content);
            assets.Add(name, content);
            total += content.Length;
        }
        Publish(manifest, assets, destination);
    }

    public static void Pack(Document definition, IReadOnlyDictionary<string, byte[]> assets, string destination) =>
        Pack(definition, assets, destination, replace: false);

    internal static void Pack(Document definition, IReadOnlyDictionary<string, byte[]> assets, string destination, bool replace)
    {
        RequireExtension(destination);
        using var buffer = new MemoryStream();
        Contract.WriteJson(buffer, definition);
        Contract.Need(buffer.Length <= MaxManifest, "La definición supera el límite de 4 MiB.");
        WriteNativeFile(destination, assets.Count + 1, Entries(buffer.ToArray(), assets), path => Open(path), replace);
    }

    private static void Publish(byte[] manifest, IReadOnlyDictionary<string, byte[]> assets, string destination) =>
        WriteNativeFile(destination, assets.Count + 1, Entries(manifest, assets), path => Open(path));

    private static IEnumerable<(string Name, byte[] Bytes)> Entries(byte[] manifest,
        IReadOnlyDictionary<string, byte[]> assets)
    {
        yield return (Manifest, manifest);
        foreach (var asset in assets.OrderBy(asset => asset.Key, StringComparer.Ordinal))
            yield return (asset.Key, asset.Value);
    }

    public static void WriteNativeFile(string destination, int count,
        IEnumerable<(string Name, byte[] Bytes)> entries, Action<string> validate) =>
        WriteNativeFile(destination, count, entries, validate, replace: false);

    private static void WriteNativeFile(string destination, int count,
        IEnumerable<(string Name, byte[] Bytes)> entries, Action<string> validate, bool replace)
    {
        RequireExtension(destination);
        string target = Path.GetFullPath(destination);
        string temp = Path.Combine(Path.GetDirectoryName(target)!, $".{Guid.NewGuid():N}{Contract.Extension}");
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                DintContainer.Write(file, count, entries);
            validate(temp);
            File.Move(temp, target, replace);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    private static void RequireExtension(string path) =>
        Contract.Need(Path.GetExtension(path).Equals(Contract.Extension, StringComparison.OrdinalIgnoreCase),
            $"El archivo debe tener la extensión {Contract.Extension}.");

    internal static string SafeResourceFile(string root, string relative)
    {
        string current = root;
        foreach (string part in relative.Split('/'))
        {
            current = Path.Combine(current, part);
            Contract.Need((File.GetAttributes(current) & FileAttributes.ReparsePoint) == 0,
                $"El recurso {relative} contiene un enlace de sistema de archivos.");
        }
        return current;
    }

    private static bool IsSourcePdf(string name) => name.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase) &&
        Contract.ResourcePath(name[..^4]+".png");

    public static void ValidateResource(string name, byte[] content)
    {
        if (IsSourcePdf(name))
            Contract.Need(content.Length <= MaxResource && content.AsSpan().StartsWith("%PDF-"u8) &&
                content.AsSpan(Math.Max(0,content.Length-1024)).IndexOf("%%EOF"u8)>=0,"PDF de referencia inválido.");
        else if (Contract.ResourcePath(name, audio: true)) WaveAudio.Validate(content);
        else if (Contract.ResourcePath(name, video: true))
            Contract.Need(content.Length is >= 12 and <= MaxResource && content.AsSpan(4, 4).SequenceEqual("ftyp"u8),
                UiText.Get("AuthoringEmbeddedVideoInvalid"));
        else ValidateImage(name, content);
    }

    internal static void ValidateImage(string name, byte[] bytes)
    {
        var (width, height) = Path.GetExtension(name).Equals(".png", StringComparison.OrdinalIgnoreCase)
            ? ReadPngDimensions(bytes) : ReadJpegDimensions(bytes);
        Contract.Need(width is > 0 and <= 16000 && height is > 0 and <= 16000 && (long)width * height <= 48_000_000,
            $"Las dimensiones de {name} exceden el límite admitido.");
    }

    private static (uint Width, uint Height) ReadJpegDimensions(ReadOnlySpan<byte> jpeg)
    {
        Contract.Need(jpeg.StartsWith(new byte[] { 255, 216 }), UiText.Get("InvalidJpegHeader"));
        int offset = 2;
        while (offset < jpeg.Length && jpeg[offset++] == 255)
        {
            while (offset < jpeg.Length && jpeg[offset] == 255) offset++;
            if (offset >= jpeg.Length) break;
            byte marker = jpeg[offset++];
            if (marker is 0 or 216 or 217 or 218) break;
            if (marker is 1 or (>= 208 and <= 215)) continue;
            if (jpeg.Length - offset < 2) break;
            int length = BinaryPrimitives.ReadUInt16BigEndian(jpeg[offset..]);
            if (length < 2 || length > jpeg.Length - offset) break;
            if (marker is >= 192 and <= 207 and not (196 or 200 or 204) && length >= 8)
                return (BinaryPrimitives.ReadUInt16BigEndian(jpeg[(offset + 5)..]),
                    BinaryPrimitives.ReadUInt16BigEndian(jpeg[(offset + 3)..]));
            offset += length;
        }
        throw new InvalidDataException(UiText.Get("InvalidJpegHeader"));
    }
}
