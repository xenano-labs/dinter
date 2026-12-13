using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Documentos.Viewer;

public partial class AuthoringView
{
    private void Undo_Click(object sender, RoutedEventArgs args) => RestoreEdit(_draft.Undo);
    private void Redo_Click(object sender, RoutedEventArgs args) => RestoreEdit(_draft.Redo);

    private void RestoreEdit(Func<bool> restore) => Run(() =>
    {
        CommitEdits();
        if (!restore()) return;
        _dirty = true;
        Refresh(Selection);
        SetStatus(UiText.Get("AuthoringApplied"));
    });

    private void Recover_Click(object sender, RoutedEventArgs args) => Run(() =>
    {
        if (!ConfirmDiscard(Window.GetWindow(this))) return;
        if (!_draft.RecoverLatest()) { SetStatus(UiText.Get("PresentationNoRecovery")); return; }
        SetProposal(null);
        _dirty = true;
        _draftPath = null;
        _authored = true;
        _conversation = Guid.NewGuid().ToString("N");
        _history.Clear();
        ChatMessages.Children.Clear();
        Refresh(null);
        SetStatus(UiText.Get("PresentationRecovered"));
    });

    private void LoadPresentationActions(Page? page, Block? block)
    {
        PresentationActions.Children.Clear();
        RichTextActions.Children.Clear();
        if (_draft.Definition is not { } document || Selection is not { } node) return;
        if (block?.Type == "text")
        {
            Add("PresentationBold", () => FormatSelection("bold"), RichTextActions);
            Add("PresentationItalic", () => FormatSelection("italic"), RichTextActions);
            Add("PresentationCode", () => FormatSelection("code"), RichTextActions);
            Add("PresentationHighlight", () => FormatSelection("highlight"), RichTextActions);
            Add("PresentationLink", () => FormatSelection("link"), RichTextActions);
        }
        if (page is null)
        {
            Style("PresentationThemePage", "themePage", document.Pages[0].Id, -1);
            Style("PresentationThemeText", "themeText", document.Pages[0].Id, -1);
            Style("PresentationThemeGroup", "themeGroup", document.Pages[0].Id, -1);
            return;
        }
        int index = block is null ? -1 : Array.FindIndex(AuthoringEditorSession.BlocksForEditing(page).ToArray(),
            item => ReferenceEquals(item, block));
        Style(block is null ? "PresentationPageStyle" : "PresentationStyle", "local", page.Id, index);
        if (block is null || block.Type is "group" or "section")
        {
            Add("PresentationAddChart", () => Change(doc => AuthoringPresentation.AddDataBlock(doc, page.Id, index, chart: true)));
            Add("PresentationAddTable", () => Change(doc => AuthoringPresentation.AddDataBlock(doc, page.Id, index, chart: false)));
        }
        if (block is null) return;
        if (block.Type == "chart")
            Add("PresentationChart", () => ShowForm("PresentationChart", doc =>
                AuthoringPresentation.Chart(doc, page.Id, index, GetBlock(doc, node))));
        if (block.Type is "chart" or "table")
        {
            string dataset = block.Dataset!;
            Add("PresentationDataset", () => ShowForm("PresentationDataset", doc => AuthoringPresentation.Dataset(doc, dataset)));
            Add("PresentationAddRow", () =>
            {
                CommitEdits();
                _tableRow = _draft.Definition!.Datasets[dataset].Rows.Length;
                Apply(AuthoringPresentation.ChangeRow(_draft.Definition, dataset, _tableRow, add: true), node);
            });
            if (_tableRow >= 0)
                Add("PresentationRemoveRow", () => Change(doc => AuthoringPresentation.ChangeRow(doc, dataset, _tableRow, add: false)));
        }
        Add("PresentationMoveUp", () => Move(-1));
        Add("PresentationMoveDown", () => Move(1));
        Add("PresentationGroup", () => Change(doc => AuthoringPresentation.GroupWithNext(doc, page.Id, index)));

        void Move(int offset)
        {
            CommitEdits();
            var before = _draft.Definition!;
            var after = AuthoringPresentation.Move(before, page.Id, index, offset);
            if (AuthoringDraft.Manifest(before) == AuthoringDraft.Manifest(after)) return;
            int[] path = [..node.Path];
            path[^1] += offset;
            Apply(after, new(node.Page, path));
        }
        void Style(string key, string scope, string id, int position) =>
            Add(key, () => ShowForm(key, doc => AuthoringPresentation.Style(doc, id, position, scope)));
    }

    private void Add(string label, Action action, WrapPanel? parent = null)
    {
        var button = new Button { Content = UiText.Get(label), Margin = new Thickness(0, 0, 6, 6) };
        button.Click += (_, _) => Run(action);
        (parent ?? PresentationActions).Children.Add(button);
    }

    private void Change(Func<Document, Document> change)
    {
        var node = Selection;
        CommitEdits();
        Apply(change(_draft.Definition!), node);
    }

    private void FormatSelection(string command)
    {
        if (Selection is not { Path.Length: > 0 } node) return;
        int first = ItemText.SelectionStart;
        int last = first + ItemText.SelectionLength;
        int start = RichTextEditing.Normalize(ItemText.Text[..first]).Length;
        int end = RichTextEditing.Normalize(ItemText.Text[..last]).Length;
        var document = _draft.Definition!;
        var page = document.Pages[node.Page];
        int index = Array.FindIndex(AuthoringEditorSession.BlocksForEditing(page).ToArray(),
            item => ReferenceEquals(item, GetBlock(document, node)));
        if (command == "link")
            ShowForm("PresentationLink", doc => new([new("PresentationTextLinkTarget", "")],
                values => AuthoringPresentation.Format(doc, page.Id, index, start, end, command, values[0])));
        else Change(doc => AuthoringPresentation.Format(doc, page.Id, index, start, end, command));
    }

    private void ShowForm(string label, Func<Document, PresentationInspector> create)
    {
        var node = Selection;
        CommitEdits();
        var inspector = create(_draft.Definition!);
        string title = UiText.Get(label);
        var form = new StackPanel { Margin = new Thickness(16) };
        var status = new TextBlock { Foreground = Brushes.DarkRed, TextWrapping = TextWrapping.Wrap };
        var apply = new Button { Content = UiText.Get("AuthoringApply"), IsDefault = true, Margin = new Thickness(0, 9, 0, 0) };
        var window = new Window { Owner = Window.GetWindow(this), Title = title, Width = 480, Height = 490,
            WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var values = inspector.Fields.Select(field =>
        {
            string caption = UiText.Get(field.Label);
            Control input;
            Func<string> read;
            if (field.Choices is { } choices)
            {
                var dropDown = new ComboBox { ItemsSource = choices, SelectedItem = field.Value };
                input = dropDown;
                read = () => dropDown.SelectedItem as string ?? "";
            }
            else
            {
                var text = new TextBox { Text = field.Value };
                input = text;
                read = () => text.Text;
            }
            form.Children.Add(new Label { Content = caption, Target = input });
            AutomationProperties.SetName(input, caption);
            form.Children.Add(input);
            return read;
        }).ToArray();
        form.Children.Add(status);
        form.Children.Add(apply);
        apply.Click += (_, _) =>
        {
            try { Apply(inspector.Apply(values.Select(read => read()).ToArray()), node); window.DialogResult = true; }
            catch (Exception error) when (IsEditorError(error)) { status.Text = error.Message; }
        };
        window.Content = new ScrollViewer { Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        window.ShowDialog();
    }
}
