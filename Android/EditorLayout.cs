using Android.Text;
using Android.Views;
using Android.Views.InputMethods;
using Android.Widget;
using Documentos;

namespace Dinter.Mobile;

public sealed partial class MainActivity
{
    private LinearLayout BuildEditorChrome(string mode)
    {
        var chrome = Column();
        chrome.SetBackgroundColor(Color(Surface));
        var bar = Row();
        bar.SetPadding(Dp(8), Dp(4), Dp(8), Dp(4));
        var back = EditorIcon("‹", mode == "preview" || mode == "content" && _editorInspect ? "Back" : "Close", HandleEditorBack);
        bar.AddView(back, Dp(48), -2);
        var heading = Label(UiText.Get("AuthoringMobileEditor"), 17, true);
        heading.SetSingleLine();
        heading.Ellipsize = TextUtils.TruncateAt.End;
        bar.AddView(heading, new LinearLayout.LayoutParams(0, -2, 1) { MarginStart = Dp(8) });
        var provider = EditorIcon(UiText.Get("AuthoringMobileAI"), "AuthoringProviderAccess", ShowEditorProviders, 14);
        bar.AddView(provider, Dp(48), -2);
        var save = Action(UiText.Get("AuthoringMobileSave"), () => _ = RunEditorAsync(SaveEditorFileAsync), gold: true);
        save.ContentDescription = UiText.Get("AuthoringSave");
        save.Enabled = _editor!.HasDocument || mode == "manifest";
        bar.AddView(save, new LinearLayout.LayoutParams(-2, -2) { MarginEnd = Dp(4) });
        var more = EditorMenu("⋮", "AuthoringMobileMore", ["AuthoringOpen", "AuthoringManifest"], index =>
            index == 0 ? OpenEditorFileAsync() : SelectEditorMode("manifest"));
        more.TextSize = 22;
        bar.AddView(more, Dp(48), -2);
        chrome.AddView(bar);
        _editorControls.AddRange([back, save, more]);

        var modes = Row();
        modes.SetPadding(Dp(8), 0, Dp(8), Dp(8));
        AddMode("assistant", "AuthoringAssistantName");
        AddMode("content", "AuthoringContent");
        AddMode("preview", "AuthoringPreview");
        chrome.AddView(modes);
        var divider = new View(this);
        divider.SetBackgroundColor(Color(Line));
        chrome.AddView(divider, -1, Dp(1));
        return chrome;

        void AddMode(string value, string label)
        {
            var tab = EditorButton(label, () => SwitchEditor(value));
            if (value == mode) StyleAction(tab, primary: true);
            tab.Selected = value == mode;
            tab.SetPaddingRelative(Dp(4), Dp(8), Dp(4), Dp(8));
            modes.AddView(tab, new LinearLayout.LayoutParams(0, -1, 1) { MarginStart = Dp(3), MarginEnd = Dp(3) });
            _editorControls.Add(tab);
        }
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
        if (firstLine.Length > 60) firstLine = firstLine[..57] + "…";
        return firstLine.Length == 0 ? kind : $"{kind} · {firstLine}";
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

    private void AddEditorField(LinearLayout panel, EditText field, int top = 6)
    {
        field.Background = FocusedField();
        field.SetPadding(Dp(12), Dp(9), Dp(12), Dp(9));
        field.SetTextColor(Color(Ink));
        field.SetHintTextColor(Color(Muted));
        field.TextSize = 16;
        field.SetMinimumHeight(Dp(48));
        panel.AddView(field, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(top), BottomMargin = Dp(12) });
    }
}
