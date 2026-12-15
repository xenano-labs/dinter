using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Documentos.Viewer;

public sealed class CanvasTextEditor : RichTextBox
{
    private bool _loading;
    internal bool IsLoading => _loading;
    internal bool IsEdited { get; private set; }
    internal string Text => ReadBetween(Document.ContentStart, Document.ContentEnd);

    public CanvasTextEditor()
    {
        IsInactiveSelectionHighlightEnabled = true;
        DataObject.AddPastingHandler(this, (_, args) =>
        {
            if (args.SourceDataObject.GetDataPresent(DataFormats.UnicodeText))
                args.FormatToApply = DataFormats.UnicodeText;
            else args.CancelCommand();
        });
    }

    protected override void OnTextChanged(TextChangedEventArgs e)
    {
        if (!_loading) IsEdited = true;
        base.OnTextChanged(e);
    }

    internal void LoadBlock(Block? block)
    {
        _loading = true;
        try
        {
            var paragraph = new Paragraph { Margin = new(0) };
            if (block is not null)
                foreach (var span in RichTextEditing.RenderSpans(block))
                    AppendSpan(paragraph.Inlines, span);
            Document = new FlowDocument(paragraph) { PagePadding = new(0) };
            FontSize = block is not null && RichTextEditing.IsTitleText(block) ? 20 : 16;
            IsEdited = false;
        }
        finally { _loading = false; }
    }

    internal (int Start, int End) SelectionOffsets() =>
        (ReadBetween(Document.ContentStart, Selection.Start).Length, ReadBetween(Document.ContentStart, Selection.End).Length);

    internal void SelectOffsets(int start, int end) => Selection.Select(PositionAt(start), PositionAt(end));

    internal Block ReadBlock(Block block)
    {
        if (!IsEdited) return block;
        return RichTextEditing.ReplaceSpans(block, ReadSpans());
    }

    internal static Run StyledRun(TextSpan span)
    {
        var run = new Run(span.Text);
        ApplyMarks(run, span);
        return run;
    }

    private static void AppendSpan(InlineCollection target, TextSpan span)
    {
        var collection = target;
        if (span.Page is not null || span.Url is not null || span.Note is not null)
        {
            var link = new Hyperlink { Tag = span };
            target.Add(link);
            collection = link.Inlines;
        }
        string[] lines = span.Text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (i > 0)
            {
                var separator = new LineBreak();
                ApplyMarks(separator, span);
                collection.Add(separator);
            }
            if (lines[i].Length > 0) collection.Add(StyledRun(span with { Text = lines[i] }));
        }
    }

    private static void ApplyMarks(TextElement element, TextSpan span)
    {
        if (span.Bold == true) element.FontWeight = FontWeights.Bold;
        if (span.Italic == true) element.FontStyle = FontStyles.Italic;
        if (span.Code == true) element.FontFamily = new FontFamily("Consolas");
        if (span.Highlight == true) element.Background = Brushes.LightGoldenrodYellow;
    }

    private IEnumerable<TextSpan> ReadSpans()
    {
        bool first = true;
        foreach (var paragraph in Paragraphs(Document.Blocks))
        {
            if (!first) yield return new("\n");
            first = false;
            foreach (var span in ReadInlines(paragraph.Inlines, null))
                yield return span;
        }
    }

    private static IEnumerable<Paragraph> Paragraphs(BlockCollection blocks)
    {
        foreach (var block in blocks)
        {
            if (block is Paragraph paragraph) yield return paragraph;
            else if (block is Section section)
                foreach (var child in Paragraphs(section.Blocks)) yield return child;
            else if (block is System.Windows.Documents.List list)
                foreach (var item in list.ListItems)
                    foreach (var child in Paragraphs(item.Blocks)) yield return child;
        }
    }

    private static IEnumerable<TextSpan> ReadInlines(InlineCollection inlines, TextSpan? link)
    {
        foreach (Inline inline in inlines)
        {
            if (inline is System.Windows.Documents.Span container)
            {
                foreach (var styled in ReadInlines(container.Inlines, container.Tag as TextSpan ?? link))
                    yield return styled;
                continue;
            }
            string value = inline switch { Run run => RichTextEditing.Normalize(run.Text), LineBreak => "\n", _ => "" };
            if (value.Length > 0)
                yield return new(value, inline.FontWeight == FontWeights.Bold ? true : null,
                    inline.FontStyle == FontStyles.Italic ? true : null,
                    inline.FontFamily.Source == "Consolas" ? true : null,
                    Equals(inline.Background, Brushes.LightGoldenrodYellow) ? true : null, link?.Page, link?.Url, link?.Note);
        }
    }

    private string ReadBetween(TextPointer start, TextPointer end)
    {
        TextPointer last = Document.Blocks.LastBlock?.ContentEnd ?? Document.ContentEnd;
        if (end.CompareTo(last) > 0) end = last;
        if (start.CompareTo(end) >= 0) return "";
        return RichTextEditing.Normalize(new TextRange(start, end).Text);
    }

    private TextPointer PositionAt(int offset)
    {
        TextPointer start = Document.ContentStart;
        TextPointer end = Document.Blocks.LastBlock?.ContentEnd ?? Document.ContentEnd;
        int left = 0, right = start.GetOffsetToPosition(end);
        while (left < right)
        {
            int middle = left + (right - left) / 2;
            var candidate = start.GetPositionAtOffset(middle)!;
            if (ReadBetween(start, candidate).Length < offset) left = middle + 1;
            else right = middle;
        }
        return start.GetPositionAtOffset(left) ?? end;
    }
}
