using System.Net;
using System.Net.Sockets;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using AvaloniaWebView;
using Documentos;

namespace Dinter.Desktop;

internal static class YouTubeWindow
{
    internal static async Task<bool> OpenAsync(Window owner, YouTubeVideo video, string title)
    {
        try
        {
            using var timeout = new CancellationTokenSource();
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                string path = "/" + Guid.NewGuid().ToString("N");
                var address = new Uri($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}{path}");
                Task serve = ServeAsync(listener, path, video, timeout.Token);
                var browser = new WebView { Url = address };
                browser.NavigationStarting += (_, args) =>
                    args.Cancel = args.Url != address && !video.IsPlayerPage(args.Url);
                browser.WebViewNewWindowRequested += (_, args) =>
                    args.UrlLoadingStrategy = WebViewCore.Enums.UrlRequestStrategy.CancelLoad;
                var link = new Button { Content = UiText.Get("OpenYouTube"), Margin = new Thickness(0, 0, 0, 8) };
                link.Classes.Add("reader");
                link.Click += async (_, _) => await owner.Launcher.LaunchUriAsync(video.WatchUri);
                var panel = new DockPanel { Margin = new Thickness(12) };
                DockPanel.SetDock(link, Dock.Top);
                panel.Children.Add(link);
                panel.Children.Add(browser);
                var dialog = new Window
                {
                    Title = title, Width = 780, Height = 510, MinWidth = 340, MinHeight = 330,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = panel
                };
                try { await dialog.ShowDialog(owner); }
                finally
                {
                    timeout.Cancel();
                    await serve;
                }
                return true;
            }
            finally { listener.Stop(); }
        }
        catch (Exception error) when (error is InvalidOperationException or SocketException or
            IOException or DllNotFoundException or TypeInitializationException or PlatformNotSupportedException)
        {
            return false;
        }
    }

    private static async Task ServeAsync(TcpListener listener, string path, YouTubeVideo video,
        CancellationToken cancellation)
    {
        byte[] response = Encoding.UTF8.GetBytes(video.PlayerHtml);
        try
        {
            while (!cancellation.IsCancellationRequested)
            {
                using TcpClient peer = await listener.AcceptTcpClientAsync(cancellation).ConfigureAwait(false);
                try
                {
                    using var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
                    requestTimeout.CancelAfter(TimeSpan.FromSeconds(3));
                    var token = requestTimeout.Token;
                    using NetworkStream stream = peer.GetStream();
                    byte[] buffer = new byte[4096];
                    int used = 0;
                    while (used < buffer.Length)
                    {
                        int count = await stream.ReadAsync(buffer.AsMemory(used), token).ConfigureAwait(false);
                        if (count == 0) break;
                        used += count;
                        if (buffer.AsSpan(0, used).IndexOf("\r\n\r\n"u8) >= 0) break;
                    }
                    string request = Encoding.ASCII.GetString(buffer, 0, used);
                    if (!(request.StartsWith($"GET {path} HTTP/1.1\r\n", StringComparison.Ordinal) ||
                        request.StartsWith($"GET {path} HTTP/1.0\r\n", StringComparison.Ordinal))) continue;
                    string headers = $"HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {response.Length}\r\n" +
                        "Cache-Control: no-store\r\nConnection: close\r\nX-Content-Type-Options: nosniff\r\n" +
                        "Referrer-Policy: strict-origin-when-cross-origin\r\n" +
                        "Content-Security-Policy: default-src 'none'; frame-src https://www.youtube-nocookie.com; " +
                        "style-src 'unsafe-inline'; frame-ancestors 'none'; base-uri 'none'\r\n\r\n";
                    await stream.WriteAsync(Encoding.ASCII.GetBytes(headers), token).ConfigureAwait(false);
                    await stream.WriteAsync(response, token).ConfigureAwait(false);
                }
                catch (Exception error) when (error is IOException or OperationCanceledException) { }
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
    }
}
