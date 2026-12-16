using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Documentos;
using static Dinter.Portable.EditorControls;

namespace Dinter.Portable;

internal sealed class ProviderSettingsView : UserControl, IDisposable
{
    private readonly AuthoringProviderSession _connection;
    private readonly Action _close;
    private readonly StackPanel _form;
    private readonly TextBlock _status = Label("");
    private readonly Button _back = new() { Content = UiText.Get("Close") };
    private CancellationTokenSource? _pending;

    internal ProviderSettingsView(AuthoringProviderSession connection, Action close)
    {
        _connection = connection;
        _close = close;
        _form = BuildForm();
        _back.Classes.Add("reader");
        _back.Click += (_, _) => Close();
        var body = Form();
        body.Children.Add(_back);
        body.Children.Add(_status);
        body.Children.Add(_form);
        Content = new ScrollViewer { Content = body, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    }

    internal bool HasProviderSelectors()
    {
        var selectors = _form.Children.OfType<ComboBox>().ToArray();
        return selectors.Length == 2 && selectors[0].ItemCount == AuthoringProviderSession.Services.Count &&
            selectors[1].SelectedIndex >= 0;
    }

    internal void Close() => _close();

    private StackPanel BuildForm()
    {
        var panel = Form();
        var options = AuthoringProviderSession.Services;
        int selected = Math.Max(0, Array.IndexOf(options.ToArray(), _connection.Service));
        var provider = Select(panel, "AuthoringProviderLabel", options.Select(item => item.Name).ToArray(), selected);
        var endpointGroup = Form();
        var endpoint = Field(endpointGroup, "AuthoringEndpointLabel", _connection.Endpoint);
        var localHint = Label(UiText.Get("AuthoringSecureEndpoint"));
        endpointGroup.Children.Add(localHint);
        panel.Children.Add(endpointGroup);
        var keyGroup = Form();
        var key = Field(keyGroup, "AuthoringApiKeyLabel", "");
        key.PasswordChar = '●';
        var keyHint = Label("");
        keyGroup.Children.Add(keyHint);
        panel.Children.Add(keyGroup);
        var model = Select(panel, "AuthoringModelLabel", [UiText.Get("AuthoringAutomatic")], 0);
        IReadOnlyList<AuthoringModel> models = [];
        void SetModels(IReadOnlyList<AuthoringModel> available, string? selected)
        {
            models = available;
            model.ItemsSource = new[] { UiText.Get("AuthoringAutomatic") }.Concat(models.Select(item => item.Label)).ToArray();
            model.SelectedIndex = Array.FindIndex(models.ToArray(), item => item.Id == selected) + 1;
        }
        var forget = Button("AuthoringForgetKey", async () =>
        {
            await _connection.ForgetAsync(options[provider.SelectedIndex].Cloud!.Value, _pending!.Token);
            key.Text = "";
            SetModels([], null);
            _status.Text = UiText.Get("AuthoringDisconnected");
        });
        keyGroup.Children.Add(forget);
        void Update()
        {
            var service = options[provider.SelectedIndex];
            bool cloud = service.Cloud is not null;
            endpointGroup.IsVisible = service.EditableEndpoint;
            endpoint.Text = service == _connection.Service ? _connection.Endpoint : service.DefaultEndpoint;
            keyHint.Text = service.SessionOnly ? service.Hint : UiText.Get("AuthoringKeyStoreHint");
            forget.IsVisible = service.RememberKey;
            _status.Text = "";
            localHint.IsVisible = !cloud;
            keyGroup.IsVisible = cloud;
            key.Text = "";
            if (service == _connection.Service && _connection.SelectedModel is { } saved) SetModels([saved], saved.Id);
            else SetModels([], null);
        }
        provider.SelectionChanged += (_, _) => Update();
        endpoint.PropertyChanged += (_, args) =>
        {
            if (args.Property != TextBox.TextProperty) return;
            key.Text = "";
            SetModels([], null);
        };
        key.PropertyChanged += (_, args) =>
        {
            if (args.Property == TextBox.TextProperty) SetModels([], null);
        };
        Update();

        async Task Configure(bool connect)
        {
            string requested = model.SelectedIndex > 0 ? models[model.SelectedIndex - 1].Id : "";
            _pending!.CancelAfter(TimeSpan.FromMinutes(3));
            _status.Text = UiText.Get(connect ? "AuthoringConnecting" : "AuthoringLoadingModels");
            models = await _connection.ConfigureAsync(options[provider.SelectedIndex], endpoint.Text?.Trim() ?? "",
                key.Text?.Trim() ?? "", requested, connect, _pending.Token);
            if (connect)
            {
                key.Text = "";
                _close();
                return;
            }
            SetModels(models, requested);
            _status.Text = UiText.Format("AuthoringModelsLoaded", models.Count);
        }
        var tools = new WrapPanel();
        tools.Children.Add(Button("AuthoringLoadModels", () => Configure(false)));
        tools.Children.Add(Button("AuthoringConnectButton", () => Configure(true), primary: true));
        panel.Children.Add(tools);
        return panel;
    }

    private Button Button(string key, Func<Task> configure, bool primary = false)
    {
        var button = new Button { Content = UiText.Get(key) };
        button.Classes.Add("reader");
        if (primary) button.Classes.Add("primary");
        button.Click += async (_, _) =>
        {
            if (_pending is not null) return;
            using var pending = new CancellationTokenSource();
            _pending = pending;
            _form.IsEnabled = false;
            try { await configure(); }
            catch (OperationCanceledException) { _status.Text = UiText.Get("AuthoringConnectCancelled"); }
            catch (Exception error) when (EditorView.IsEditorError(error)) { _status.Text = error.Message; }
            finally
            {
                _pending = null;
                _form.IsEnabled = true;
            }
        };
        return button;
    }

    public void Dispose() => _pending?.Cancel();
}
