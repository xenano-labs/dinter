using System.Globalization;
using System.Text;

namespace Documentos;

public static class RichTextEditing
{
    public static bool IsTitleText(Block block) => !string.IsNullOrWhiteSpace(block.Title) && block.Text == block.Title;

    public static string Text(Block block) => Normalize(block.Spans is { Length: > 0 } spans
        ? string.Concat(spans.Select(span => span.Text)) : block.Text ?? "");

    public static string Normalize(string value) => value.Replace("\r\n", "\n").Replace('\r', '\n');

    public static Block ReplaceSpans(Block block, IEnumerable<TextSpan> spans)
    {
        var normalized = spans.Where(span => span.Text.Length > 0).ToArray();
        return WithSpans(block, string.Concat(normalized.Select(span => span.Text)), normalized);
    }

    public static (int Start, int End) SelectionOrParagraph(string text, int start, int end)
    {
        if (start != end || text.Length == 0) return (start, end);
        int first = start == 0 ? 0 : text.LastIndexOf('\n', start - 1) + 1;
        int last = text.IndexOf('\n', start);
        if (last == first) return (start, end);
        return (first, last < 0 ? text.Length : last);
    }

    public static Block Replace(Block block, string text)
    {
        string before = Text(block);
        string after = Normalize(text);
        if (before == after) return block;
        if (block.Spans is null || after.Length == 0) return block with { Text = after, Spans = null };

        int[] oldOffsets = Offsets(before);
        int[] newOffsets = Offsets(after);
        int prefix = 0;
        while (prefix < oldOffsets.Length - 1 && prefix < newOffsets.Length - 1 &&
            Same(prefix, prefix)) prefix++;
        int oldSuffix = oldOffsets.Length - 1;
        int newSuffix = newOffsets.Length - 1;
        while (oldSuffix > prefix && newSuffix > prefix && Same(oldSuffix - 1, newSuffix - 1))
        {
            oldSuffix--;
            newSuffix--;
        }

        var spans = RenderSpans(block);
        if (prefix == oldSuffix)
        {
            // Repeated text can move the inferred insertion inside a link or note.
            // Prefer the start of that run if inserting there gives the same text.
            int position = 0;
            foreach (var span in spans)
            {
                if (position + span.Text.Length > oldOffsets[prefix])
                {
                    int boundary = Array.BinarySearch(oldOffsets, position);
                    int length = newSuffix - prefix;
                    if (boundary >= 0 && boundary < prefix &&
                        before.AsSpan(position).SequenceEqual(after.AsSpan(newOffsets[boundary + length])))
                    {
                        prefix = oldSuffix = boundary;
                        newSuffix = boundary + length;
                    }
                    break;
                }
                position += span.Text.Length;
            }
        }
        var replacement = after[newOffsets[prefix]..newOffsets[newSuffix]];
        var revised = Slice(spans, 0, oldOffsets[prefix]).ToList();
        if (replacement.Length > 0)
        {
            // Inherit only within one run. Typing at a boundary must not extend a link or note.
            int start = oldOffsets[prefix], end = oldOffsets[oldSuffix], position = 0;
            TextSpan insert = new(replacement);
            foreach (var span in spans)
            {
                int next = position + span.Text.Length;
                if (start >= position && end <= next &&
                    (start < end || (start > position && start < next)))
                {
                    insert = start == position && end == next
                        ? span with { Text = replacement, Page = null, Url = null, Note = null }
                        : span with { Text = replacement };
                    break;
                }
                position = next;
            }
            revised.Add(insert);
        }
        revised.AddRange(Slice(spans, oldOffsets[oldSuffix], before.Length));
        return WithSpans(block, after, revised);

        bool Same(int left, int right) => before.AsSpan(oldOffsets[left], oldOffsets[left + 1] - oldOffsets[left])
            .SequenceEqual(after.AsSpan(newOffsets[right], newOffsets[right + 1] - newOffsets[right]));
    }

    public static Block Format(Block block, int start, int end, string command, string? target = null)
    {
        string text = Text(block);
        int[] offsets = Offsets(text);
        Contract.Need(start >= 0 && end <= text.Length && start < end, UiText.Get("PresentationSelectText"));
        start = offsets.Last(offset => offset <= start);
        end = offsets.First(offset => offset >= end);
        var spans = RenderSpans(block);
        var selection = Slice(spans, start, end).ToArray();
        Func<TextSpan, TextSpan> change = command switch
        {
            "bold" => Toggle(span => span.Bold, (span, value) => span with { Bold = value }),
            "italic" => Toggle(span => span.Italic, (span, value) => span with { Italic = value }),
            "code" => Toggle(span => span.Code, (span, value) => span with { Code = value }),
            "highlight" => Toggle(span => span.Highlight, (span, value) => span with { Highlight = value }),
            "page" => span => span with { Page = target, Url = null, Note = null },
            "url" => span => span with { Url = target, Page = null, Note = null },
            "clearNote" => span => span with { Note = null },
            "note" => span => span with { Note = target, Page = null, Url = null },
            "unlink" => span => span with { Url = null, Page = null, Note = null },
            _ => throw new ArgumentException("Unknown text formatting command.", nameof(command))
        };
        return WithSpans(block, text, Slice(spans, 0, start).Concat(selection.Select(change))
            .Concat(Slice(spans, end, text.Length)));

        Func<TextSpan, TextSpan> Toggle(Func<TextSpan, bool?> get, Func<TextSpan, bool?, TextSpan> set)
        {
            bool? value = selection.All(span => get(span) == true) ? null : true;
            return span => set(span, value);
        }
    }

    internal static Block Canonicalize(Block block) => block.Spans is { Length: > 0 }
        ? WithSpans(block, Text(block), RenderSpans(block))
        : block with { Text = Text(block) };

    private static int[] Offsets(string text) => [.. StringInfo.ParseCombiningCharacters(text), text.Length];

    public static IEnumerable<TextSpan> RenderSpans(Block block)
    {
        bool precedingCarriageReturn = false;
        foreach (var span in block.Spans ?? [new(Text(block))])
        {
            string value = precedingCarriageReturn && span.Text.StartsWith('\n') ? span.Text[1..] : span.Text;
            precedingCarriageReturn = span.Text.EndsWith('\r');
            if (value.Length > 0) yield return span with { Text = Normalize(value) };
        }
    }

    private static IEnumerable<TextSpan> Slice(IEnumerable<TextSpan> spans, int start, int end)
    {
        int position = 0;
        foreach (var span in spans)
        {
            int next = position + span.Text.Length;
            if (Math.Max(start, position) < Math.Min(end, next))
                yield return span with { Text = span.Text[(Math.Max(start, position) - position)..(Math.Min(end, next) - position)] };
            position = next;
            if (position >= end) yield break;
        }
    }

    private static Block WithSpans(Block block, string text, IEnumerable<TextSpan> spans)
    {
        var compact = new List<TextSpan>();
        TextSpan? current = null;
        StringBuilder? run = null;
        foreach (var span in spans)
        {
            if (current is not null && (span with { Text = current.Text }) == current)
            {
                (run ??= new StringBuilder(current.Text)).Append(span.Text);
                continue;
            }
            FinishRun();
            current = span;
        }
        FinishRun();
        return block with { Text = text, Spans = compact.Count == 0 || compact.Count == 1 && compact[0] == new TextSpan(text)
            ? null : compact.ToArray() };

        void FinishRun()
        {
            if (current is not null) compact.Add(run is null ? current : current with { Text = run.ToString() });
            run = null;
        }
    }
}
