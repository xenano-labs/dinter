using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.IO;
using System.Net.Http;

namespace Documentos.Viewer;

internal sealed class DocumentVideo : StackPanel
{
    private static string Ready => UiText.Get("VideoReady");
    private readonly Uri? _source;
    private readonly byte[]? _embedded;
    private readonly MediaElement _media = new()
    {
        LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close, Stretch = Stretch.Uniform, IsHitTestVisible = false
    };
    private readonly Button _play = new() { Content = UiText.Get("Play") };
    private readonly Button _restart = new() { Content = UiText.Get("Restart"), IsEnabled = false };
    private readonly WrapPanel _controls = new() { Margin = new Thickness(0, 0, 0, 6), Visibility = Visibility.Collapsed };
    private readonly Slider _position = new() { Minimum = 0, IsEnabled = false, Margin = new Thickness(0, 7, 0, 5) };
    private readonly Button _placeholder = new()
    {
        Content = "▶", FontSize = 30, Foreground = new SolidColorBrush(Color.FromRgb(23, 53, 46)),
        Background = new SolidColorBrush(Color.FromRgb(245, 197, 104)), BorderBrush = Brushes.Transparent,
        Width = 75, Height = 62, HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center
    };
    private readonly TextBlock _status = new() { Text = Ready, TextWrapping = TextWrapping.Wrap, FontSize = 12 };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private bool _opened;
    private bool _playing;
    private bool _syncing;
    private CancellationTokenSource? _transfer;
    private string? _localVideo;
    private readonly OfflineVideo? _offline;

