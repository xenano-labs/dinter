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
    private readonly StackPanel _headers = new() { Orientation = Orientation.Horizontal, Spacing = 6 };
    private readonly ContentControl _reader = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Stretch };
    private readonly Button _newTab;
    private Tab _active = null!;
    private bool _disposed;

    internal ReaderWorkspace(Func<ReaderView> createReader)
    {
        _createReader = createReader;
        _newTab = Button("+", UiText.Get("NewDocumentTab"), NewTab);
        var bar = new DockPanel { Background = Brush.Parse("#F5F6F1"), Margin = new Thickness(10, 4) };
        DockPanel.SetDock(_newTab, Dock.Right);
        _newTab.Margin = new Thickness(6, 0, 0, 0);
        bar.Children.Add(_newTab);
        bar.Children.Add(new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            Content = _headers
        });
        DockPanel.SetDock(bar, Dock.Top);
        Content = new DockPanel { Children = { bar, _reader } };
        AddTab();
        AddHandler(KeyDownEvent, WorkspaceKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        ReaderLanguage.Current.PropertyChanged += LanguageChanged;
    }

    internal Task OpenFileAsync(IStorageFile file) => OpenAsync(file.Path.ToString(), file.Name,
        reader => reader.OpenFileAsync(file), file.Dispose);

    internal Task OpenPathAsync(string path)
    {
        string fullPath = Path.GetFullPath(path);
        'string identity = OperatingSystem.IsWindows()
            ? new Uri(fullPath).AbsoluteUri
            : new UriBuilder(Uri.UriSchemeFile, string.Empty) { Path = fullPath }.Uri.AbsoluteUri;
        return OpenAsync(identity, Path.GetFileName(fullPath), reader => reader.OpenPathAsync(fullPath));'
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
        if (await load(target.View)) return;
        target.Identity = null;
        target.Name = null;
        if (!_disposed) ShowTabs();
    }

    private Tab AddTab()
    {
        var reader = _createReader();
        reader.OpenInWorkspace = OpenFileAsync;
        var tab = new Tab(reader);
        _tabs.Add(tab);
        Select(tab);
        return tab;
    }

    private void NewTab()
    {
        if (_tabs.Find(tab => tab.Identity is null) is { } empty) Select(empty);
        else AddTab();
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
        _headers.Children.Clear();
        SetLabel(_newTab, UiText.Get("NewDocumentTab"));
        foreach (Tab tab in _tabs)
        {
            string title = tab.Name ?? UiText.Get("NewDocumentTab");
            var caption = new TextBlock { Text = title, MaxWidth = 155, TextTrimming = TextTrimming.CharacterEllipsis };
            var select = Button(caption, title, () => Select(tab));
            if (ReferenceEquals(_active, tab)) select.Classes.Add("primary");
            var close = Button("×", UiText.Get("CloseDocumentTab"), () => Close(tab));
            close.Padding = new Thickness(7, 4);
            _headers.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2,
                Children = { select, close } });
            if (ReferenceEquals(_active, tab))
                Avalonia.Threading.Dispatcher.UIThread.Post(() => select.BringIntoView(), Avalonia.Threading.DispatcherPriority.Loaded);
        }
    }

    private static Button Button(object label, string description, Action action)
    {
        var button = new Button { Content = label };
        button.Classes.Add("reader");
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
        bool shortcut = args.KeyModifiers == KeyModifiers.Control ||
            (OperatingSystem.IsMacOS() && args.KeyModifiers == KeyModifiers.Meta);
        if (shortcut && args.Key == Key.T) NewTab();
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
        foreach (Tab tab in _tabs) tab.View.Dispose();
    }
}
