namespace Documentos;

public sealed record YouTubeVideo
{
    private YouTubeVideo(string id) => Id = id;

    public string Id { get; }
    public const string AppReferrer = "https://app.dinter.reader/";
    public Uri WatchUri => new($"https://www.youtube.com/watch?v={Id}");
    public Uri EmbedUri => new($"https://www.youtube-nocookie.com/embed/{Id}?playsinline=1&hl={UiText.Culture.TwoLetterISOLanguageName}");

    public static YouTubeVideo? FromLink(string? value)
    {
        if (!Contract.TryWebLink(value, out Uri? uri) || uri.Scheme != "https" || !uri.IsDefaultPort)
            return null;

        string? id = uri.IdnHost switch
        {
            "youtu.be" when uri.Segments.Length == 2 => uri.Segments[1],
            "youtube.com" or "www.youtube.com" or "m.youtube.com" when uri.AbsolutePath == "/watch" =>
                uri.Query.TrimStart('?').Split('&')
                    .FirstOrDefault(part => part.StartsWith("v=", StringComparison.Ordinal))?[2..],
            "youtube.com" or "www.youtube.com" or "m.youtube.com" when uri.Segments.Length == 3 &&
                uri.Segments[1] is "shorts/" or "live/" or "embed/" => uri.Segments[2],
            _ => null
        };
        return id is { Length: 11 } && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-')
            ? new YouTubeVideo(id) : null;
    }

    public bool IsPlayerPage(Uri? uri) => uri is { Scheme: "https", IsDefaultPort: true, UserInfo.Length: 0 }
        && uri.Host == EmbedUri.Host && uri.AbsolutePath == EmbedUri.AbsolutePath;

    public string PlayerHtml => $$"""
        <!doctype html>
        <html lang="{{UiText.Culture.TwoLetterISOLanguageName}}">
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <meta http-equiv="Content-Security-Policy"
            content="default-src 'none'; frame-src https://www.youtube-nocookie.com; style-src 'unsafe-inline'; base-uri 'none'">
        <title>YouTube</title>
        <style>
          html, body { margin: 0; height: 100%; background: #111; }
          iframe { display: block; border: 0; width: 100%; height: 100%; }
        </style>
        <iframe title="YouTube" src="{{System.Net.WebUtility.HtmlEncode(EmbedUri.AbsoluteUri)}}"
          referrerpolicy="strict-origin-when-cross-origin" allow="encrypted-media; picture-in-picture; fullscreen"
          allowfullscreen></iframe>
        </html>
        """;

    internal static bool IsYouTubeMedia(Uri uri)
    {
        var host = uri.IdnHost.TrimEnd('.');
        return new[] { "youtube.com", "youtube-nocookie.com", "youtu.be", "googlevideo.com" }
            .Any(domain => host == domain || host.EndsWith("." + domain, StringComparison.Ordinal));
    }
}