    internal DocumentVideo(Block block, Func<Uri, CancellationToken, Task<string>>? download = null, byte[]? embedded = null)
    {
        MaxWidth = 720;
        _embedded = embedded;
        _source = embedded is null ? new Uri(block.Url!, UriKind.Absolute) : null;
        AutomationProperties.SetName(_media, block.Title);
        AutomationProperties.SetName(_placeholder, UiText.Get("PlayVideo"));
        AutomationProperties.SetName(_position, UiText.Get("VideoPosition"));
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        Children.Add(new TextBlock { Text = block.Title, FontWeight = FontWeights.SemiBold, FontSize = 18,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        var viewport = new Grid { Height = 248, ClipToBounds = true, MaxWidth = 720 };
        viewport.SizeChanged += (_, args) =>
        {
            if (args.WidthChanged) viewport.Height = Math.Clamp(args.NewSize.Width * 9 / 16, 120, 405);
        };
        viewport.Children.Add(_media);
        viewport.Children.Add(_placeholder);
        var background = block.Style?.Background is { } color ? (Color)ColorConverter.ConvertFromString(color) :
            Color.FromRgb(19, 32, 54);
        Children.Add(new Border { Background = new SolidColorBrush(background), Child = viewport,
            MaxWidth = 720, HorizontalAlignment = HorizontalAlignment.Stretch,
            CornerRadius = new CornerRadius(block.Style?.Radius ?? 8) });
        Children.Add(_position);
        _play.Margin = _restart.Margin = new Thickness(0, 0, 7, 0);
        _controls.Children.Add(_play);
        _controls.Children.Add(_restart);
        var mute = new CheckBox { Content = UiText.Get("Mute"), VerticalAlignment = VerticalAlignment.Center };
        mute.Checked += (_, _) => _media.IsMuted = true;
        mute.Unchecked += (_, _) => _media.IsMuted = false;
        _controls.Children.Add(mute);
        Children.Add(_controls);
        Children.Add(_status);
        if (block.OfflineBytes.HasValue)
        {
            _offline = new OfflineVideo(block, OfflineVideo.StorageDirectory);
            var save = new Button { Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
            string saveLabel = $"{UiText.Get("SaveOfflineVideo")} ({_offline.Size})";
            void RefreshLabel() => save.Content = _offline.SavedPath is null ? saveLabel : UiText.Get("PlayOfflineVideo");
            RefreshLabel();
            save.Click += async (_, _) =>
            {
                if (_offline.SavedPath is not null)
                {
                    if (!_playing) await ToggleAsync(download);
                    return;
                }
                using var pending = new CancellationTokenSource();
                void Cancel(object sender, RoutedEventArgs args) => pending.Cancel();
                Unloaded += Cancel;
                save.IsEnabled = false;
                try { await _offline.SaveAsync(pending.Token); }
                catch (Exception error) when (error is HttpRequestException or IOException or
                    InvalidDataException or UnauthorizedAccessException or OperationCanceledException)
                {
                    if (!pending.IsCancellationRequested) _status.Text = UiText.Get("OfflineVideoFailed");
                }
                finally
                {
                    Unloaded -= Cancel;
                    save.IsEnabled = true;
                    RefreshLabel();
                }
            };
            Children.Add(save);
        }
        if (!string.IsNullOrWhiteSpace(block.Text))
            Children.Add(new TextBlock { Text = block.Text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) });

        _play.Click += async (_, _) => await ToggleAsync(download);
        _placeholder.Click += async (_, _) => await ToggleAsync(download);
        _restart.Click += (_, _) => _media.Position = TimeSpan.Zero;
        _position.ValueChanged += (_, args) =>
        {
            if (!_syncing && _position.IsEnabled) _media.Position = TimeSpan.FromSeconds(args.NewValue);
        };
        _timer.Tick += (_, _) => UpdatePosition();
        _media.MediaOpened += (_, _) =>
        {
            if (_media.Source is null) return;
            _opened = true;
            SetPlaying(_playing);
            _placeholder.Visibility = Visibility.Collapsed;
            _controls.Visibility = Visibility.Visible;
            _restart.IsEnabled = true;
            if (_media.NaturalDuration.HasTimeSpan)
            {
                _position.Maximum = _media.NaturalDuration.TimeSpan.TotalSeconds;
                _position.IsEnabled = _position.Maximum > 0;
            }
            _status.Text = _playing ? UiText.Get("Playing") : UiText.Get("Paused");
            if (_playing)
            {
                _media.Play();
                _timer.Start();
            }
        };
        _media.MediaEnded += (_, _) =>
        {
            _media.Stop();
            SetPlaying(false);
            UpdatePosition();
            _status.Text = UiText.Get("VideoEnded");
        };
        _media.MediaFailed += (_, args) =>
        {
            if (_media.Source is not null)
                Reset(UiText.Format("VideoDecodeFailed", args.ErrorException.HResult.ToString("X8")));
        };
        IsVisibleChanged += (_, args) =>
        {
            if (args.NewValue is false && (_media.Source is not null || _transfer is not null)) Reset(Ready);
        };
        Unloaded += (_, _) => Reset(Ready);
    }

    private async Task ToggleAsync(Func<Uri, CancellationToken, Task<string>>? download)
    {
        if (_transfer is not null || _media.Source is not null && !_opened)
        {
            Reset(Ready);
            return;
        }
        if (_playing)
        {
            _media.Pause();
            SetPlaying(false);
            _status.Text = UiText.Get("Paused");
            return;
        }
        if (_media.Source is null)
        {
            await LoadAndPlayAsync(download);
            return;
        }
        _media.Play();
        SetPlaying(true);
        if (_position.IsEnabled) _timer.Start();
        _status.Text = UiText.Get("Playing");
    }

    private async Task LoadAndPlayAsync(Func<Uri, CancellationToken, Task<string>>? download = null)
    {
        using var pending = new CancellationTokenSource();
        _transfer = pending;
        _play.Content = UiText.Get("CancelLoad");
        _placeholder.Content = "×";
        AutomationProperties.SetName(_placeholder, UiText.Get("CancelVideoLoad"));
        _status.Text = UiText.Get(_embedded is null ? "DownloadingVideo" : "OpeningVideo");
        try
        {
            string? saved = _offline?.SavedPath;
            string path = saved ?? await (_embedded is { } content ? OfflineVideo.StageEmbeddedAsync(content, Path.GetTempPath(), pending.Token) :
                download is null ? VideoTransfer.DownloadAsync(_source!, pending.Token) : download(_source!, pending.Token));
            if (pending.IsCancellationRequested)
            {
                if (saved is null) VideoTransfer.Delete(path);
                return;
            }
            _localVideo = saved is null ? path : null;
            _media.Source = new Uri(path);
            _playing = true;
            _status.Text = UiText.Get("OpeningVideo");
            _media.Play();
        }
        catch (Exception error) when (error is HttpRequestException or IOException or InvalidDataException or
            UnauthorizedAccessException or OperationCanceledException)
        {
            if (!pending.IsCancellationRequested)
                Reset(error is OperationCanceledException ? UiText.Get("DownloadTimedOut") :
                    UiText.Format("VideoDownloadFailed", error.Message));
        }
        finally
        {
            if (ReferenceEquals(_transfer, pending)) _transfer = null;
        }
    }

    private void SetPlaying(bool playing)
    {
        _playing = playing;
        _play.Content = playing ? UiText.Get("Pause") : UiText.Get("Play");
        _placeholder.Content = playing ? "Ⅱ" : "▶";
        AutomationProperties.SetName(_placeholder, playing ? UiText.Get("PauseVideo") : UiText.Get("PlayVideo"));
        if (!playing) _timer.Stop();
    }

    private void UpdatePosition()
    {
        if (!_position.IsEnabled) return;
        _syncing = true;
        _position.Value = _media.Position.TotalSeconds;
        _syncing = false;
    }

    private void Reset(string message)
    {
        _transfer?.Cancel();
        _transfer = null;
        _opened = false;
        SetPlaying(false);
        _position.IsEnabled = false;
        _position.Value = 0;
        _restart.IsEnabled = false;
        _media.Close();
        _media.Source = null;
        VideoTransfer.Delete(_localVideo);
        _localVideo = null;
        _controls.Visibility = Visibility.Collapsed;
        _placeholder.Visibility = Visibility.Visible;
        _status.Text = message;
    }
}
