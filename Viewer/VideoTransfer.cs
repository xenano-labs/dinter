using System.IO;
using System.Net;
using System.Net.Http;

namespace Documentos.Viewer;

internal static class VideoTransfer
{
    private const int MaximumBytes = 128 * 1024 * 1024;
    private static readonly HttpClient Client = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    });

    internal static async Task<string> DownloadAsync(Uri source, CancellationToken cancellation,
        HttpClient? client = null, string? directory = null)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(TimeSpan.FromMinutes(2));
        CancellationToken token = limit.Token;
        using var response = await OpenAsync(client ?? Client, source, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > MaximumBytes)
            throw new InvalidDataException("El MP4 supera el límite de 128 MiB del reproductor.");

        string folder = directory ?? Path.Combine(Path.GetTempPath(), "Dinter-video");
        Directory.CreateDirectory(folder);
        string output = Path.Combine(folder, $"{Guid.NewGuid():N}.mp4");
        try
        {
            using Stream input = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            byte[] buffer = new byte[64 * 1024];
            await input.ReadExactlyAsync(buffer.AsMemory(0, 12), token).ConfigureAwait(false);
            if (!buffer.AsSpan(4, 4).SequenceEqual("ftyp"u8))
                throw new InvalidDataException("La URL no devolvió un archivo MP4.");

            await using var file = new FileStream(output, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await file.WriteAsync(buffer.AsMemory(0, 12), token).ConfigureAwait(false);
            long total = 12;
            int count;
            while ((count = await input.ReadAsync(buffer, token).ConfigureAwait(false)) != 0)
            {
                total += count;
                if (total > MaximumBytes)
                    throw new InvalidDataException("El MP4 supera el límite de 128 MiB del reproductor.");
                await file.WriteAsync(buffer.AsMemory(0, count), token).ConfigureAwait(false);
            }
            return output;
        }
        catch
        {
            Delete(output);
            throw;
        }
    }

    private static async Task<HttpResponseMessage> OpenAsync(HttpClient client, Uri address, CancellationToken token)
    {
        for (int redirects = 0; redirects < 5; redirects++)
        {
            if (address.Scheme != Uri.UriSchemeHttps || address.UserInfo.Length != 0)
                throw new InvalidDataException("La dirección del vídeo debe usar HTTPS sin credenciales.");
            HttpResponseMessage response = await client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, token)
                .ConfigureAwait(false);
            if (response.StatusCode is not (HttpStatusCode.MovedPermanently or HttpStatusCode.Found or
                HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect))
                return response;
            Uri? location = response.Headers.Location;
            response.Dispose();
            if (location is null) break;
            address = new Uri(address, location);
        }
        throw new InvalidDataException("El alojamiento del vídeo devolvió una redirección no válida.");
    }

    internal static void Delete(string? path)
    {
        if (path is null) return;
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
