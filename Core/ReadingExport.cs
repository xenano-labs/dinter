using System.Text;
using System.Text.Json;

namespace Documentos;

public sealed record ReadingField(string Id, string Label, string Kind, object Value, string? Unit = null);

public sealed partial class ReaderSession
{
    public bool HasAnswers => document.AllBlocks().Any(b => b.Type is "input" or "selector" ||
        b.Type == "table" && b.Compare) || Engine?.UsesVisits == true;
    public bool HasSelections => document.Pages.Any(page => ShareableBlocks(page.Blocks, activeTabOnly:false)
        .Any(b => b.Type == "table" && b.Compare && Selected(b).Count > 0));
    public bool CanShare(Page page) => ShareableBlocks(page.Blocks, activeTabOnly:true).Any(b =>
        Rememberable(b) || b.Type == "selector" || b.Type == "table" && b.Compare && Selected(b).Count > 0);

    private IEnumerable<Block> ShareableBlocks(Block[] blocks, bool activeTabOnly)
    {
        foreach (var block in blocks)
        {
            if (!Shown(block)) continue;
            yield return block;
            if (block.Blocks is not { } children) continue;
            if (activeTabOnly && block.Type == "tabs") children = [children[Tab(block)]];
            foreach (var child in ShareableBlocks(children, activeTabOnly)) yield return child;
        }
    }

    // Build an immutable snapshot. The save command uses exactly the reviewed JSON.
    public IReadOnlyList<ReadingField> ExportFields(Page page)
    {
        var fields = new List<ReadingField>();
        int budget = 1000000;
        void Include(ReadingField field)
        {
            budget -= JsonSerializer.SerializeToUtf8Bytes(field).Length;
            Contract.Need(budget >= 0 && fields.Count < 512,UiText.Get("LiveTooMany"));
            fields.Add(field);
        }
        foreach (var b in ShareableBlocks(page.Blocks, activeTabOnly:true))
        {
            if ((Rememberable(b) || b.Type=="selector") && Engine?.Answer(b) is { } answer)
                Include(new(b.Id!,b.Title ?? b.Id!,b.InputKind ?? "selector",answer));
            if (b.Type=="table" && b.Compare)
            {
                var rows = Selected(b);
                if (rows.Count==0) continue;
                foreach (var column in Columns(b))
                {
                    var cells = rows.Select(r => new { row = r.Index,
                        value = r.Value(column.Id) is {ValueKind:not JsonValueKind.Undefined} v ? v : (JsonElement?)null }).ToArray();
                    Include(new(b.Id+"."+column.Id,(b.Title ?? b.Id)+" · "+column.Label,"selection",cells,column.Unit));
                }
            }
        }
        return fields;
    }

    public static string ReviewJson(IEnumerable<ReadingField> selected)
    {
        using var buffer = new MemoryStream();
        Contract.WriteJson(buffer,new { format="dinter-answers", version=1, fields=selected.ToArray() });
        return Encoding.UTF8.GetString(buffer.ToArray());
    }
}
