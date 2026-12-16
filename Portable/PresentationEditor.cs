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
        _prompt = "";
        _shareImages = false;
        Render("content");
        RefreshProvider();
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
        tools.Children.Add(Button("ReadingNote", () => Format("note")));
        panel.Children.Add(tools);

        void Format(string command)
        {
            string value = text.Text ?? "";
            int first = Math.Min(text.SelectionStart, text.SelectionEnd);
            int last = Math.Max(text.SelectionStart, text.SelectionEnd);
            var (start, end) = RichTextEditing.SelectionOrParagraph(RichTextEditing.Normalize(value),
                RichTextEditing.Normalize(value[..first]).Length, RichTextEditing.Normalize(value[..last]).Length);
            if (start == end) return;
            if (command == "note")
                ShowInspector(doc => AuthoringPresentation.InlineNote(doc,page,index,start,end));
            else if (command == "link")
                ShowInspector(doc => new([new("PresentationTextLinkTarget", "")],
                    values => AuthoringPresentation.Format(doc, page, index, start, end, command, values[0])));
            else Change(doc => AuthoringPresentation.Format(doc, page, index, start, end, command));
        }
    }

    private void AddPresentationTools(Panel tools, Page page, Block block, int index, int row)
    {
        AddStyle("PresentationStyle", "local", index);
        Add("LiveBinding", () => ShowInspector(doc => LiveDesigner.Inspect(doc, page.Id, index)));
        Add("LiveCalculator", () => ShowInspector(LiveDesigner.Calculator));
        Add("LiveBranch", () => ShowInspector(AdvancedDesigner.Condition));
        Add("RulePublish", () => ShowInspector(PublicationReview.Inspect));
        Add("RuleBuilder", () => ShowInspector(FormulaDesigner.Start));
        Add("LiveAdvanced", () => ShowInspector(AdvancedDesigner.Formulas));
        Add("LiveDuplicate", () => Change(doc=>AdvancedDesigner.Duplicate(doc,page.Id,index)));
        if (block.Type=="table")
        {
            Add("LiveFilter", () => ShowInspector(doc=>AdvancedDesigner.Filter(doc,page.Id,index)));
            Add("ColumnUses", () => ShowInspector(doc=>ColumnDesigner.Start(doc,block.Dataset!)));
            Add("LiveImport", () => ShowInspector(doc=>AdvancedDesigner.Import(doc,block.Dataset!)));
        }
        if (block.Type == "text")
            Add("PresentationParagraph", () => ShowInspector(doc => AuthoringLooks.Paragraph(doc, page.Id, index)));
        Add("PresentationCollection", () => ShowInspector(AuthoringLooks.Theme));
        AddStyle("PresentationPageStyle", "local", -1);
        AddStyle("PresentationThemePage", "themePage", -1);
        AddStyle("PresentationThemeText", "themeText", -1);
        AddStyle("PresentationThemeGroup", "themeGroup", -1);
        if (AuthoringDesigner.SettingsLabel(block.Type) is { } settings)
            Add(settings, () => ShowInspector(doc => AuthoringDesigner.Settings(doc, page.Id, index)));
        if (block.Type == "table") Add("AuthoringTableFilters", () => ShowInspector(doc => AuthoringDesigner.TableFilters(doc, page.Id, index)));
        if (block.Type == "tabs") Add("AuthoringAddTab", () => Change(doc => AuthoringDesigner.AddTab(doc, page.Id, index)));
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
        ShowStep(create(_draft.Document));
    }

    private void ShowStep(PresentationInspector inspector)
    {
        var form = Form();
        if(inspector.Hint!=null) form.Children.Add(Label(inspector.Hint));
        var readers = inspector.Fields.Select(field =>
        {
            if (field.Choices is { } choices)
            {
                var dropDown = Select(form, field.Label, field.ChoiceLabels ?? choices, Array.IndexOf(choices, field.Value));
                return (Func<string>)(() => dropDown.SelectedIndex >= 0 ? choices[dropDown.SelectedIndex] : "");
            }
            var text = Field(form, field.Label, field.Value, multiline:field.Multiline);
            return () => text.Text ?? "";
        }).ToArray();
        var actions = new WrapPanel { Margin = new Thickness(0, 9, 0, 0) };
        if(inspector.Next is { } next)
            actions.Children.Add(Button("RuleNext",()=>ShowStep(next(readers.Select(read=>read()).ToArray()))));
        if(inspector.CanApply) actions.Children.Add(Button("AuthoringApply", () =>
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
