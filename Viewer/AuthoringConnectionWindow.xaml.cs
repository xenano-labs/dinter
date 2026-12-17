using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Documentos.Viewer;

public partial class AuthoringConnectionWindow : Window
{
    private static IReadOnlyList<AuthoringServiceOption> Providers => AuthoringProviderSession.Services;

    private readonly AuthoringConnection _connection;
    private CancellationTokenSource? _pending;
    private CloudAuthoringProvider? _cloudCatalog;
    private IReadOnlyList<AuthoringModel> _models = [];
    private bool _ready;
    private bool _closed;
    private bool _hasStoredKey;

    internal AuthoringConnectionWindow(AuthoringConnection connection)
    {
        _connection = connection;
        InitializeComponent();
        Provider.ItemsSource = Providers;
        Provider.SelectedItem = Providers.First(option => option.Cloud == connection.Choice?.Service);
        _ready = true;
        UpdateProvider();
        if (connection.Choice is { } choice)
            ShowModels(connection.Models, choice.Model);
    }

    private AuthoringServiceOption SelectedProvider => (AuthoringServiceOption)Provider.SelectedItem;

    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        _pending?.Cancel();
        ApiKey.Clear();
        base.OnClosed(e);
    }

    private void Provider_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || _closed || Provider.SelectedItem is null) return;
        ApiKey.Clear();
        UpdateProvider();
        if (_connection.Choice is { } choice && choice.Service == SelectedProvider.Cloud)
            ShowModels(_connection.Models, choice.Model);
    }

    private void UpdateProvider()
    {
        ClearModels();
        bool cloud = SelectedProvider.Cloud is not null;
        Endpoint.Text = _connection.Choice is { } choice && choice.Service == SelectedProvider.Cloud
            ? choice.Endpoint : SelectedProvider.DefaultEndpoint;
        LocalSettings.Visibility = SelectedProvider.EditableEndpoint ? Visibility.Visible : Visibility.Collapsed;
        ForgetButton.Visibility = SelectedProvider.RememberKey ? Visibility.Visible : Visibility.Collapsed;
        CloudSettings.Visibility = cloud ? Visibility.Visible : Visibility.Collapsed;
        _hasStoredKey = false;
        SetStatus(SelectedProvider.SessionOnly ? "" : SelectedProvider.Hint);
        if (SelectedProvider.RememberKey && SelectedProvider.Cloud is { } service)
        {
            try { _hasStoredKey = AuthoringCredentials.HasSavedKey(service); }
            catch (IOException error) { SetStatus(error.Message, error: true); }
        }
        UpdateCredentialHint();
    }

    private void UpdateCredentialHint()
    {
        CredentialHint.Text = SelectedProvider.SessionOnly ? SelectedProvider.Hint : UiText.Get(_hasStoredKey ? "AuthoringStoredKey" : "AuthoringStoreKeyHint");
        ForgetButton.IsEnabled = _hasStoredKey && _pending is null;
    }

    private void ConnectionInput_Changed(object sender, RoutedEventArgs e)
    {
        if (!_ready || _closed) return;
        if (sender == Endpoint && SelectedProvider.SessionOnly) ApiKey.Clear();
        ClearModels();
    }

    private void ClearModels()
    {
        _cloudCatalog = null;
        ShowModels([], null);
    }

    private void ShowModels(IReadOnlyList<AuthoringModel> models, string? selected)
    {
        _models = models;
        var choices = new[] { new AuthoringModel("", UiText.Get("AuthoringAutomatic")) }.Concat(models).ToArray();
        Model.ItemsSource = choices;
        Model.SelectedItem = choices.FirstOrDefault(item => item.Id == selected) ?? choices[0];
    }

    private async void LoadModels_Click(object sender, RoutedEventArgs e) => await RunAsync(connect: false);

    private async void Connect_Click(object sender, RoutedEventArgs e) => await RunAsync(connect: true);

    private async Task RunAsync(bool connect)
    {
        if (_pending is not null) return;
        using var pending = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        _pending = pending;
        SetBusy(true);
        SetStatus(UiText.Get(connect ? "AuthoringConnecting" : "AuthoringLoadingModels"));
        try
        {
            var option = SelectedProvider;
            string requested = (Model.SelectedItem as AuthoringModel)?.Id ?? "";
            string endpoint = option.EditableEndpoint ? Endpoint.Text.Trim() : "";
            string newKey = option.Cloud is null ? "" : ApiKey.Password.Trim();
            if (option.Cloud is { } service && (_cloudCatalog is null || !connect))
            {
                string key = option.RememberKey && newKey.Length == 0 ? AuthoringCredentials.Read(service) ?? "" : newKey;
                _cloudCatalog = new(service, key, endpoint: endpoint);
                try { ShowModels(await _cloudCatalog.ListModelsAsync(pending.Token), requested); }
                catch { _cloudCatalog = null; throw; }
            }
            else if (option.Cloud is null && (_models.Count == 0 || !connect))
                ShowModels(await OllamaAuthoringProvider.ListModelsAsync(endpoint, pending.Token), requested);

            pending.Token.ThrowIfCancellationRequested();
            if (_models.Count == 0) throw new InvalidDataException(UiText.Get(option.Cloud is null ? "AuthoringNoOllamaModels" : "AuthoringNoCloudModels"));
            if (!connect)
            {
                SetStatus(UiText.Format("AuthoringModelsLoaded", _models.Count));
                return;
            }

            if (requested.Length > 0 && !_models.Any(item => item.Id == requested))
                throw new AuthoringModelUnsupportedException();
            string? selected = (Model.SelectedItem as AuthoringModel)?.Id;
            if (option.Cloud is { } hosted)
            {
                string id = string.IsNullOrEmpty(selected) ? _models[0].Id : selected;
                await _connection.ConnectAsync(new(option.DisplayName(endpoint), endpoint, id, hosted), _cloudCatalog!.WithModel(id), pending.Token,
                    _models, !option.RememberKey || newKey.Length == 0 ? null : () => AuthoringCredentials.Save(hosted, newKey));
            }
            else
            {
                var candidates = string.IsNullOrEmpty(selected) ? _models : _models.Where(item => item.Id == selected);
                foreach (var item in candidates)
                {
                    try
                    {
                        await _connection.ConnectAsync(new(option.Name, endpoint, item.Id), new OllamaAuthoringProvider(endpoint, item.Id),
                            pending.Token, _models);
                        if (!_closed) DialogResult = true;
                        return;
                    }
                    catch (AuthoringModelUnsupportedException) when (string.IsNullOrEmpty(selected)) { }
                }
                throw new AuthoringModelUnsupportedException();
            }
            if (!_closed) DialogResult = true;
        }
        catch (OperationCanceledException) { SetStatus(UiText.Get("AuthoringConnectCancelled"), error: true); }
        catch (Exception error) when (error is IOException or InvalidDataException or HttpRequestException or JsonException or
            KeyNotFoundException or InvalidOperationException or ArgumentException or Win32Exception)
        {
            SetStatus(error.Message, error: true);
        }
        finally
        {
            _pending = null;
            if (!_closed) SetBusy(false);
        }
    }

    private void Forget_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedProvider.Cloud is not { } service) return;
        try
        {
            AuthoringCredentials.Delete(service);
            _connection.Forget(service);
            ApiKey.Clear();
            UpdateProvider();
        }
        catch (IOException error) { SetStatus(error.Message, error: true); }
    }

    private void SetBusy(bool busy)
    {
        Provider.IsEnabled = Endpoint.IsEnabled = ApiKey.IsEnabled = Model.IsEnabled = RefreshButton.IsEnabled = ConnectButton.IsEnabled = !busy;
        UpdateCredentialHint();
    }

    private void SetStatus(string message, bool error = false)
    {
        if (_closed) return;
        Status.Foreground = error ? Brushes.DarkRed : (Brush)FindResource("Muted");
        Status.Text = message;
    }
}
