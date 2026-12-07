using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Documentos.Viewer;

internal sealed class YouTubeWindow : Window
{
    internal YouTubeWindow(Window owner, YouTubeVideo video, string title, Action openExternal)
    {
        Owner = owner;
        Title = title;
        Width = 780;
        Height = 510;
        MinWidth = 340;
        MinHeight = 330;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var host = new DockPanel { Margin = new Thickness(12) };
        var controls = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(controls, Dock.Top);
        var external = new Button { Content = UiText.Get("OpenYouTube"), Margin = new Thickness(0, 0, 8, 0) };
        external.Click += (_, _) => openExternal();
        controls.Children.Add(external);
        var close = new Button { Content = UiText.Get("Close"), IsCancel = true };
        controls.Children.Add(close);
        host.Children.Add(controls);
        var status = new TextBlock { Text = UiText.Get("OpeningVideo"), TextWrapping = TextWrapping.Wrap };
        DockPanel.SetDock(status, Dock.Bottom);
        host.Children.Add(status);
        var browser = new WebView2();
        host.Children.Add(browser);
        Content = host;
        bool closed = false;
        string? playerPage = null;
        System.IO.DirectoryInfo? playerFolder = null;
        Closed += (_, _) =>
        {
            closed = true;
            browser.Dispose();
            if (playerPage is null || playerFolder is null) return;
            try
            {
                System.IO.File.Delete(playerPage);
                playerFolder.Delete();
            }
            catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException) { }
        };
        Loaded += async (_, _) =>
        {
            try
            {
                var environment = await CoreWebView2Environment.CreateAsync(userDataFolder:
                    System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "Dinter", "YouTube"));
                if (closed) return;
                await browser.EnsureCoreWebView2Async(environment);
                if (closed) return;
                CoreWebView2 core = browser.CoreWebView2;
                core.Settings.IsWebMessageEnabled = false;
                core.Settings.AreHostObjectsAllowed = false;
                core.Settings.AreDevToolsEnabled = false;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.NewWindowRequested += (_, args) => args.Handled = true;
                core.PermissionRequested += (_, args) => args.State = CoreWebView2PermissionState.Deny;
                core.DownloadStarting += (_, args) => args.Cancel = true;
                var address = new Uri(new Uri(YouTubeVideo.AppReferrer), "player.html");
                core.NavigationStarting += (_, args) => args.Cancel = args.Uri != address.AbsoluteUri;
                core.NavigationCompleted += (_, args) =>
                    status.Text = args.IsSuccess ? "" : UiText.Get("YouTubeUnavailable");
                playerFolder = System.IO.Directory.CreateTempSubdirectory("dinter-youtube-");
                playerPage = System.IO.Path.Combine(playerFolder.FullName, "player.html");
                System.IO.File.WriteAllText(playerPage, video.PlayerHtml);
                core.SetVirtualHostNameToFolderMapping(address.Host, playerFolder.FullName,
                    CoreWebView2HostResourceAccessKind.Deny);
                core.Navigate(address.AbsoluteUri);
            }
            catch (Exception error) when (error is InvalidOperationException or ArgumentException or
                System.Runtime.InteropServices.COMException or System.IO.IOException or UnauthorizedAccessException)
            {
                if (!closed) status.Text = UiText.Get("YouTubeUnavailable");
            }
        };
    }
}
