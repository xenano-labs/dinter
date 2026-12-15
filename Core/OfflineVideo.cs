using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Documentos;

public sealed class OfflineVideo
{
    public const long MaximumBytes = Contract.MaximumOfflineVideoBytes;
    private static readonly HttpClient Client = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    });

    private readonly Uri _source;
    private readonly long _size;
    private readonly string _file;

    public OfflineVideo(Block block, string directory)
    {
        if (block.Type != "video" || block.OfflineBytes is not (>= 12 and <= MaximumBytes) ||
            !Contract.TryVideoUrl(block.Url, out Uri? source) || YouTubeVideo.IsYouTubeMedia(source))
            throw new ArgumentException("Expected a downloadable MP4.", nameof(block));
        _source = source;
        _size = block.OfflineBytes.Value;
        string key = $"{source.AbsoluteUri}\n{_size.ToString(CultureInfo.InvariantCulture)}";
        _file = Path.Combine(directory, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key))) + ".mp4");
    }

    public string Size => UiText.Format("OfflineVideoSize", _size);
    public string? SavedPath => File.Exists(_file) && new FileInfo(_file).Length == _size ? _file : null;

    public static async Task<string> StageEmbeddedAsync(byte[] content, string directory, CancellationToken token)
    {
        string path = Path.Combine(directory, $"Dinter-{Guid.NewGuid():N}.mp4");
        try
        {
            await File.WriteAllBytesAsync(path, content, token).ConfigureAwait(false);
            return path;
        }
        catch { File.Delete(path); throw; }
    }

    public async Task SaveAsync(CancellationToken cancellation, HttpMessageInvoker? transport = null)
    {
        if (SavedPath is not null) return;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromMinutes(2));
        CancellationToken token = timeout.Token;
        using var response = await OpenAsync(transport, token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.PartialContent ||
            response.Content.Headers.ContentLength is long actual && actual != _size)
            throw new InvalidDataException("The response did not match the declared MP4 size.");

        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        string temporary = _file + "." + Guid.NewGuid().ToString("N") + ".part";
        try
        {
            using Stream input = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            byte[] buffer = new byte[64 * 1024];
            await input.ReadExactlyAsync(buffer.AsMemory(0, 12), token).ConfigureAwait(false);
            if (!buffer.AsSpan(4, 4).SequenceEqual("ftyp"u8))
                throw new InvalidDataException("The response is not an MP4.");

            await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await output.WriteAsync(buffer.AsMemory(0, 12), token).ConfigureAwait(false);
                long total = 12;
                int count;
                while ((count = await input.ReadAsync(buffer, token).ConfigureAwait(false)) != 0)
                {
                    total += count;
                    if (total > _size) throw new InvalidDataException("The MP4 exceeds its declared size.");
                    await output.WriteAsync(buffer.AsMemory(0, count), token).ConfigureAwait(false);
                }
                if (total != _size) throw new InvalidDataException("The MP4 is incomplete.");
            }
            token.ThrowIfCancellationRequested();
            File.Move(temporary, _file, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }

    private async Task<HttpResponseMessage> OpenAsync(HttpMessageInvoker? transport, CancellationToken token)
    {
        Uri address = _source;
        for (int attempt = 0; attempt < 5; attempt++)
        {
            if (address.Scheme != "https" || address.UserInfo.Length != 0 || YouTubeVideo.IsYouTubeMedia(address))
                throw new InvalidDataException("Invalid offline MP4 redirect.");
            using var request = new HttpRequestMessage(HttpMethod.Get, address);
            HttpResponseMessage response = await (transport is null
                ? Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token)
                : transport.SendAsync(request, token)).ConfigureAwait(false);
            if (response.StatusCode is not (HttpStatusCode.MovedPermanently or HttpStatusCode.Found or
                HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect))
                return response;
            using (response)
            {
                if (response.Headers.Location is not { } target) break;
                address = new Uri(address, target);
            }
        }
        throw new InvalidDataException("Invalid offline MP4 redirect.");
    }

    public static string StorageDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Dinter", "OfflineVideos");
}
