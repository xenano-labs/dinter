using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace Documentos.Viewer;

public partial class AuthoringConnectionWindow : Window
{
    private readonly AuthoringConnection _connection;
    private CancellationTokenSource? _pending;
    private bool _closed;

    internal AuthoringConnectionWindow(AuthoringConnection connection)
    {
        _connection = connection;
        InitializeComponent();
        Endpoint.Text = connection.Choice?.Endpoint ?? "http://127.0.0.1:11434";
        Model.Text = connection.Choice?.Model ?? "";
        Status.Text = UiText.Get("AuthoringLocalModelHint");
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        _pending?.Cancel();
        base.OnClosed(e);
    }

    private async void Connect_Click(object sender, RoutedEventArgs e)
    {
        if (_pending is not null) return;
        Status.Foreground = (Brush)FindResource("Muted");
        Status.Text = UiText.Get("AuthoringConnecting");
        Endpoint.IsEnabled = Model.IsEnabled = ConnectButton.IsEnabled = false;
        using var pending = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        _pending = pending;
        try
        {
            var choice = new AuthoringProviderChoice("Ollama", Endpoint.Text, Model.Text);
            var provider = new OllamaAuthoringProvider(choice.Endpoint, choice.Model);
            await _connection.ConnectAsync(choice, provider, pending.Token);
            _pending = null;
            if (!_closed) DialogResult = true;
        }
        catch (OperationCanceledException) { ShowError(UiText.Get("AuthoringConnectCancelled")); }
        catch (Exception error) when (error is IOException or InvalidDataException or HttpRequestException or
            JsonException or InvalidOperationException or ArgumentException or Win32Exception) { ShowError(error.Message); }
        finally
        {
            _pending = null;
            if (!_closed) Endpoint.IsEnabled = Model.IsEnabled = ConnectButton.IsEnabled = true;
        }
    }

    private void ShowError(string message)
    {
        if (_closed) return;
        Status.Foreground = Brushes.DarkRed;
        Status.Text = message;
    }
}
