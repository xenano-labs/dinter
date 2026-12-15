using System.Diagnostics.CodeAnalysis;

namespace Documentos;

/// <summary>Local checks only. The destination can still redirect or serve different content.</summary>
public sealed record ExternalDestination
{
    private static readonly HashSet<string> Programs = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".msi", ".msix", ".appx", ".scr", ".com", ".cpl", ".bat", ".cmd", ".ps1", ".hta",
        ".vbs", ".vbe", ".js", ".jse", ".wsf", ".lnk", ".url", ".reg", ".jar", ".apk", ".aab",
        ".ipa", ".dmg", ".pkg", ".sh", ".run", ".appimage", ".deb", ".rpm", ".desktop"
    };

    private ExternalDestination(Uri address) => Address = address;
    public Uri Address { get; }
    public string Warning => UiText.Format("ExternalWarning", Address.IdnHost) + "\n\n" + Address.AbsoluteUri;

    public static bool TryCreate(string? value, [NotNullWhen(true)] out ExternalDestination? result)
    {
        result = null;
        if (value is not {Length: > 0 and <= 4096} || value.Any(char.IsControl) ||
            value.Contains('\\') || !Contract.TryWebLink(value, out var address)) return false;
        try
        {
            if (string.IsNullOrEmpty(address.IdnHost) || address.OriginalString.Any(c =>
                System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format))
                return false;
            // A parameter belongs to its segment. Check the last non-empty filename after decoding.
            foreach (string segment in Uri.UnescapeDataString(address.AbsolutePath).Split('/').Reverse())
            {
                if (Programs.Contains(Path.GetExtension(segment.TrimEnd(' ', '.')))) return false;
                string name = segment.Split(';', 2)[0].TrimEnd(' ', '.');
                if (name.Length == 0) continue;
                if (Programs.Contains(Path.GetExtension(name))) return false;
                break;
            }
            result = new ExternalDestination(address);
            return true;
        }
        catch (UriFormatException) { return false; }
    }
}
