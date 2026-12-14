using System.IO;
using System.Text.Json;
using System.Windows;

namespace Documentos.Viewer;

public partial class AuthoringView
{
    private void InsertGroup_Click(object sender, RoutedEventArgs e) => Run(() =>
        AppendBlock(new("group", Blocks: NewContents())));

    private void InsertInput_Click(object sender, RoutedEventArgs e) => Run(() =>
        AppendBlock(new("input", Id: NewId("input"), Title: UiText.Get("AuthoringToolInput"), InputKind: "text", Clearable: true)));

    private void InsertSelector_Click(object sender, RoutedEventArgs e) => Run(() =>
        AppendBlock(new("selector", Id: NewId("selector"), Title: UiText.Get("AuthoringToolSelector"),
            Options: [new(UiText.Get("AuthoringOptionAll"), JsonSerializer.SerializeToElement<object?>(null)),
                new(UiText.Format("AuthoringOptionNumber", 1), JsonSerializer.SerializeToElement(UiText.Format("AuthoringOptionNumber", 1)))])));

    private void InsertProgress_Click(object sender, RoutedEventArgs e) => Run(() =>
        AppendBlock(new("progress", Title: UiText.Get("AuthoringToolProgress"), Minimum: 0, Maximum: 100, Value: 50)));

    private void InsertTabs_Click(object sender, RoutedEventArgs e) => Run(() =>
        AppendBlock(new("tabs", Blocks: [NewTab(1), NewTab(2)])));

    private void InsertMetric_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        CommitEdits();
        if (_draft.Definition is not { } document) return;
        var table = Selection is { Path.Length: > 0 } selected && GetBlock(document, selected) is { Type: "table" } current
            ? current : document.AllBlocks().FirstOrDefault(block => block.Type == "table");
        if (table is null) throw new InvalidDataException(UiText.Get("AuthoringMetricNeedsTable"));
        InsertPreparedBlock(document, new("metric", Title: UiText.Get("AuthoringToolMetric"), Table: table.Id, Operation: "count"));
    });

    private static Block[] NewContents() => [AuthoringEditorSession.EmptyParagraph];
    private static Block NewTab(int number) => new("group", Title: UiText.Format("AuthoringTabNumber", number), Blocks: NewContents());
    private static string NewId(string prefix) => $"{prefix}-{Guid.NewGuid():N}";

    private void AddInteractiveActions(Block block, Page page, int index, Node node)
    {
        if (AuthoringDesigner.SettingsLabel(block.Type) is { } configuration)
            Add(configuration, () => ShowForm(configuration, doc => AuthoringDesigner.Settings(doc, page.Id, index)), BlockSettings);
        if (block.Type == "tabs")
            Add("AuthoringAddTab", () =>
            {
                CommitEdits();
                var doc = _draft.Definition!;
                int position = GetBlock(doc, node).Blocks!.Length;
                var revised = AuthoringDesigner.AddTab(doc, page.Id, index);
                Apply(revised, new(node.Page, [..node.Path, position]));
            }, BlockSettings);
        if (block.Type == "table")
            Add("AuthoringTableFilters", () => ShowForm("AuthoringTableFilters", doc => AuthoringDesigner.TableFilters(doc, page.Id, index)), BlockSettings);
    }

}
