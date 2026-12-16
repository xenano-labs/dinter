using Android.App;
using Android.Widget;
using Documentos;

namespace Dinter.Mobile;

public sealed partial class MainActivity
{
    private Task RestoreEditorAsync(bool redo)
    {
        _editorCommit?.Invoke();
        if (!(redo ? _editor!.Redo() : _editor!.Undo()))
        {
            EditorStatus("");
            return Task.CompletedTask;
        }
        LeaveEditorPreview();
        _editorInspect = false;
        RenderEditor(_editor.HasDocument ? "content" : "assistant");
        EditorStatus(UiText.Get("AuthoringApplied"));
        return Task.CompletedTask;
    }

    private async Task RecoverEditorAsync()
    {
        if (!await CanDiscardEditorAsync("PresentationRecover")) return;
        if (!_editor!.RecoverLatest()) { EditorStatus(UiText.Get("PresentationNoRecovery")); return; }
        _editorSource = "";
        _editorPrompt = "";
        _editorImages = false;
        LeaveEditorPreview();
        _editorPage = _expandedEditorPage = null;
        _editorBlock = -1;
        _editorInspect = false;
        RenderEditor("content");
        EditorStatus(UiText.Get("PresentationRecovered"));
    }

    private void AddTextTools(LinearLayout panel, EditText text, string page, int index)
    {
        AddEditorPair(panel, EditorButton("PresentationBold", () => FormatAsync("bold")),
            EditorButton("PresentationItalic", () => FormatAsync("italic")), top: 0);
        AddEditorPair(panel, EditorButton("PresentationCode", () => FormatAsync("code")),
            EditorButton("PresentationHighlight", () => FormatAsync("highlight")), top: 0);
        AddEditorPair(panel, EditorButton("PresentationLink", () => FormatAsync("link")),
            EditorButton("ReadingNote", () => FormatAsync("note")), top: 0);

        Task FormatAsync(string command)
        {
            string value = text.Text ?? "";
            int first = Math.Max(0, Math.Min(text.SelectionStart, text.SelectionEnd));
            int last = Math.Max(0, Math.Max(text.SelectionStart, text.SelectionEnd));
            var (start, end) = RichTextEditing.SelectionOrParagraph(RichTextEditing.Normalize(value),
                RichTextEditing.Normalize(value[..first]).Length, RichTextEditing.Normalize(value[..last]).Length);
            if (start == end) return Task.CompletedTask;
            if (command == "note")
                return ShowPresentationInspectorAsync("ReadingNote", doc => AuthoringPresentation.InlineNote(doc,page,index,start,end));
            if (command == "link")
                return ShowPresentationInspectorAsync("PresentationLink", doc => new([new("PresentationTextLinkTarget", "")],
                    values => AuthoringPresentation.Format(doc, page, index, start, end, command, values[0])));
            ChangePresentation(doc => AuthoringPresentation.Format(doc, page, index, start, end, command));
            return Task.CompletedTask;
        }
    }

