using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Documentos;

namespace Dinter.Portable;

internal sealed class ReaderWorkspace : UserControl, IDisposable
{
    private sealed class Tab(ReaderView view)
    {
        internal ReaderView View { get; } = view;
        internal string? Identity { get; set; }
        internal string? Name { get; set; }
    }

    private readonly Func<ReaderView> _createReader;
    private readonly List<Tab> _tabs = [];
    private readonly StackPanel _headers = new() { Orientation = Orientation.Horizontal, Spacing = 2 };
    private readonly ContentControl _reader = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Stretch };
    private readonly Button _newTab;
    private readonly Grid _tabBar;
    private readonly Button? _edit;
    private readonly Button? _provider;
    private readonly DockPanel _workspace;
    private readonly ContentControl _surface = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Stretch };
    private ProviderSettingsView? _settings;
    private EditorView? _editor;
    private Tab _active = null!;
    private bool _disposed;

    internal ReaderWorkspace(Func<ReaderView> createReader, IAuthoringKeyStore? keys, Func<string, Task<bool>>? export)
    {
        _createReader = createReader;
        _newTab = TabButton("+", UiText.Get("NewDocumentTab"), () => AddTab());
        _newTab.FontSize = 17;
        _newTab.Margin = new Thickness(3, 0, 0, 0);
        var strip = new StackPanel
        {
            Orientation = Orientation.Horizontal, Margin = new Thickness(10, 4, 10, 0),
            Children = { _headers, _newTab }
        };
        if (keys is not null)
        {
            var connection = new AuthoringProviderSession(keys, profiles: AuthoringProviderProfileStore.Local);
            _edit = TabButton(UiText.Get("AuthoringEditor"), UiText.Get("AuthoringEditor"), () => OpenEditor(connection, export));
            _provider = TabButton(UiText.Get("AuthoringProviderAccess"), UiText.Get("AuthoringProviderAccess"),
                () => OpenProviderSettings(connection));
            _provider.Classes.Add("reader");
            _provider.HorizontalAlignment = HorizontalAlignment.Right;
            _provider.Margin = new Thickness(10, 4);
        }
        var bar = _tabBar = new Grid { Background = Brush.Parse("#F5F6F1") };
        bar.Children.Add(new Border { BorderBrush = Brush.Parse("#D5E0DB"), BorderThickness = new Thickness(0, 0, 0, 1) });
        bar.Children.Add(new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            Content = strip
        });
        DockPanel.SetDock(bar, Dock.Top);
        _workspace = new DockPanel { Children = { bar, _reader } };
        _surface.Content = _workspace;
        if (_provider is null) Content = _surface;
        else
        {
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                Children = { _edit!, _provider } };
            var toolbar = new Border { Background = Brush.Parse("#F5F6F1"), Child = actions };
            DockPanel.SetDock(toolbar, Dock.Top);
            Content = new DockPanel { Children = { toolbar, _surface } };
        }
        AddTab();
        AddHandler(KeyDownEvent, WorkspaceKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        ReaderLanguage.Current.PropertyChanged += LanguageChanged;
    }

    private void OpenEditor(AuthoringProviderSession connection, Func<string, Task<bool>>? export)
    {
        if (_editor is not null || _settings is not null) return;
        _active.View.SuspendPlayback();
        _editor = new EditorView(connection, _createReader, export, _active.View.Publication, () =>
        {
            _editor?.Dispose();
            _editor = null;
            ShowTabs();
            _surface.Content = _workspace;
        });
        _surface.Content = _editor;
        ShowTabs();
    }

    private void OpenProviderSettings(AuthoringProviderSession connection)
    {
        if (_settings is not null) return;
        void Open()
        {
            var previous = _surface.Content;
            _active.View.SuspendPlayback();
            _settings = new ProviderSettingsView(connection, () =>
            {
                _settings?.Dispose();
                _settings = null;
                _surface.Content = previous;
                _editor?.RefreshProvider();
            });
            _surface.Content = _settings;
        }
        if (_editor is { } editor) editor.OpenProviderSettingsWhenIdle(Open);
        else Open();
    }

    internal void VerifyEditor(string path)
    {
        VerifyProviderSettings();
        _edit?.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        if (_editor is not { } editor) throw new InvalidOperationException("The editor entry point is missing.");
        VerifyProviderSettings();
        editor.VerifyEditing(path);
    }

    private void VerifyProviderSettings()
    {
        _provider?.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        if (_settings is not { } settings || !settings.HasProviderSelectors())
            throw new InvalidOperationException("The global provider settings are unavailable.");
        settings.Close();
    }

    internal Task OpenFileAsync(IStorageFile file) => OpenAsync(file.Path.ToString(), file.Name,
        reader => reader.OpenFileAsync(file), file.Dispose);

    internal Task OpenPathAsync(string path)
    {
        string fullPath = Path.GetFullPath(path);
        string identity = OperatingSystem.IsWindows()
            ? new Uri(fullPath).AbsoluteUri
            : new UriBuilder(Uri.UriSchemeFile, string.Empty) { Path = fullPath }.Uri.AbsoluteUri;
        return OpenAsync(identity, Path.GetFileName(fullPath), reader => reader.OpenPathAsync(fullPath));
    }

    private async Task OpenAsync(string identity, string name, Func<ReaderView, Task<bool>> load, Action? discard = null)
    {
        if (_disposed) { discard?.Invoke(); return; }
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (_tabs.Find(tab => string.Equals(tab.Identity, identity, comparison)) is { } existing)
        {
            discard?.Invoke();
            Select(existing);
            return;
        }

        Tab target = _active.Identity is null ? _active : AddTab();
        target.Identity = identity;
        target.Name = name;
        ShowTabs();
        if (await load(target.View)) { ShowTabs(); return; }
        target.Identity = null;
        target.Name = null;
        if (!_disposed) ShowTabs();
    }

    private Tab AddTab()
    {
        var reader = _createReader();
        reader.OpenInWorkspace = OpenFileAsync;
        reader.ChromeChanged = ShowTabs;
        if (_edit != null) reader.EditAction = () => _edit.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        var tab = new Tab(reader);
        reader.CloseAction = () => Close(tab);
        _tabs.Add(tab);
        Select(tab);
        return tab;
    }

    private void Select(Tab tab)
    {
        if (!ReferenceEquals(_active, tab))
        {
            _active?.View.SuspendPlayback();
            _active = tab;
            _reader.Content = tab.View;
        }
        ShowTabs();
    }

    private void Close(Tab tab)
    {
        int index = _tabs.IndexOf(tab);
        if (index < 0) return;
        _tabs.RemoveAt(index);
        tab.View.Dispose();
        if (_tabs.Count == 0) AddTab();
        else if (ReferenceEquals(_active, tab)) Select(_tabs[Math.Min(index, _tabs.Count - 1)]);
        else ShowTabs();
    }

    private void LanguageChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(ReaderLanguage.Code)) ShowTabs();
    }

    private void ShowTabs()
    {
        _tabBar.IsVisible = !_active.View.FocusedReading && (_tabs.Count > 1 || _active.View.Publication == null);
        if (_edit != null) _edit.IsVisible = _editor == null && _active.View.Publication == null;
        if (_provider != null) _provider.IsVisible = _editor != null;
        _headers.Children.Clear();
        SetLabel(_newTab, UiText.Get("NewDocumentTab"));
        if (_edit is not null)
        {
            _edit.Content = UiText.Get("AuthoringEditor");
            SetLabel(_edit, UiText.Get("AuthoringEditor"));
        }
        if (_provider is not null)
        {
            _provider.Content = UiText.Get("AuthoringProviderAccess");
            SetLabel(_provider, UiText.Get("AuthoringProviderAccess"));
        }
        foreach (Tab tab in _tabs)
        {
            string title = tab.Name ?? UiText.Get("NewDocumentTab");
            bool selected = ReferenceEquals(_active, tab);
            var caption = new TextBlock { Text = title, MinWidth = 75, MaxWidth = 155,
                TextTrimming = TextTrimming.CharacterEllipsis };
            var select = TabButton(caption, title, () => Select(tab));
            select.Foreground = Brush.Parse(selected ? "#17352E" : "#49645B");
            var close = TabButton("×", UiText.Format("CloseNamedTab", title), () => Close(tab));
            close.Margin = new Thickness(0, 0, 3, 0);
            var tabHeader = new Border
            {
                Background = selected ? Brushes.White : Brushes.Transparent,
                BorderBrush = selected ? Brush.Parse("#D5E0DB") : Brushes.Transparent,
                BorderThickness = new Thickness(1, 1, 1, 0),
                CornerRadius = new CornerRadius(7, 7, 0, 0),
                Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { select, close } }
            };
            _headers.Children.Add(tabHeader);
            if (selected)
                Avalonia.Threading.Dispatcher.UIThread.Post(() => tabHeader.BringIntoView(), Avalonia.Threading.DispatcherPriority.Loaded);
        }
    }

    private static Button TabButton(object label, string description, Action action)
    {
        var button = new Button { Content = label, Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            MinHeight = 38, Padding = new Thickness(8, 3), VerticalContentAlignment = VerticalAlignment.Center };
        SetLabel(button, description);
        button.Click += (_, _) => action();
        return button;
    }

    private static void SetLabel(Button button, string description)
    {
        Avalonia.Automation.AutomationProperties.SetName(button, description);
        ToolTip.SetTip(button, description);
    }

    private void WorkspaceKeyDown(object? sender, KeyEventArgs args)
    {
        if (_editor is not null || _settings is not null) return;
        bool shortcut = args.KeyModifiers == KeyModifiers.Control ||
            (OperatingSystem.IsMacOS() && args.KeyModifiers == KeyModifiers.Meta);
        if (shortcut && args.Key == Key.T) AddTab();
        else if (shortcut && args.Key == Key.W) Close(_active);
        else if (args.Key == Key.Tab && (args.KeyModifiers == KeyModifiers.Control ||
            args.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift)))
        {
            int direction = args.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1;
            Select(_tabs[(_tabs.IndexOf(_active) + direction + _tabs.Count) % _tabs.Count]);
        }
        else return;

        args.Handled = true;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        ReaderLanguage.Current.PropertyChanged -= LanguageChanged;
        _settings?.Dispose();
        _editor?.Dispose();
        foreach (Tab tab in _tabs) tab.View.Dispose();
    }
}
