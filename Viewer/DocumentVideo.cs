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
    private readonly Uri _source;
    private readonly MediaElement _media = new()
    {
        LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close, Stretch = Stretch.Uniform
    };
    private readonly Button _play = new() { Content = UiText.Get("Play") };
    private readonly Button _restart = new() { Content = UiText.Get("Restart"), IsEnabled = false };
    private readonly Slider _position = new() { Minimum = 0, IsEnabled = false, Margin = new Thickness(0, 7, 0, 5) };
    private readonly Button _placeholder = new()
    {
        Content = "▶", FontSize = 34, Foreground = Brushes.White,
        Background = new SolidColorBrush(Color.FromRgb(37, 76, 115)), BorderBrush = Brushes.Transparent,
        Width = 75, Height = 62, HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center
    };
    private readonly TextBlock _status = new() { Text = Ready, TextWrapping = TextWrapping.Wrap, FontSize = 12 };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private bool _playing;
    private bool _syncing;
    private CancellationTokenSource? _transfer;
    private string? _localVideo;

    internal DocumentVideo(Block block)
    {
        _source = new Uri(block.Url!, UriKind.Absolute);
        AutomationProperties.SetName(_media, block.Title);
        AutomationProperties.SetName(_placeholder, UiText.Get("PlayVideo"));
        AutomationProperties.SetName(_position, UiText.Get("VideoPosition"));
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        Children.Add(new TextBlock { Text = block.Title, FontWeight = FontWeights.SemiBold, FontSize = 18,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        var viewport = new Grid { Height = 248, ClipToBounds = true };
        viewport.Children.Add(_media);
        viewport.Children.Add(_placeholder);
        var background = block.Style?.Background is { } color ? (Color)ColorConverter.ConvertFromString(color) :
            Color.FromRgb(19, 32, 54);
        Children.Add(new Border { Background = new SolidColorBrush(background), Child = viewport,
            CornerRadius = new CornerRadius(block.Style?.Radius ?? 4) });
        Children.Add(_position);
        var controls = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        _play.Margin = _restart.Margin = new Thickness(0, 0, 7, 0);
        controls.Children.Add(_play);
        controls.Children.Add(_restart);
        var mute = new CheckBox { Content = UiText.Get("Mute"), VerticalAlignment = VerticalAlignment.Center };
        mute.Checked += (_, _) => _media.IsMuted = true;
        mute.Unchecked += (_, _) => _media.IsMuted = false;
        controls.Children.Add(mute);
        Children.Add(controls);
        Children.Add(_status);
        if (!string.IsNullOrWhiteSpace(block.Text))
            Children.Add(new TextBlock { Text = block.Text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) });

        _play.Click += async (_, _) => await ToggleAsync();
        _placeholder.Click += async (_, _) => await ToggleAsync();
        _restart.Click += (_, _) => _media.Position = TimeSpan.Zero;
        _position.ValueChanged += (_, args) =>
        {
            if (!_syncing && _position.IsEnabled) _media.Position = TimeSpan.FromSeconds(args.NewValue);
        };
        _timer.Tick += (_, _) => UpdatePosition();
        _media.MediaOpened += (_, _) =>
        {
            _placeholder.Visibility = Visibility.Collapsed;
            _restart.IsEnabled = true;
            if (_media.NaturalDuration.HasTimeSpan)
            {
                _position.Maximum = _media.NaturalDuration.TimeSpan.TotalSeconds;
                _position.IsEnabled = _position.Maximum > 0;
            }
            _status.Text = _playing ? UiText.Get("Playing") : UiText.Get("Paused");
            if (_playing) _timer.Start();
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
                Reset($"Windows recibió el vídeo pero no pudo decodificarlo. Código: 0x{args.ErrorException.HResult:X8}.");
        };
        IsVisibleChanged += (_, args) =>
        {
            if (args.NewValue is false && (_media.Source is not null || _transfer is not null)) Reset(Ready);
        };
        Unloaded += (_, _) => Reset(Ready);
    }

    private async Task ToggleAsync()
    {
        if (_transfer is not null)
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
            await LoadAndPlayAsync();
            return;
        }
        _media.Play();
        SetPlaying(true);
        if (_position.IsEnabled) _timer.Start();
        _status.Text = UiText.Get("Playing");
    }

    internal Task StartPlaybackAsync(Func<Uri, CancellationToken, Task<string>>? download = null) =>
        LoadAndPlayAsync(download);

    private async Task LoadAndPlayAsync(Func<Uri, CancellationToken, Task<string>>? download = null)
    {
        using var pending = new CancellationTokenSource();
        _transfer = pending;
        _play.Content = UiText.Get("CancelLoad");
        _placeholder.Content = "×";
        AutomationProperties.SetName(_placeholder, UiText.Get("CancelVideoLoad"));
        _status.Text = UiText.Get("DownloadingVideo");
        try
        {
            string path = await (download is null
                ? VideoTransfer.DownloadAsync(_source, pending.Token)
                : download(_source, pending.Token));
            if (pending.IsCancellationRequested)
            {
                VideoTransfer.Delete(path);
                return;
            }
            _localVideo = path;
            _media.Source = new Uri(path);
            SetPlaying(true);
            _status.Text = UiText.Get("OpeningVideo");
            _media.Play();
        }
        catch (Exception error) when (error is HttpRequestException or IOException or InvalidDataException or
            UnauthorizedAccessException or OperationCanceledException)
        {
            if (!pending.IsCancellationRequested)
                Reset(error is OperationCanceledException ? UiText.Get("DownloadTimedOut") :
                    $"No se pudo descargar el vídeo. {error.Message}");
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
        SetPlaying(false);
        _position.IsEnabled = false;
        _position.Value = 0;
        _restart.IsEnabled = false;
        _media.Close();
        _media.Source = null;
        VideoTransfer.Delete(_localVideo);
        _localVideo = null;
        _placeholder.Visibility = Visibility.Visible;
        _status.Text = message;
    }
}
