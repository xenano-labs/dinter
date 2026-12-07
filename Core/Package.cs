using System.Buffers.Binary;
using System.IO.Compression;
using System.Text.Json;

namespace Documentos;

public static class Package
{
    public const string Manifest = "manifest.json";
    public const long MaxArchiveBytes = 256L * 1024 * 1024;
    private const int MaxRoutingManifest = 12 * 1024 * 1024;
    private const int MaxManifest = 4 * 1024 * 1024;
    internal const int MaxResource = 24 * 1024 * 1024;
    private const int MaxTotal = 64 * 1024 * 1024;

    public static bool IsFixedLayout(string path)
    {
        using FileStream file = File.OpenRead(path);
        Contract.Need(file.Length <= MaxArchiveBytes, UiText.Get("FileTooLarge"));
        using var archive = new ZipArchive(file, ZipArchiveMode.Read);
        using var manifest = JsonDocument.Parse(ReadRoutingManifest(archive), new JsonDocumentOptions { MaxDepth = 48 });
        JsonElement root = manifest.RootElement;
        return root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty("format", out var format) && format.ValueKind == JsonValueKind.String &&
            format.GetString() == Contract.Format &&
            root.TryGetProperty("mode", out var mode) && mode.ValueKind == JsonValueKind.String &&
            mode.GetString() == "fixed-layout";
    }

    public static byte[] ReadRoutingManifest(ZipArchive archive)
    {
        ZipArchiveEntry? entry = archive.GetEntry(Manifest);
        Contract.Need(entry is { Length: > 0 and <= MaxRoutingManifest }, UiText.Get("MissingManifest"));
        return Read(entry, MaxRoutingManifest);
    }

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
        Contract.Need(file.Length <= MaxTotal, "El archivo supera el límite de 64 MiB.");
        using var archive = new ZipArchive(file, ZipArchiveMode.Read);
        var index = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
        long total = 0;
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            string name = entry.FullName;
            Contract.Need(name == Manifest || Contract.ResourcePath(name) || Contract.ResourcePath(name, audio: true), $"Entrada de paquete no admitida: {name}.");
            Contract.Need(index.TryAdd(name, entry), $"Entrada repetida: {name}.");
            Contract.Need(entry.Length >= 0 && entry.Length <= MaxTotal - total, "El contenido supera el límite de 64 MiB.");
            total += entry.Length;
        }
        Contract.Need(index.TryGetValue(Manifest, out ZipArchiveEntry? manifest), "El paquete carece de manifest.json.");
        byte[] manifestContent = Read(manifest, MaxManifest);
        Document definition = Contract.Deserialize(manifestContent);
        HashSet<string> expected = Contract.Validate(definition);
        Contract.Need(index.Count == expected.Count + 1 && expected.All(index.ContainsKey),
            "Los recursos del paquete no coinciden con la definición del documento.");
        var resources = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (string name in expected)
        {
            byte[] content = Read(index[name], MaxResource);
            ValidateResource(name, content);
            resources.Add(name, content);
        }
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

    public static void Pack(Document definition, IReadOnlyDictionary<string, byte[]> assets, string destination)
    {
        RequireExtension(destination);
        using var buffer = new MemoryStream();
        Contract.WriteJson(buffer, definition);
        Contract.Need(buffer.Length <= MaxManifest, "La definición supera el límite de 4 MiB.");
        Publish(buffer.ToArray(), assets, destination);
    }

    private static void Publish(byte[] manifest, IReadOnlyDictionary<string, byte[]> assets, string destination)
    {
        string target = Path.GetFullPath(destination);
        string temp = Path.Combine(Path.GetDirectoryName(target)!, $".{Guid.NewGuid():N}{Contract.Extension}");
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var archive = new ZipArchive(file, ZipArchiveMode.Create))
            {
                Add(archive, Manifest, manifest);
                foreach ((string name, byte[] bytes) in assets.OrderBy(asset => asset.Key, StringComparer.Ordinal))
                    Add(archive, name, bytes);
            }
            Open(temp);
            File.Move(temp, target);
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

    private static void Add(ZipArchive archive, string name, byte[] content)
    {
        ZipArchiveEntry entry = archive.CreateEntry(name, CompressionLevel.Optimal);
        entry.LastWriteTime = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
        using Stream stream = entry.Open();
        stream.Write(content);
    }

    private static byte[] Read(ZipArchiveEntry entry, int maximum)
    {
        Contract.Need(entry.Length <= maximum, $"La entrada {entry.FullName} supera el límite admitido.");
        using Stream stream = entry.Open();
        byte[] bytes = new byte[checked((int)entry.Length)];
        stream.ReadExactly(bytes);
        Contract.Need(stream.ReadByte() == -1, $"El tamaño real de {entry.FullName} no es válido.");
        return bytes;
    }

    private static void ValidateResource(string name, byte[] content)
    {
        if (Contract.ResourcePath(name, audio: true)) WaveAudio.Validate(content);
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
