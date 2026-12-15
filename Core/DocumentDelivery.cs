using System.IO.Compression;

namespace Documentos;

/// <summary>A chat attachment may wrap one native document. ZIP is never a document extension or save format.</summary>
public static class DocumentDelivery
{
    public static bool CanOpen(string name) => Contract.IsDocumentPath(name) || IsZip(name);

    private static bool IsZip(string name) => Path.GetExtension(name).Equals(".zip", StringComparison.OrdinalIgnoreCase);

    public static PublishedDocument Open(string path, string? originalName = null)
    {
        if (!IsZip(originalName ?? path)) return Package.Open(path);
        string error = UiText.Get("InvalidDelivery");
        using var source = File.OpenRead(path);
        Contract.Need(source.Length <= Package.MaxTotal + 5 * 1024 * 1024, error);
        using var archive = new ZipArchive(source, ZipArchiveMode.Read);
        Contract.Need(archive.Entries.Count is 1 or 2, error);
        ZipArchiveEntry? document = null;
        foreach (var entry in archive.Entries)
        {
            // Some agents also include manifest.json. Only the embedded native document is authoritative.
            if (entry.FullName == Package.Manifest && entry.Length <= 4 * 1024 * 1024) continue;
            Contract.Need(document == null && entry.FullName.IndexOfAny(['/', '\\', ':', '\0']) < 0 &&
                entry.FullName.EndsWith(Contract.Extension, StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(Path.GetFileNameWithoutExtension(entry.FullName)) &&
                entry.Length is >= 21 and <= Package.MaxTotal, error);
            document = entry;
        }
        Contract.Need(document != null, error);
        // Never extract names, follow paths, or recursively open another ZIP.
        using var input = document.Open();
        byte[] bytes = new byte[checked((int)document.Length)];
        input.ReadExactly(bytes);
        Contract.Need(input.ReadByte() == -1 && bytes.AsSpan().StartsWith("DINT\r\n\u001a\n"u8), error);
        using var native = new MemoryStream(bytes, writable:false);
        return Package.Read(native);
    }
}
