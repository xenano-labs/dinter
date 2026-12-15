using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace Documentos.Viewer;

public partial class MainWindow : Window
{
    private sealed class WorkspaceTab(TabItem item)
    {
        internal TabItem Item { get; } = item;
        internal DocumentView? Reader => Item.Content as DocumentView;
        internal AuthoringView? Editor => Item.Content as AuthoringView;
        internal string? Path { get; set; }
    }

    private readonly List<WorkspaceTab> _tabs = [];
    private readonly AuthoringConnection _authoring;
    private readonly Func<Window, bool> _showProviderSettings;
    private bool _providerSettingsRequested, _closed;

    public MainWindow() : this(new AuthoringConnection(AuthoringProviderProfileStore.Local)) { }

    internal MainWindow(AuthoringConnection authoring, Func<Window, bool>? showProviderSettings = null)
    {
        _authoring = authoring;
        _showProviderSettings = showProviderSettings ??
            (owner => new AuthoringConnectionWindow(_authoring) { Owner = owner }.ShowDialog() == true);
        InitializeComponent();
        CommandBindings.Add(new CommandBinding(ApplicationCommands.Open, async (_, _) =>
        {
            if (SelectedTab.Editor is { } editor) editor.PickDraft();
            else if (SelectedTab.Reader is { } reader) await reader.PickDocumentAsync();
        }));
        AddTab();
        Loaded += (_,_) => SyncStrip();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!e.Cancel && _tabs.Any(tab => tab.Editor is { } editor && !editor.ConfirmDiscard(this))) e.Cancel = true;
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        foreach (var tab in _tabs) (tab.Item.Content as IDisposable)?.Dispose();
        base.OnClosed(e);
    }

    private WorkspaceTab SelectedTab => _tabs[Documents.SelectedIndex];
    internal DocumentView ActiveView => SelectedTab.Reader!;
    internal int DocumentCount => _tabs.Count;
    internal Button ProviderButton => (Button)Documents.Template.FindName("ProviderButton", Documents);
    internal Button EditorButton => (Button)Documents.Template.FindName("EditorButton", Documents);

    private async void Provider_Click(object sender, RoutedEventArgs args) => await ShowProviderSettingsAsync();

    internal async Task<bool> ShowProviderSettingsAsync()
    {
        if (_providerSettingsRequested) return false;
        _providerSettingsRequested = true;
        try
        {
            while (!_closed)
            {
                var responses = _tabs.Select(tab => tab.Editor?.PendingResponse)
                    .OfType<Task>().Where(response => !response.IsCompleted).ToArray();
                if (responses.Length == 0) return _showProviderSettings(this);
                ProviderButton.ToolTip = UiText.Get("AuthoringProviderQueued");
                await Task.WhenAll(responses);
            }
            return false;
        }
        finally
        {
            if (!_closed) ProviderButton.ClearValue(ToolTipProperty);
            _providerSettingsRequested = false;
        }
    }

    internal async Task<bool> OpenDocumentAsync(string path)
    {
        string fullPath = Path.GetFullPath(path);
        if (_tabs.Find(tab => string.Equals(tab.Path, fullPath, StringComparison.OrdinalIgnoreCase)) is { } open)
        {
            Documents.SelectedItem = open.Item;
            return !open.Reader!.IsBusy;
        }

        WorkspaceTab target = SelectedTab.Reader is not null && SelectedTab.Path is null ? SelectedTab : AddTab();
        target.Path = fullPath;
        SetTabTitle(target.Item, Path.GetFileName(fullPath));
        if (await target.Reader!.OpenDocumentAsync(fullPath)) { SyncStrip(); return true; }

        target.Path = null;
        SetTabTitle(target.Item, null);
        return false;
    }

    private WorkspaceTab AddTab()
    {
        var view = new DocumentView { OpenInWorkspace = OpenDocumentAsync };
        view.EditDocument = () => Editor_Click(this, new RoutedEventArgs());
        view.ChromeChanged = SyncStrip;
        return AddTab(view, null, "NewDocumentTab");
    }

    private void Editor_Click(object sender, RoutedEventArgs args)
    {
        if (SelectedTab.Reader is not { IsBusy: false } reader) return;
        string? path = reader.DocumentPath;
        var editor = new AuthoringView(path, _authoring);
        AddTab(editor, path is null ? null : UiText.Format("AuthoringNamedTab", Path.GetFileName(path)), "AuthoringEditor");
    }

    private WorkspaceTab AddTab(FrameworkElement content, string? caption, string emptyTitle)
    {
        var item = new TabItem { Content = content, Style = (Style)FindResource("DocumentTab") };
        var tab = new WorkspaceTab(item);
        SetTabTitle(item, caption, emptyTitle);
        _tabs.Add(tab);
        Documents.Items.Add(item);
        Documents.SelectedItem = item;
        SyncStrip();
        return tab;
    }

    private void SetTabTitle(TabItem item, string? file, string emptyTitle = "NewDocumentTab")
    {
        var caption = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap, MinWidth = 96, MaxWidth = 210, VerticalAlignment = VerticalAlignment.Center };
        if (file is null)
        {
            item.ToolTip = null;
            var title = new Binding($"[{emptyTitle}]") { Source = ReaderLanguage.Current };
            caption.SetBinding(TextBlock.TextProperty, title);
            item.SetBinding(AutomationProperties.NameProperty, title);
        }
        else
        {
            caption.Text = file;
            item.ToolTip = file;
            AutomationProperties.SetName(item, file);
        }
        var close = new Button { Content = "×", Style = (Style)FindResource("DocumentTabAction"),
            Margin = new Thickness(4, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        close.SetBinding(ToolTipProperty, new Binding("[CloseDocumentTab]") { Source = ReaderLanguage.Current });
        close.SetBinding(AutomationProperties.NameProperty,
            new Binding("[CloseDocumentTab]") { Source = ReaderLanguage.Current });
        close.Click += (_, _) => CloseTab(item);
        item.Header = new StackPanel { Orientation = Orientation.Horizontal, Children = { caption, close } };
    }

    private void NewTab_Click(object sender, RoutedEventArgs args) => AddTab();

    internal void CloseActiveTab() => CloseTab(SelectedTab.Item);

    private void CloseTab(TabItem item)
    {
        int index = Documents.Items.IndexOf(item);
        WorkspaceTab tab = _tabs[index];
        if (tab.Editor is { } editor && !editor.ConfirmDiscard(this)) return;
        bool selected = ReferenceEquals(item, Documents.SelectedItem);
        (tab.Item.Content as IDisposable)?.Dispose();
        _tabs.RemoveAt(index);
        Documents.Items.RemoveAt(index);
        if (_tabs.Count == 0) AddTab();
        else if (selected) Documents.SelectedIndex = Math.Min(index, _tabs.Count - 1);
        SyncStrip();
    }

    internal void SwitchTab(int direction) =>
        Documents.SelectedIndex = (Documents.SelectedIndex + direction + _tabs.Count) % _tabs.Count;

    private void SyncStrip()
    {
        Documents.ApplyTemplate();
        if (Documents.Template?.FindName("TabStrip", Documents) is not Grid strip) return;
        var reader = Documents.SelectedContent as DocumentView;
        bool reading = reader?.DocumentPath != null;
        ProviderButton.Visibility = Documents.SelectedContent is AuthoringView ? Visibility.Visible : Visibility.Collapsed;
        EditorButton.Visibility = reader != null && !reading ? Visibility.Visible : Visibility.Collapsed;
        strip.Visibility = reading && (reader!.FocusedReading || Documents.Items.Count == 1)
            ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Documents_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (ReferenceEquals(args.Source, Documents) && Documents.SelectedItem is TabItem selected)
            selected.Dispatcher.InvokeAsync(() => { selected.BringIntoView(); SyncStrip(); });
    }

    private void Workspace_KeyDown(object sender, KeyEventArgs args)
    {
        var modifiers = Keyboard.Modifiers;
        if (modifiers == ModifierKeys.Control && args.Key == Key.T) AddTab();
        else if (modifiers == ModifierKeys.Control && args.Key == Key.W) CloseActiveTab();
        else if (args.Key == Key.Tab && modifiers == ModifierKeys.Control) SwitchTab(1);
        else if (args.Key == Key.Tab && modifiers == (ModifierKeys.Control | ModifierKeys.Shift)) SwitchTab(-1);
        else return;

        args.Handled = true;
    }
}
