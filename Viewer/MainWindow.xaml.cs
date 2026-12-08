using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace Documentos.Viewer;

public partial class MainWindow : Window
{
    private sealed class DocumentTab(TabItem item, DocumentView view)
    {
        internal TabItem Item { get; } = item;
        internal DocumentView View { get; } = view;
        internal string? Path { get; set; }
    }

    private readonly List<DocumentTab> _tabs = [];

    public MainWindow()
    {
        InitializeComponent();
        CommandBindings.Add(new CommandBinding(ApplicationCommands.Open,
            async (_, _) => await ActiveView.PickDocumentAsync()));
        AddTab();
        Closed += (_, _) =>
        {
            foreach (var tab in _tabs) tab.View.Dispose();
        };
    }

    private DocumentTab SelectedTab => _tabs[Documents.SelectedIndex];
    internal DocumentView ActiveView => SelectedTab.View;
    internal int DocumentCount => _tabs.Count;

    internal async Task<bool> OpenDocumentAsync(string path)
    {
        string fullPath = Path.GetFullPath(path);
        if (_tabs.Find(tab => string.Equals(tab.Path, fullPath, StringComparison.OrdinalIgnoreCase)) is { } open)
        {
            Documents.SelectedItem = open.Item;
            return !open.View.IsBusy;
        }

        DocumentTab target = SelectedTab.Path is null ? SelectedTab : AddTab();
        target.Path = fullPath;
        SetTabTitle(target.Item, Path.GetFileName(fullPath));
        if (await target.View.OpenDocumentAsync(fullPath)) return true;

        target.Path = null;
        SetTabTitle(target.Item, null);
        return false;
    }

    private DocumentTab AddTab()
    {
        var view = new DocumentView { OpenInWorkspace = OpenDocumentAsync };
        var item = new TabItem { Content = view, Style = (Style)FindResource("DocumentTab") };
        var tab = new DocumentTab(item, view);
        SetTabTitle(item, null);
        _tabs.Add(tab);
        Documents.Items.Add(item);
        Documents.SelectedItem = item;
        return tab;
    }

    private void SetTabTitle(TabItem item, string? file)
    {
        var caption = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap, MinWidth = 96, MaxWidth = 210, VerticalAlignment = VerticalAlignment.Center };
        if (file is null)
        {
            item.ToolTip = null;
            var title = new Binding("[NewDocumentTab]") { Source = ReaderLanguage.Current };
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

    private async void NewTab_Click(object sender, RoutedEventArgs args) => await ActiveView.PickDocumentAsync();

    internal void CloseActiveTab() => CloseTab(SelectedTab.Item);

    private void CloseTab(TabItem item)
    {
        int index = Documents.Items.IndexOf(item);
        DocumentTab tab = _tabs[index];
        bool selected = ReferenceEquals(item, Documents.SelectedItem);
        tab.View.Dispose();
        _tabs.RemoveAt(index);
        Documents.Items.RemoveAt(index);
        if (_tabs.Count == 0) AddTab();
        else if (selected) Documents.SelectedIndex = Math.Min(index, _tabs.Count - 1);
    }

    internal void SwitchTab(int direction) =>
        Documents.SelectedIndex = (Documents.SelectedIndex + direction + _tabs.Count) % _tabs.Count;

    private void Documents_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (ReferenceEquals(args.Source, Documents) && Documents.SelectedItem is TabItem selected)
            selected.Dispatcher.InvokeAsync(selected.BringIntoView);
    }

    private async void Workspace_KeyDown(object sender, KeyEventArgs args)
    {
        var modifiers = Keyboard.Modifiers;
        if (modifiers == ModifierKeys.Control && args.Key == Key.T)
        {
            args.Handled = true;
            await ActiveView.PickDocumentAsync();
            return;
        }
        else if (modifiers == ModifierKeys.Control && args.Key == Key.W) CloseActiveTab();
        else if (args.Key == Key.Tab && modifiers == ModifierKeys.Control) SwitchTab(1);
        else if (args.Key == Key.Tab && modifiers == (ModifierKeys.Control | ModifierKeys.Shift)) SwitchTab(-1);
        else return;

        args.Handled = true;
    }
}
