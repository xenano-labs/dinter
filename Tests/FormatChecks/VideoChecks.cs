using System.Net;
using Documentos;

internal static class VideoChecks
{
    internal static async Task RunAsync()
    {
        const string id = "M7lc1UVf-VE";
        foreach (string link in new[]
        {
            $"https://youtu.be/{id}?si=sample",
            $"https://www.youtube.com/watch?v={id}&t=20",
            $"https://m.youtube.com/shorts/{id}"
        })
            Check(YouTubeVideo.FromLink(link)?.Id == id, "Recognise YouTube share links");
        Check(YouTubeVideo.FromLink("https://example.com/watch?v=M7lc1UVf-VE") is null,
            "Leave ordinary external links as links");

        string directory = Directory.CreateTempSubdirectory("dinter-offline-checks-").FullName;
        try
        {
            byte[] data = [0, 0, 0, 12, 102, 116, 121, 112, 105, 115, 111, 109];
            var video = new OfflineVideo(new Block("video", Url: "https://example.com/sample.mp4",
                OfflineBytes: data.Length), directory);
            using var invalid = new HttpMessageInvoker(new Reply(() => new HttpResponseMessage(HttpStatusCode.OK)
                { Content = new ByteArrayContent(new byte[13]) }));
            try
            {
                await video.SaveAsync(CancellationToken.None, invalid);
                throw new InvalidOperationException("Accepted a file larger than the size shown");
            }
            catch (InvalidDataException) { }
            Check(video.SavedPath is null && !Directory.EnumerateFiles(directory).Any(),
                "A failed download leaves no saved copy");

            using var valid = new HttpMessageInvoker(new Reply(() => new HttpResponseMessage(HttpStatusCode.OK)
                { Content = new ByteArrayContent(data) }));
            await video.SaveAsync(CancellationToken.None, valid);
            Check(video.SavedPath is { } path && File.ReadAllBytes(path).SequenceEqual(data),
                "A complete MP4 is available locally");
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }

    private sealed class Reply(Func<HttpResponseMessage> response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken) => Task.FromResult(response());
    }
}
