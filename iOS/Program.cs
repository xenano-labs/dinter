using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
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
    internal static bool VerifyEditor { get; private set; }
    internal static string Documents => NSFileManager.DefaultManager
        .GetUrls(NSSearchPathDirectory.DocumentDirectory, NSSearchPathDomain.User).First().Path!;

    private static void Main(string[] args)
    {
        VerifyEditor = args.Contains("--verify-editor", StringComparer.Ordinal) ||
            Environment.GetEnvironmentVariable("DINTER_VERIFY_EDITOR") == "1";
        WriteVerificationLog("Managed entry point reached.");
        if (NSBundle.MainBundle.PreferredLocalizations.FirstOrDefault() is { } language)
            System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo(language);
        UIApplication.Main(args, null, typeof(AppDelegate));
    }

    internal static void WriteVerificationLog(string message)
    {
        if (!VerifyEditor) return;
        Directory.CreateDirectory(Documents);
        File.AppendAllText(Path.Combine(Documents, "Dinter-editor-verification.log"), message + Environment.NewLine);
    }
}

internal sealed class IosApplicationLifetime : ISingleViewApplicationLifetime
{
    private AvaloniaView? _view;
    private Control? _content;

    public Control? MainView
    {
        get => _content;
        set
        {
            _content = value;
            if (_view is { } view) view.Content = value;
        }
    }

    internal void Attach(AvaloniaView view)
    {
        _view = view;
        view.Content = _content;
    }

    internal void Detach(AvaloniaView view)
    {
        if (ReferenceEquals(_view, view)) _view = null;
        view.Content = null;
    }
}

[Register("DinterAppDelegate")]
public sealed class AppDelegate : UIResponder, IUIApplicationDelegate, IAvaloniaAppDelegate
{
    public event EventHandler<ActivatedEventArgs>? Activated;
    public event EventHandler<ActivatedEventArgs>? Deactivated;

    [Export("application:didFinishLaunchingWithOptions:")]
    public bool FinishedLaunching(UIApplication application, NSDictionary? launchOptions)
    {
        Program.WriteVerificationLog("Initializing Avalonia.");
        AppBuilder.Configure<IosReaderApp>().UseiOS(this).SetupWithLifetime(new IosApplicationLifetime());
        Program.WriteVerificationLog("Avalonia initialized.");
        return true;
    }

    [Export("application:configurationForConnectingSceneSession:options:")]
    public UISceneConfiguration GetConfiguration(UIApplication application, UISceneSession session,
        UISceneConnectionOptions options)
    {
        Program.WriteVerificationLog("Configuring the window scene.");
        return new UISceneConfiguration(null, session.Role) { DelegateType = typeof(DinterSceneDelegate) };
    }

    internal void OnForeground() => Activated?.Invoke(this, new ActivatedEventArgs(ActivationKind.Background));
    internal void OnBackground() => Deactivated?.Invoke(this, new ActivatedEventArgs(ActivationKind.Background));
}

[Register(nameof(DinterSceneDelegate))]
public sealed class DinterSceneDelegate : UIResponder, IUIWindowSceneDelegate
{
    private AvaloniaView? _view;
    private static AppDelegate? App => UIApplication.SharedApplication.Delegate as AppDelegate;

    [Export("window")]
    public UIWindow? Window { get; set; }

    [Export("scene:willConnectToSession:options:")]
    public void WillConnect(UIScene scene, UISceneSession session, UISceneConnectionOptions connectionOptions)
    {
        Program.WriteVerificationLog("UIKit connected the scene.");
        if (scene is not UIWindowScene windowScene || Application.Current is not IosReaderApp reader ||
            reader.ApplicationLifetime is not IosApplicationLifetime lifetime)
        {
            Program.WriteVerificationLog("The Avalonia workspace is unavailable.");
            return;
        }
        var view = new AvaloniaView();
        lifetime.Attach(view);
        var controller = new DefaultAvaloniaViewController { View = view };
        _view = view;
        Window = new UIWindow(windowScene) { RootViewController = controller };
        view.InitWithController(controller);
        Window.MakeKeyAndVisible();
        if (Program.VerifyEditor)
        {
            Program.WriteVerificationLog("Dinter's window is visible.");
            UIApplication.SharedApplication.BeginInvokeOnMainThread(reader.VerifyEditorInSimulator);
        }
        _ = OpenDocumentsAsync(connectionOptions.UrlContexts);
    }

    [Export("scene:openURLContexts:")]
    public void OpenUrlContexts(UIScene scene, NSSet<UIOpenUrlContext> urlContexts) =>
        _ = OpenDocumentsAsync(urlContexts);

    [Export("sceneWillEnterForeground:")]
    public void WillEnterForeground(UIScene scene) => App?.OnForeground();
    [Export("sceneDidEnterBackground:")]
    public void DidEnterBackground(UIScene scene) => App?.OnBackground();

    [Export("sceneDidDisconnect:")]
    public void DidDisconnect(UIScene scene)
    {
        if (_view is not null)
        {
            if (Application.Current?.ApplicationLifetime is IosApplicationLifetime lifetime) lifetime.Detach(_view);
            _view.Dispose();
        }
        _view = null;
        Window = null;
    }

    private static async Task OpenDocumentsAsync(NSSet<UIOpenUrlContext> contexts)
    {
        if (Application.Current is not IosReaderApp reader) return;
        foreach (var item in contexts)
        {
            var url = item.Url;
            if (!url.IsFileUrl || url.Path is not { } path || !Contract.IsDocumentPath(path)) continue;
            bool scoped = url.StartAccessingSecurityScopedResource();
            try { await reader.OpenFromSceneAsync(path); }
            finally { if (scoped) url.StopAccessingSecurityScopedResource(); }
        }
    }
}

public sealed class IosReaderApp : ReaderApp
{
    internal Task OpenFromSceneAsync(string path) => OpenDocumentInSingleViewAsync(path);

    internal void VerifyEditorInSimulator()
    {
        try
        {
            Program.WriteVerificationLog("Verifying the editor.");
            VerifyEditor(Path.Combine(Program.Documents, "Dinter-editor-verification.dint"));
            Program.WriteVerificationLog("The editor saved and reopened the document.");
        }
        catch (Exception error)
        {
            Program.WriteVerificationLog(error.ToString());
        }
    }

    protected override ReaderView CreateReaderView() => new(PlayAudio, ShowYouTube, ShowLocalVideo);
    protected override IAuthoringKeyStore CreateAuthoringKeyStore() => new IosAuthoringKeys();
    protected override Func<string, Task<bool>> CreateDocumentExporter() => ExportDocumentAsync;

    private static async Task<bool> ExportDocumentAsync(string path)
    {
        var presenter = Presenter() ?? throw new InvalidOperationException(UiText.Get("AuthoringSaveTitle"));
        using var url = NSUrl.FromFilename(path);
        using var picker = new UIDocumentPickerViewController([url], true) { ModalInPresentation = true };
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        picker.DidPickDocumentAtUrls += (_, _) => completion.TrySetResult(true);
        picker.WasCancelled += (_, _) => completion.TrySetResult(false);
        presenter.PresentViewController(picker, true, null);
        return await completion.Task;
    }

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
