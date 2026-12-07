using Android.App;
using Android.Webkit;
using Android.Widget;
using Documentos;

namespace Dinter.Mobile;

public sealed partial class MainActivity
{
    private void PlayYouTube(Block block, YouTubeVideo video)
    {
        var view = new WebView(this) { ContentDescription = block.Title };
        view.Settings.JavaScriptEnabled = true;
        view.Settings.DomStorageEnabled = true;
        view.Settings.AllowFileAccess = false;
        view.Settings.AllowContentAccess = false;
        view.Settings.MixedContentMode = MixedContentHandling.NeverAllow;
        view.SetWebViewClient(new YouTubeNavigation(video));
        var frame = Column();
        frame.AddView(view, -1, Dp(250));
        using var builder = new AlertDialog.Builder(this);
        builder.SetTitle(block.Title);
        builder.SetView(frame);
        builder.SetPositiveButton(UiText.Get("Close"), (_, _) => { });
        builder.SetNeutralButton(UiText.Get("OpenYouTube"), (_, _) => Follow(block));
        var dialog = builder.Create()!;
        dialog.DismissEvent += (_, _) =>
        {
            frame.RemoveView(view);
            view.StopLoading();
            view.Destroy();
            view.Dispose();
        };
        dialog.Show();
        view.LoadUrl(video.EmbedUri.AbsoluteUri, new Dictionary<string, string>
        {
            ["Referer"] = YouTubeVideo.AppReferrer
        });
    }

    private sealed class YouTubeNavigation(YouTubeVideo video) : WebViewClient
    {
        public override bool ShouldOverrideUrlLoading(WebView? view, IWebResourceRequest? request) =>
            request is { IsForMainFrame: true } &&
            (!System.Uri.TryCreate(request.Url?.ToString(), UriKind.Absolute, out System.Uri? uri) || !video.IsPlayerPage(uri));
    }
}
