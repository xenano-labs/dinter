using Android.Views;
using Android.Widget;
using Documentos;

namespace Dinter.Mobile;

public sealed partial class MainActivity
{
    private Func<Block, View, View>? _designerFrame;

    private void BuildEditorDesigner(LinearLayout panel, Document document)
    {
        var page = document.Pages.FirstOrDefault(item => item.Id == _editorPage) ?? document.Pages[0];
        var pageButton = Action(page.Title, () => _ = RunEditorAsync(async () =>
        {
            int chosen = await PickDesignerOptionAsync("AuthoringSelectPage", document.Pages.Select(item => item.Title).ToArray());
            if (chosen < 0) return;
            _editorPage = document.Pages[chosen].Id;
            _editorBlock = -1;
            RenderEditor("content");
        }));
        pageButton.ContentDescription = $"{UiText.Get("AuthoringSelectPage")}: {page.Title}";
        var toolbox = EditorButton("AuthoringToolbox", () => ShowDesignerToolsAsync(page.Id));
        StyleEditorAction(pageButton);
        StyleEditorAction(toolbox);
        AddEditorPair(panel, pageButton, toolbox, top: 0);

        var canvas = Column();
        var style = DocumentPresentation.PageStyle(document, page);
        canvas.Background = Background(style?.Background ?? Surface, Line, 8);
        canvas.SetPadding(Dp(10), Dp(10), Dp(10), Dp(10));
        var title = StructureNode(page.Title, () => SelectEditorNode(page.Id, -1), bold: true);
        title.Background = Background(null, null, 0);
        title.SetTextColor(Color(style?.Foreground ?? Ink));
        canvas.AddView(title);
        var (designPage, indices) = AuthoringDesigner.IndexPage(page);
        var reader = _active;
        var publication = _editor!.Preview();
        var session = new ReaderSession(publication.Definition);
        session.IndexDesignPage(designPage);
        _active = new ReaderTab { Document = publication, Session = session, Page = page.Id };
        _designerFrame = (block, view) => DesignFrame(page.Id, indices[block], block, view);
        try { AddBlocks(canvas, designPage.Blocks); }
        finally { _active = reader; _designerFrame = null; }
        panel.AddView(canvas, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(10) });
        var properties = EditorButton("AuthoringAttributes", () => SelectEditorNode(page.Id, _editorBlock));
        panel.AddView(properties, new LinearLayout.LayoutParams(-2, -2) { TopMargin = Dp(6) });
        panel.AddView(EditorButton("AuthoringStructure", () => ChooseDesignerStructureAsync(document)), -2, -2);
    }

    private View DesignFrame(string page, int index, Block block, View visual)
    {
        bool container = block.Blocks is not null;
        bool selected = _editorPage == page && _editorBlock == index;
        var frame = Column();
        frame.LayoutParameters = visual.LayoutParameters;
        if (selected || container) frame.Background = Background(null, selected ? Accent : Line, 5);
        frame.SetPadding(Dp(5), 0, Dp(5), 0);
        if (block.Type == "group")
            frame.AddView(StructureNode(block.Title ?? UiText.Get("AuthoringToolGroup"),
                () => SelectEditorNode(page, index), bold: false), -1, -2);
        if (block == AuthoringEditorSession.EmptyParagraph)
        {
            frame.AddView(StructureNode(UiText.Get("AuthoringToolText"), () => SelectEditorNode(page, index), false), -1, -2);
            return frame;
        }
        if (container)
        {
            if (block.Type != "group")
            {
                var properties = StructureNode(UiText.Get("AuthoringAttributes"), () => SelectEditorNode(page, index), false);
                properties.ContentDescription = $"{UiText.Get("AuthoringAttributes")}: {EditorBlockCaption(block)}";
                frame.AddView(properties, -2, -2);
            }
            frame.AddView(visual, -1, -2);
            return frame;
        }
        var hit = new FrameLayout(this);
        hit.AddView(visual, -1, -2);
        visual.ImportantForAccessibility = ImportantForAccessibility.NoHideDescendants;
        var select = new View(this) { Clickable = true, Focusable = true, ContentDescription = EditorBlockCaption(block) };
        select.Foreground = SelectableDesignerBackground();
        select.Click += (_, _) => SelectEditorNode(page, index);
        hit.AddView(select, new FrameLayout.LayoutParams(-1, -1));
        frame.AddView(hit, -1, -2);
        return frame;
    }

    private global::Android.Graphics.Drawables.Drawable? SelectableDesignerBackground()
    {
        using var value = new global::Android.Util.TypedValue();
        return Theme?.ResolveAttribute(global::Android.Resource.Attribute.SelectableItemBackground, value, true) == true
            ? GetDrawable(value.ResourceId) : null;
    }

    private async Task ChooseDesignerStructureAsync(Document document)
    {
        var options = new List<(string? Page, int Index, string Title)> { (null, -1, document.Title) };
        foreach (var page in document.Pages)
        {
            options.Add((page.Id, -1, page.Title));
            int index = 0;
            foreach (var block in AuthoringEditorSession.BlocksForEditing(page))
                options.Add((page.Id, index++, $"{page.Title} · {EditorBlockCaption(block)}"));
        }
        int selected = await PickDesignerOptionAsync("AuthoringStructure", options.Select(item => item.Title).ToArray());
        if (selected >= 0) SelectEditorNode(options[selected].Page, options[selected].Index);
    }

    private async Task ShowDesignerToolsAsync(string page)
    {
        var groups = AuthoringDesigner.Toolbox;
        int group = await PickDesignerOptionAsync("AuthoringToolbox", groups.Select(item => UiText.Get(item.Label)).ToArray());
        if (group < 0) return;
        var tools = groups[group].Tools;
        int option = await PickDesignerOptionAsync(groups[group].Label, tools.Select(item => UiText.Get(item.Label)).ToArray());
        if (option < 0) return;
        string kind = tools[option].Kind;
        int index = _editorPage == page ? _editorBlock : -1;
        if (kind == "page")
        {
            _editorPage = _editor!.AddPage();
            _editorBlock = -1;
            _editorInspect = false;
            RenderEditor("content");
            return;
        }
        int? inserted = kind switch
        {
            "video" => await InsertDesignerVideoAsync(page, index),
            "image" or "audio" or "spreadsheet" => await InsertDesignerFileAsync(kind, page, index),
            "link" or "youtube" => await InsertDesignerLinkAsync(kind, page, index),
            _ => _editor!.InsertTool(page, index, kind)
        };
        if (inserted is not { } selection) return;
        _editorPage = page;
        _editorBlock = selection;
        _editorRow = 0;
        _editorInspect = kind is "text" or "heading";
        RenderEditor("content");
    }

    private async Task<int?> InsertDesignerVideoAsync(string page, int index) =>
        await PickDesignerOptionAsync("AuthoringToolVideo", [UiText.Get("AuthoringEmbedVideo"), UiText.Get("AuthoringLinkVideo")]) switch
        {
            0 => await InsertDesignerFileAsync("video", page, index),
            1 => await InsertDesignerLinkAsync("video", page, index),
            _ => null
        };

    private async Task<int?> InsertDesignerFileAsync(string kind, string page, int index)
    {
        string mediaType = kind switch { "image" => "image/*", "audio" => "audio/*", "video" => "video/mp4", _ => "*/*" };
        if (await PickEditorFilesAsync(mediaType) is not [var uri]) return null;
        if (kind == "image")
            return _editor!.InsertDesignerImage(page, index, await ReadEditorAttachmentAsync(uri, imagesOnly: true));
        string name = EditorFileName(uri);
        if (kind == "spreadsheet")
        {
            Dataset? dataset = null;
            await WithEditorFileAsync(uri, async (path, token) =>
            {
                var sheets = await Task.Run(() => AuthoringSpreadsheet.Sheets(path, token), token);
                int sheet = sheets.Length == 1 ? 0 : await PickDesignerOptionAsync("AuthoringSpreadsheetSheet", sheets);
                if (sheet >= 0) dataset = await Task.Run(() => AuthoringSpreadsheet.Read(path, sheet, token), token);
            }, AuthoringAttachment.MaxFileBytes);
            return dataset is null ? null : _editor!.InsertDesignerTable(page, index, dataset, Path.GetFileNameWithoutExtension(name));
        }
        using var source = ContentResolver!.OpenInputStream(uri) ?? throw new IOException(UiText.Get("FileProviderError"));
        byte[] bytes = await AuthoringDesigner.ReadMediaAsync(source, name, _editorJob!.Token);
        var form = Column();
        form.AddView(Label(_editor!.DescribeMediaSize(bytes.LongLength)));
        var title = EditField(form, "AuthoringTitleLabel", Path.GetFileNameWithoutExtension(name));
        var description = EditField(form, kind == "audio" ? "AuthoringMediaTranscript" : "AuthoringMediaDescription", "", multiline: true);
        return await ConfirmDesignerAsync(kind == "audio" ? "AuthoringToolAudio" : "AuthoringToolVideo", form)
            ? _editor.InsertDesignerMedia(page, index, name, bytes, title.Text ?? "", description.Text ?? "") : null;
    }

    private async Task<int?> InsertDesignerLinkAsync(string kind, string page, int index)
    {
        var form = Column();
        var title = EditField(form, "AuthoringTitleLabel", "");
        var address = EditField(form, kind switch { "youtube" => "AuthoringYouTubeAddress", "video" => "AuthoringVideoAddress", _ => "AuthoringLinkExternal" }, "");
        var pages = _editor!.Document.Pages;
        Spinner? target = null;
        if (kind == "link")
        {
            form.AddView(Label(UiText.Get("AuthoringLinkPage")));
            target = new Spinner(this);
            target.Adapter = new ArrayAdapter<string>(this, global::Android.Resource.Layout.SimpleSpinnerDropDownItem,
                pages.Select(item => item.Title).ToArray());
            form.AddView(target);
        }
        return await ConfirmDesignerAsync(kind switch { "youtube" => "AuthoringToolYouTube", "video" => "AuthoringLinkVideo", _ => "AuthoringToolLink" }, form)
            ? _editor.InsertDesignerLink(page, index, kind, title.Text ?? "", address.Text,
                target is null ? null : pages[target.SelectedItemPosition].Id) : null;
    }

    private async Task<int> PickDesignerOptionAsync(string title, string[] items)
    {
        var result = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var dialog = new AlertDialog.Builder(this).SetTitle(UiText.Get(title))!
            .SetItems(items, (_, args) => result.TrySetResult(args.Which))!
            .SetNegativeButton(UiText.Get("Cancel"), (_, _) => result.TrySetResult(-1))!.Create()!;
        dialog.DismissEvent += (_, _) => result.TrySetResult(-1);
        dialog.Show();
        return await result.Task;
    }

    private async Task<bool> ConfirmDesignerAsync(string title, LinearLayout form)
    {
        form.SetPadding(Dp(16), Dp(12), Dp(16), 0);
        var scroll = new ScrollView(this);
        scroll.AddView(form);
        var result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var dialog = new AlertDialog.Builder(this).SetTitle(UiText.Get(title))!.SetView(scroll)!
            .SetPositiveButton(UiText.Get("AuthoringToolInsert"), (_, _) => result.TrySetResult(true))!
            .SetNegativeButton(UiText.Get("Cancel"), (_, _) => result.TrySetResult(false))!.Create()!;
        dialog.DismissEvent += (_, _) => result.TrySetResult(false);
        dialog.Show();
        return await result.Task;
    }
}
