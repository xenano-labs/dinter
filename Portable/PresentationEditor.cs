using Avalonia;
using Avalonia.Controls;
using Documentos;
using static Dinter.Portable.EditorControls;

namespace Dinter.Portable;

internal sealed partial class EditorView
{
    private void RestoreEdit(Func<bool> restore)
    {
        Commit();
        if (!restore()) return;
        Render("content");
        RecoveryStatus();
    }

    private async Task RecoverAsync()
    {
        if (HasPendingChanges() && !await ConfirmDiscardAsync("PresentationRecover")) return;
        if (!_draft.RecoverLatest()) { _status.Text = UiText.Get("PresentationNoRecovery"); return; }
        _pageId = null;
        _blockIndex = _rowIndex = 0;
        Render("content");
        _status.Text = UiText.Get("PresentationRecovered");
    }

    private void RecoveryStatus()
    {
        if (_draft.RecoveryError is { } error) _status.Text = UiText.Format("PresentationRecoveryError", error);
    }

    private void AddTextTools(Panel panel, TextBox text, string page, int index)
    {
        var tools = new WrapPanel();
        tools.Children.Add(Button("PresentationBold", () => Format("bold")));
        tools.Children.Add(Button("PresentationItalic", () => Format("italic")));
        tools.Children.Add(Button("PresentationCode", () => Format("code")));
        tools.Children.Add(Button("PresentationHighlight", () => Format("highlight")));
        tools.Children.Add(Button("PresentationLink", () => Format("link")));
        panel.Children.Add(tools);

        void Format(string command)
        {
            string value = text.Text ?? "";
            int first = Math.Min(text.SelectionStart, text.SelectionEnd);
            int last = Math.Max(text.SelectionStart, text.SelectionEnd);
            int start = RichTextEditing.Normalize(value[..first]).Length;
            int end = RichTextEditing.Normalize(value[..last]).Length;
            if (command == "link")
                ShowInspector(doc => new([new("PresentationTextLinkTarget", "")],
                    values => AuthoringPresentation.Format(doc, page, index, start, end, command, values[0])));
            else Change(doc => AuthoringPresentation.Format(doc, page, index, start, end, command));
        }
    }

    private void AddPresentationTools(Panel tools, Page page, Block block, int index, int row)
    {
        AddStyle("PresentationStyle", "local", index);
        AddStyle("PresentationPageStyle", "local", -1);
        AddStyle("PresentationThemePage", "themePage", -1);
        AddStyle("PresentationThemeText", "themeText", -1);
        AddStyle("PresentationThemeGroup", "themeGroup", -1);
        Add("PresentationAddChart", () => Change(doc => AuthoringPresentation.AddDataBlock(doc, page.Id, index, chart: true)));
        Add("PresentationAddTable", () => Change(doc => AuthoringPresentation.AddDataBlock(doc, page.Id, index, chart: false)));
        if (block.Type == "chart")
            Add("PresentationChart", () => ShowInspector(doc => AuthoringPresentation.Chart(doc, page.Id, index,
                AuthoringEditorSession.BlocksForEditing(doc.Pages.First(item => item.Id == page.Id)).ElementAt(index))));
        if (block.Type is "chart" or "table")
        {
            string dataset = block.Dataset!;
            Add("PresentationDataset", () => ShowInspector(doc => AuthoringPresentation.Dataset(doc, dataset)));
            Add("PresentationAddRow", () => Change(doc =>
            {
                _rowIndex = doc.Datasets[dataset].Rows.Length;
                return AuthoringPresentation.ChangeRow(doc, dataset, _rowIndex, add: true);
            }));
            if (row >= 0)
                Add("PresentationRemoveRow", () => Change(doc => AuthoringPresentation.ChangeRow(doc, dataset, row, add: false)));
        }
        Add("PresentationMoveUp", () => Move(-1));
        Add("PresentationMoveDown", () => Move(1));
        Add("PresentationGroup", () => Change(doc => AuthoringPresentation.GroupWithNext(doc, page.Id, index)));

        void Move(int offset) => Change(doc =>
        {
            var selected = AuthoringEditorSession.BlocksForEditing(doc.Pages.First(item => item.Id == page.Id)).ElementAt(index);
            var revised = AuthoringPresentation.Move(doc, page.Id, index, offset);
            _blockIndex = Array.FindIndex(AuthoringEditorSession.BlocksForEditing(revised.Pages.First(item => item.Id == page.Id)).ToArray(),
                item => ReferenceEquals(item, selected));
            return revised;
        });
        void Add(string key, Action action) => tools.Children.Add(Button(key, action));
        void AddStyle(string key, string scope, int position) =>
            Add(key, () => ShowInspector(doc => AuthoringPresentation.Style(doc, page.Id, position, scope)));
    }

    private void Change(Func<Document, Document> update)
    {
        Commit();
        _draft.Edit(update);
        Render("content");
        RecoveryStatus();
    }

    private void ShowInspector(Func<Document, PresentationInspector> create)
    {
        Commit();
        _commit = null;
        var inspector = create(_draft.Document);
        var form = Form();
        var readers = inspector.Fields.Select(field =>
        {
            if (field.Choices is { } choices)
            {
                var dropDown = Select(form, field.Label, choices, Array.IndexOf(choices, field.Value));
                return (Func<string>)(() => dropDown.SelectedItem as string ?? "");
            }
            var text = Field(form, field.Label, field.Value);
            return () => text.Text ?? "";
        }).ToArray();
        var actions = new WrapPanel { Margin = new Thickness(0, 9, 0, 0) };
        actions.Children.Add(Button("AuthoringApply", () =>
        {
            _draft.Edit(_ => inspector.Apply(readers.Select(read => read()).ToArray()));
            Render("content");
            RecoveryStatus();
        }));
        actions.Children.Add(Button("Cancel", () => Render("content")));
        form.Children.Add(actions);
        _body.Content = new ScrollViewer { Content = form };
    }
}