    private void AddPresentationTools(LinearLayout panel, Page page, Block? block, int index, int row)
    {
        Style(block is null ? "PresentationPageStyle" : "PresentationStyle", "local", index);
        if (block?.Type == "text") Add("PresentationParagraph", doc => AuthoringLooks.Paragraph(doc, page.Id, index));
        if (block is null)
        {
            Add("PresentationCollection", AuthoringLooks.Theme);
            Style("PresentationThemePage", "themePage", -1);
            Style("PresentationThemeText", "themeText", -1);
            Style("PresentationThemeGroup", "themeGroup", -1);
        }
        if (block is null || block.Type is "group" or "section")
        {
            AddEditorPair(panel,
                EditorButton("PresentationAddChart", () => ChangePresentation(doc => AuthoringPresentation.AddDataBlock(doc, page.Id, index, chart: true))),
                EditorButton("PresentationAddTable", () => ChangePresentation(doc => AuthoringPresentation.AddDataBlock(doc, page.Id, index, chart: false))));
        }
        if (block is null) return;
        Add("LiveBinding", doc => LiveDesigner.Inspect(doc, page.Id, index));
        Add("LiveCalculator", LiveDesigner.Calculator);
        Add("LiveBranch", AdvancedDesigner.Condition);
        Add("RulePublish", PublicationReview.Inspect);
        Add("RuleBuilder", FormulaDesigner.Start);
        Add("LiveAdvanced", AdvancedDesigner.Formulas);
        panel.AddView(EditorButton("LiveDuplicate", () => ChangePresentation(doc=>AdvancedDesigner.Duplicate(doc,page.Id,index))),-2,-2);
        if (block.Type=="table")
        {
            Add("LiveFilter", doc=>AdvancedDesigner.Filter(doc,page.Id,index));
            Add("ColumnUses", doc=>ColumnDesigner.Start(doc,block.Dataset!));
            Add("LiveImport", doc=>AdvancedDesigner.Import(doc,block.Dataset!));
        }
        if (AuthoringDesigner.SettingsLabel(block.Type) is { } settings)
            Add(settings, doc => AuthoringDesigner.Settings(doc, page.Id, index));
        if (block.Type == "table") Add("AuthoringTableFilters", doc => AuthoringDesigner.TableFilters(doc, page.Id, index));
        if (block.Type == "tabs")
            panel.AddView(EditorButton("AuthoringAddTab", () => ChangePresentation(doc => AuthoringDesigner.AddTab(doc, page.Id, index))), -2, -2);
        if (block.Type == "chart")
            Add("PresentationChart", doc => AuthoringPresentation.Chart(doc, page.Id, index,
                AuthoringEditorSession.BlocksForEditing(doc.Pages.First(item => item.Id == page.Id)).ElementAt(index)));
        if (block.Type is "chart" or "table")
        {
            string dataset = block.Dataset!;
            Add("PresentationDataset", doc => AuthoringPresentation.Dataset(doc, dataset));
            panel.AddView(EditorButton("PresentationAddRow", () => ChangePresentation(doc =>
            {
                _editorRow = doc.Datasets[dataset].Rows.Length;
                return AuthoringPresentation.ChangeRow(doc, dataset, _editorRow, add: true);
            })), -2, -2);
            if (row >= 0)
                panel.AddView(EditorButton("PresentationRemoveRow", () => ChangePresentation(doc =>
                    AuthoringPresentation.ChangeRow(doc, dataset, row, add: false))), -2, -2);
        }
        AddEditorPair(panel, EditorButton("PresentationMoveUp", () => Move(-1)),
            EditorButton("PresentationMoveDown", () => Move(1)));
        panel.AddView(EditorButton("PresentationGroup", () => ChangePresentation(doc =>
            AuthoringPresentation.GroupWithNext(doc, page.Id, index))), -2, -2);

        void Move(int offset) => ChangePresentation(doc =>
        {
            var selected = AuthoringEditorSession.BlocksForEditing(doc.Pages.First(item => item.Id == page.Id)).ElementAt(index);
            var revised = AuthoringPresentation.Move(doc, page.Id, index, offset);
            _editorBlock = Array.FindIndex(AuthoringEditorSession.BlocksForEditing(revised.Pages.First(item => item.Id == page.Id)).ToArray(),
                item => ReferenceEquals(item, selected));
            return revised;
        });
        void Style(string key, string scope, int position) =>
            Add(key, doc => AuthoringPresentation.Style(doc, page.Id, position, scope));
        void Add(string key, Func<Document, PresentationInspector> create) =>
            panel.AddView(EditorButton(key, () => ShowPresentationInspectorAsync(key, create)), -2, -2);
    }

    private void ChangePresentation(Func<Document, Document> update)
    {
        _editorCommit?.Invoke();
        _editor!.Edit(update);
        HideEditorKeyboard();
        RenderEditor("content");
        EditorStatus(UiText.Get("AuthoringApplied"));
    }

    private async Task ShowPresentationInspectorAsync(string key, Func<Document, PresentationInspector> create)
    {
        _editorCommit?.Invoke();
        HideEditorKeyboard();
        var inspector = create(_editor!.Document);
        var form = Column();
        form.SetPadding(Dp(16), Dp(8), Dp(16), Dp(8));
        var scroll = new ScrollView(this);
        scroll.AddView(form);
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var dialog = new AlertDialog.Builder(this).SetTitle(UiText.Get(key))!.SetView(scroll)!
            .SetNegativeButton(UiText.Get("Cancel"), (_, _) => { })!.Create()!;
        void Build(PresentationInspector inspector)
        {
        form.RemoveAllViews();
        scroll.ScrollTo(0,0);
        if(inspector.Hint!=null) form.AddView(Label(inspector.Hint,14));
        var readers = inspector.Fields.Select(field =>
        {
            if (field.Choices is { } choices)
            {
                var dropDown = EditorSelect(form, field.Label, field.ChoiceLabels ?? choices);
                dropDown.SetSelection(Math.Max(0, Array.IndexOf(choices, field.Value)));
                return (Func<string>)(() => choices[dropDown.SelectedItemPosition]);
            }
            var input = EditField(form, field.Label, field.Value, multiline:field.Multiline);
            return () => input.Text ?? "";
        }).ToArray();
        var error = Label("", 14, color: "#A43F33");
        error.AccessibilityLiveRegion = global::Android.Views.AccessibilityLiveRegion.Polite;
        form.AddView(error);
        if(inspector.Next is { } next)
            form.AddView(Action(UiText.Get("RuleNext"),()=>{
                try { Build(next(readers.Select(read=>read()).ToArray())); }
                catch(Exception e) when (IsEditorError(e)) { error.Text=e.Message; }
            }));
        if(inspector.CanApply) form.AddView(Action(UiText.Get("AuthoringApply"), () =>
        {
            try
            {
                _editor.Edit(_ => inspector.Apply(readers.Select(read => read()).ToArray()));
                completion.TrySetResult(true);
                dialog.Dismiss();
            }
            catch (Exception exception) when (exception is InvalidDataException or ArgumentException)
            { error.Text = exception.Message; }
        }));
        }
        Build(inspector);
        dialog.DismissEvent += (_, _) => completion.TrySetResult(false);
        dialog.Show();
        if (await completion.Task)
        {
            RenderEditor("content");
            EditorStatus(UiText.Get("AuthoringApplied"));
        }
    }
}
