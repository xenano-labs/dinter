using Android.Text;
using Android.Views;
using Android.Views.InputMethods;
using Android.Widget;
using Android.Graphics.Drawables;
using Documentos;

namespace Dinter.Mobile;

public sealed partial class MainActivity
{
    private LinearLayout BuildEditorChrome(string mode)
    {
        var chrome = Column();
        chrome.SetBackgroundColor(Color(Surface));
        var bar = Row();
        bar.SetPadding(Dp(4), 0, Dp(4), 0);
        var back = EditorIcon("‹", mode == "assistant" ? "Close" : "Back", HandleEditorBack);
        bar.AddView(back, Dp(48), -2);
        string title = mode switch
        {
            "preview" => "AuthoringPreview",
            "proposal" => "AuthoringProposalPreview",
            "content" => "AuthoringDesign",
            "manifest" => "AuthoringManifest",
            _ => "AuthoringMobileEditor"
        };
        var heading = Label(UiText.Get(title), 17, true);
        heading.SetSingleLine();
        heading.Ellipsize = TextUtils.TruncateAt.End;
        bar.AddView(heading, new LinearLayout.LayoutParams(0, -2, 1) { MarginStart = Dp(8) });
        string alternateMode = mode == "assistant" ? "content" : "assistant";
        var switchMode = Action(UiText.Get(mode == "assistant" ? "AuthoringEditor" : "AuthoringMobileAI"),
            () => _ = RunEditorAsync(() => SelectEditorMode(alternateMode)));
        StyleEditorAction(switchMode);
        if (_editorConnection?.Provider!=null || mode=="assistant") bar.AddView(switchMode, -2, -2);
        bool hasDocument = _editor!.HasDocument;
        if (hasDocument && mode != "proposal")
        {
            var save = Action(UiText.Get("AuthoringMobileSave"), () => _ = RunEditorAsync(SaveEditorFileAsync));
            StyleEditorAction(save, gold: true);
            save.ContentDescription = UiText.Get("AuthoringSave");
            bar.AddView(save, new LinearLayout.LayoutParams(-2, -2) { MarginEnd = Dp(4) });
            _editorControls.Add(save);
        }
        string[] options = hasDocument
            ? ["AuthoringOpen", "AuthoringContent", "AuthoringPreview", "AuthoringAssistant", "AuthoringManifest",
                "AuthoringProviderAccess", "PresentationUndo", "PresentationRedo", "PresentationRecover"]
            : ["AuthoringOpen", "AuthoringProviderAccess", "PresentationRecover", "PresentationRedo"];
        if (_editorConnection?.Provider==null) options=options.Where(k=>k!="AuthoringAssistant").ToArray();
        var more = EditorMenu("⋮", "AuthoringMobileMore", options, index => options[index] switch
        {
            "AuthoringContent" => SelectEditorMode("content"),
            "AuthoringPreview" => SelectEditorMode("preview"),
            "AuthoringAssistant" => SelectEditorMode("assistant"),
            "AuthoringManifest" => SelectEditorMode("manifest"),
            "AuthoringProviderAccess" => OpenEditorProviderSettingsAsync(),
            "PresentationUndo" => RestoreEditorAsync(redo: false),
            "PresentationRedo" => RestoreEditorAsync(redo: true),
            "PresentationRecover" => RecoverEditorAsync(),
            _ => OpenEditorFileAsync()
        });
        more.TextSize = 22;
        bar.AddView(more, Dp(48), -2);
        chrome.AddView(bar);
        _editorControls.AddRange([back, more]);
        var divider = new View(this);
        divider.SetBackgroundColor(Color(Line));
        chrome.AddView(divider, -1, Dp(1));
        return chrome;
    }

    private void StyleEditorAction(Button button, bool primary = false, bool gold = false)
    {
        StyleAction(button, primary: primary, gold: gold);
        button.Background = new InsetDrawable(button.Background!, 0, Dp(6), 0, Dp(6));
        button.SetPaddingRelative(Dp(10), 0, Dp(10), 0);
        button.TextSize = 13;
    }

    private Task SelectEditorMode(string mode)
    {
        SwitchEditor(mode);
        return Task.CompletedTask;
    }

    private void HideEditorKeyboard()
    {
        if (CurrentFocus?.WindowToken is { } window)
            (GetSystemService(InputMethodService) as InputMethodManager)?.HideSoftInputFromWindow(window, 0);
    }

    private static string EditorBlockCaption(Block block)
    {
        if (block.Type == "image") return block.Title ?? UiText.Get("AuthoringMobileImage");
        if (block.Type != "text") return AuthoringEditorSession.BlockCaption(block);
        string kind = UiText.Get("AuthoringTextLabel").TrimStart('_');
        string firstLine = AuthoringEditorSession.BlockText(block).Trim().Split('\n', 2)[0].TrimEnd();
        return firstLine.Length == 0 ? kind : $"{kind} · {AuthoringEditorSession.ShortCaption(firstLine)}";
    }

    private Button EditorIcon(string text, string label, Action click, float size = 25)
    {
        var button = TabAction(text, click);
        button.TextSize = size;
        button.SetPadding(0, 0, 0, 0);
        button.ContentDescription = UiText.Get(label);
        button.TooltipText = button.ContentDescription;
        return button;
    }

    private Button EditorMenu(string text, string label, string[] items, Func<int, Task> select)
    {
        Button anchor = null!;
        anchor = EditorIcon(text, label, Open, 15);
        return anchor;

        void Open()
        {
            if (_editorJob is not null) return;
            var menu = new PopupMenu(this, anchor);
            for (int index = 0; index < items.Length; index++) menu.Menu?.Add(0, index, index, UiText.Get(items[index]));
            menu.MenuItemClick += (_, args) => _ = RunEditorAsync(() => select(args.Item!.ItemId));
            menu.Show();
        }
    }

    private void AddEditorPair(LinearLayout panel, View first, View second, int top = 8)
    {
        var row = Row();
        row.AddView(first, new LinearLayout.LayoutParams(0, -1, 1) { MarginEnd = Dp(4) });
        row.AddView(second, new LinearLayout.LayoutParams(0, -1, 1) { MarginStart = Dp(4) });
        panel.AddView(row, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(top) });
    }

    private void AddEditorField(LinearLayout panel, EditText field, int top = 6, int bottom = 12)
    {
        field.Background = FocusedField();
        field.SetPadding(Dp(12), Dp(9), Dp(12), Dp(9));
        field.SetTextColor(Color(Ink));
        field.SetHintTextColor(Color(Muted));
        field.TextSize = 16;
        field.SetMinimumHeight(Dp(48));
        panel.AddView(field, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(top), BottomMargin = Dp(bottom) });
    }
}
