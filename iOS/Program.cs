using Avalonia.iOS;
using AVFoundation;
using AVKit;
using Dinter.Portable;
using Documentos;
using Foundation;
using UIKit;
using WebKit;

namespace Dinter.Mobile;

internal static class Program
{
    private static void Main(string[] args)
    {
        if (NSBundle.MainBundle.PreferredLocalizations.FirstOrDefault() is { } language)
            System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo(language);
        UIApplication.Main(args, null, typeof(AppDelegate));
    }
}

[Register(nameof(AppDelegate))]
public sealed class AppDelegate : AvaloniaAppDelegate<IosReaderApp>
{
}

public sealed class IosReaderApp : ReaderApp
{
    protected override ReaderView CreateReaderView() => new(PlayAudio, ShowYouTube, ShowLocalVideo);

    private static UIViewController? Presenter()
    {
        var presenter = UIApplication.SharedApplication.ConnectedScenes.OfType<UIWindowScene>()
            .SelectMany(scene => scene.Windows).FirstOrDefault(window => window.IsKeyWindow)?.RootViewController;
        while (presenter?.PresentedViewController is { } next) presenter = next;
        return presenter;
    }

    private static Task<bool> ShowYouTube(YouTubeVideo video, string title)
    {
        if (Presenter() is not { } presenter) return Task.FromResult(false);
        var player = new YouTubeController(video) { Title = title };
        var window = new UINavigationController(player);
        presenter.PresentViewController(window, true, null);
        return Task.FromResult(true);
    }

    private static bool ShowLocalVideo(string path)
    {
        if (Presenter() is not { } presenter) return false;
        var controller = new AVPlayerViewController { Player = AVPlayer.FromUrl(NSUrl.FromFilename(path)) };
        presenter.PresentViewController(controller, true, () => controller.Player?.Play());
        return true;
    }

    private sealed class YouTubeController(YouTubeVideo video) : UIViewController
    {
        private readonly YouTubeNavigation _navigation = new(video);

        public override void ViewDidLoad()
        {
            base.ViewDidLoad();
            NavigationItem.LeftBarButtonItem = new UIBarButtonItem(UiText.Get("Close"),
                UIBarButtonItemStyle.Plain, (_, _) => DismissViewController(true, null));
            NavigationItem.RightBarButtonItem = new UIBarButtonItem(UiText.Get("OpenYouTube"),
                UIBarButtonItemStyle.Plain, (_, _) => UIApplication.SharedApplication.OpenUrl(
                    new NSUrl(video.WatchUri.AbsoluteUri), new UIApplicationOpenUrlOptions(), null));
            var configuration = new WKWebViewConfiguration
            {
                AllowsInlineMediaPlayback = true,
                WebsiteDataStore = WKWebsiteDataStore.NonPersistentDataStore
            };
            var browser = new WKWebView(View!.Bounds, configuration)
            {
                AutoresizingMask = UIViewAutoresizing.FlexibleWidth | UIViewAutoresizing.FlexibleHeight,
                NavigationDelegate = _navigation
            };
            View.AddSubview(browser);
            using var request = new NSMutableUrlRequest(new NSUrl(video.EmbedUri.AbsoluteUri))
            {
                Headers = NSDictionary.FromObjectAndKey(new NSString(YouTubeVideo.AppReferrer), new NSString("Referer"))
            };
            browser.LoadRequest(request);
        }
    }

    private sealed class YouTubeNavigation(YouTubeVideo video) : WKNavigationDelegate
    {
        public override void DecidePolicy(WKWebView webView, WKNavigationAction action,
            Action<WKNavigationActionPolicy> decisionHandler)
        {
            bool allowed = action.TargetFrame is { } frame && (!frame.MainFrame ||
                Uri.TryCreate(action.Request.Url?.AbsoluteString, UriKind.Absolute, out Uri? uri) && video.IsPlayerPage(uri));
            decisionHandler(allowed ? WKNavigationActionPolicy.Allow : WKNavigationActionPolicy.Cancel);
        }
    }

    private static IDisposable? PlayAudio(byte[] content)
    {
        using var recording = NSData.FromArray(content);
        var player = AVAudioPlayer.FromData(recording, out _);
        if (player is null) return null;
        if (player.Play()) return player;
        player.Dispose();
        return null;
    }
}
