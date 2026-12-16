using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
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
        Prompt.Clear();
        ShareImages.IsChecked = false;
        Refresh(null);
        SetStatus(UiText.Get("PresentationRecovered"));
    });

    private void LoadPresentationActions(Page? page, Block? block)
    {
        PresentationActions.Children.Clear();
        BlockSettings.Children.Clear();
        RichTextActions.Children.Clear();
        if (_draft.Definition is not { } document || Selection is not { } node) return;
        if (block?.Type == "text")
        {
            Add("PresentationBold", () => FormatSelection("bold"), RichTextActions);
            Add("PresentationItalic", () => FormatSelection("italic"), RichTextActions);
            Add("PresentationCode", () => FormatSelection("code"), RichTextActions);
            Add("PresentationHighlight", () => FormatSelection("highlight"), RichTextActions);
            Add("PresentationLink", () => FormatSelection("link"), RichTextActions);
            Add("ReadingNote", () => FormatSelection("note"), RichTextActions);
            foreach (Button button in RichTextActions.Children)
            {
                button.ToolTip = UiText.Get("AuthoringFormatScope");
                ToolTipService.SetShowOnDisabled(button, true);
                AutomationProperties.SetHelpText(button, UiText.Get("AuthoringFormatScope"));
            }
            UpdateFormatAvailability();
        }
        Add("RulePublish", () => ShowForm("RulePublish",PublicationReview.Inspect));
        if (page is null)
        {
            Add("PresentationCollection", () => ShowForm("PresentationCollection", AuthoringLooks.Theme));
            Style("PresentationThemePage", "themePage", document.Pages[0].Id, -1);
            Style("PresentationThemeText", "themeText", document.Pages[0].Id, -1);
            Style("PresentationThemeGroup", "themeGroup", document.Pages[0].Id, -1);
            return;
        }
        int index = block is null ? -1 : Array.FindIndex(AuthoringEditorSession.BlocksForEditing(page).ToArray(),
            item => ReferenceEquals(item, block));
        Style(block is null ? "PresentationPageStyle" : "PresentationStyle", "local", page.Id, index);
        if (block?.Type == "text")
            Add("PresentationParagraph", () => ShowForm("PresentationParagraph", doc => AuthoringLooks.Paragraph(doc, page.Id, index)));
        if (block is null) return;
        Add("LiveBinding", () => ShowForm("LiveBinding", doc => LiveDesigner.Inspect(doc, page.Id, index)));
        Add("LiveCalculator", () => ShowForm("LiveCalculator", LiveDesigner.Calculator));
        Add("LiveBranch", () => ShowForm("LiveBranch", AdvancedDesigner.Condition));
        Add("RuleBuilder", () => ShowForm("RuleBuilder", FormulaDesigner.Start));
        Add("LiveAdvanced", () => ShowForm("LiveAdvanced", AdvancedDesigner.Formulas));
        Add("LiveDuplicate", () => Change(doc=>AdvancedDesigner.Duplicate(doc,page.Id,index)));
        if (block.Type=="table")
        {
            Add("LiveFilter", () => ShowForm("LiveFilter", doc=>AdvancedDesigner.Filter(doc,page.Id,index)));
            Add("ColumnUses", () => ShowForm("ColumnUses", doc=>ColumnDesigner.Start(doc,block.Dataset!)));
            Add("LiveImport", () => ShowForm("LiveImport", doc=>AdvancedDesigner.Import(doc,block.Dataset!)));
        }
        AddInteractiveActions(block, page, index, node);
        if (block.Type == "chart")
            Add("PresentationChart", () => ShowForm("PresentationChart", doc =>
                AuthoringPresentation.Chart(doc, page.Id, index, GetBlock(doc, node))), BlockSettings);
        var parent = node.Path.Length > 1 ? GetBlock(document, new(node.Page, node.Path[..^1])) : null;
        var siblings = parent?.Blocks ?? page.Blocks;
        if (node.Path[^1] > 0) Add("PresentationMoveUp", () => Move(-1));
        if (node.Path[^1] + 1 < siblings.Length)
        {
            Add("PresentationMoveDown", () => Move(1));
            if (parent?.Type != "tabs") Add("PresentationGroup", () => Change(doc => AuthoringPresentation.GroupWithNext(doc, page.Id, index)));
        }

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
        var (selectionStart, selectionEnd) = CanvasText.SelectionOffsets();
        var (start, end) = RichTextEditing.SelectionOrParagraph(CanvasText.Text, selectionStart, selectionEnd);
        if (start == end) return;
        var document = _draft.Definition!;
        var page = document.Pages[node.Page];
        int index = Array.FindIndex(AuthoringEditorSession.BlocksForEditing(page).ToArray(),
            item => ReferenceEquals(item, GetBlock(document, node)));
        if (command == "note")
            ShowForm("ReadingNote", doc => AuthoringPresentation.InlineNote(doc,page.Id,index,start,end),RestoreSelection);
        else if (command == "link")
            ShowForm("PresentationLink", doc => new([
                new("AuthoringLinkPage", "", ["", ..doc.Pages.Select(item => item.Id)],
                    [UiText.Get("AuthoringNone"), ..doc.Pages.Select(item => item.Title)]),
                new("AuthoringTextLinkUrl", "")
            ], values => AuthoringPresentation.Format(doc, page.Id, index, start, end, command,
                    string.IsNullOrWhiteSpace(values[1]) ? values[0] : values[1])), RestoreSelection);
        else
        {
            Change(doc => AuthoringPresentation.Format(doc, page.Id, index, start, end, command));
            RestoreSelection();
        }

        void RestoreSelection()
        {
            CanvasText.Focus();
            CanvasText.SelectOffsets(selectionStart, selectionEnd);
        }
    }

    private void UpdateFormatAvailability()
    {
        if (CanvasText is null || CanvasText.IsLoading || RichTextActions is null || RichTextActions.Children.Count == 0) return;
        var (first, last) = CanvasText.SelectionOffsets();
        var (start, end) = RichTextEditing.SelectionOrParagraph(CanvasText.Text, first, last);
        bool canFormat = start < end;
        foreach (Button button in RichTextActions.Children) button.IsEnabled = canFormat;
    }

    private void CanvasText_KeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control) return;
        string? command = e.Key switch { Key.B => "bold", Key.I => "italic", Key.K => "link", _ => null };
        if (command is null) return;
        e.Handled = true;
        Run(() => FormatSelection(command));
    }

    private void ShowForm(string label, Func<Document, PresentationInspector> create, Action? applied = null)
    {
        var node = Selection;
        CommitEdits();
        var inspector = create(_draft.Definition!);
        string title = UiText.Get(label);
        var form = new StackPanel { Margin = new Thickness(16) };
        var status = new TextBlock { Foreground = Brushes.DarkRed, TextWrapping = TextWrapping.Wrap };

        var window = new Window { Owner = Window.GetWindow(this), Title = title, Width = 480, Height = 490,
            WindowStartupLocation = WindowStartupLocation.CenterOwner };
        void Build(PresentationInspector inspector)
        {
        form.Children.Clear();
        status.Text="";
        if (inspector.Hint!=null) form.Children.Add(new TextBlock { Text=inspector.Hint, TextWrapping=TextWrapping.Wrap });
        var values = inspector.Fields.Select(field =>
        {
            string caption = field.UseLabelAsWritten ? field.Label : UiText.Get(field.Label);
            Control input;
            Func<string> read;
            if (field.Choices is { } choices)
            {
                var dropDown = new ComboBox
                {
                    ItemsSource = choices.Select((choice, index) => new KeyValuePair<string, string>(choice,
                        field.ChoiceLabels?[index] ?? choice)),
                    DisplayMemberPath = "Value", SelectedValuePath = "Key", SelectedValue = field.Value
                };
                input = dropDown;
                read = () => dropDown.SelectedValue as string ?? "";
            }
            else
            {
                var text = new TextBox { Text = field.Value, AcceptsReturn=field.Multiline,
                    TextWrapping=TextWrapping.Wrap, MinHeight=field.Multiline ? 210 : 0,
                    VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
                input = text;
                read = () => text.Text;
            }
            form.Children.Add(new Label { Content = new TextBlock { Text = caption, TextWrapping = TextWrapping.Wrap }, Target = input });
            AutomationProperties.SetName(input, caption);
            form.Children.Add(input);
            return read;
        }).ToArray();
        form.Children.Add(status);
        if (inspector.Next is { } next)
        {
            var advance=new Button { Content=UiText.Get("RuleNext"),Margin=new Thickness(0,9,0,0) };
            advance.Click+=(_,_)=>{
                try { Build(next(values.Select(read=>read()).ToArray())); }
                catch(Exception e) when (IsEditorError(e)) { status.Text=e.Message; }
            };
            form.Children.Add(advance);
        }
        if(!inspector.CanApply) return;
        var commit = new Button { Content=UiText.Get("AuthoringApply"), IsDefault=true, Margin=new Thickness(0,9,0,0) };
        form.Children.Add(commit);
        commit.Click += (_, _) =>
        {
            try { Apply(inspector.Apply(values.Select(read => read()).ToArray()), node); window.DialogResult = true; }
            catch (Exception error) when (IsEditorError(error)) { status.Text = error.Message; }
        };
        }
        Build(inspector);
        window.Content = new ScrollViewer { Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        if (window.ShowDialog() == true) applied?.Invoke();
    }
}
