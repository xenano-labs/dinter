using System.Text.Json;

namespace Documentos;

// Protected text stays under local control. The model arranges references in reading order.
internal static class AuthoringOriginals
{
    internal static bool Requested(string message)
    {
        var prefix = message.TrimStart().Split((char[]?)null, 2)[0];
        return prefix.Equals("/conservar", StringComparison.OrdinalIgnoreCase) ||
               prefix.Equals("/preserve", StringComparison.OrdinalIgnoreCase);
    }

    internal sealed record Passage(string Key, string File, string Text);

    public static Passage[] Read(string request, IReadOnlyList<AuthoringAttachment> files)
    {
        if (!Requested(request)) return [];
        var result = new List<Passage>();
        int budget = AuthoringDraft.ContextLimit;
        void Add(string name, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            budget -= text.Length + name.Length + 48;
            Contract.Need(budget >= 0, UiText.Get("AuthoringAttachmentContext"));
            result.Add(new($"[[original-{result.Count + 1}]]", name, text));
        }
        foreach (var file in files)
        {
            if (file.Text is not { } text) continue;
            Contract.Need(text.Length <= AuthoringDraft.ContextLimit, UiText.Get("AuthoringAttachmentContext"));
            const string open = "[[literal]]", close = "[[/literal]]";
            if (!text.Contains(open, StringComparison.Ordinal))
            {
                Contract.Need(!text.Contains(close, StringComparison.Ordinal), UiText.Format("LiteralMismatch", file.Name));
                // Retain original line endings, spaces and punctuation across adjacent blocks.
                int start = 0;
                for (int i = 0; i < text.Length; i++)
                {
                    if (text[i] != '\n') continue;
                    if (i + 1 == text.Length || char.IsWhiteSpace(text[i + 1])) continue;
                    if (text.AsSpan(start, i + 1 - start).IsWhiteSpace()) continue;
                    Add(file.Name, text[start..(i + 1)]);
                    start = i + 1;
                }
                if (start > 0 && text.AsSpan(start).IsWhiteSpace())
                    result[^1] = result[^1] with { Text = result[^1].Text + text[start..] };
                else Add(file.Name, text[start..]);
                continue;
            }
            int offset = 0;
            while (true)
            {
                int begin = text.IndexOf(open, offset, StringComparison.Ordinal);
                int end = text.IndexOf(close, offset, StringComparison.Ordinal);
                if (begin < 0 && end < 0) break;
                Contract.Need(begin >= 0 && end > begin + open.Length &&
                    !text.AsSpan(begin + open.Length, end - begin - open.Length).Contains(open, StringComparison.Ordinal),
                    UiText.Format("LiteralMismatch", file.Name));
                string passage = text[(begin + open.Length)..end];
                Contract.Need(!string.IsNullOrWhiteSpace(passage), UiText.Format("LiteralMismatch", file.Name));
                Add(file.Name, passage);
                offset = end + close.Length;
            }
        }
        int line = request.IndexOf('\n');
        if (!files.Any(f => f.Text != null) && line >= 0)
            Add("message", request[(line + 1)..]);
        Contract.Need(result.Count != 0, UiText.Get("LiteralMissing"));
        return result.ToArray();
    }

    public static Document Restore(Document document, AuthoringTurn turn)
    {
        if (!Requested(turn.Message)) return document;
        // The serialized context is the exact snapshot sent to the provider.
        if (turn.Context.ValueKind != JsonValueKind.Object ||
            !turn.Context.TryGetProperty("originals", out var saved) || saved.ValueKind != JsonValueKind.Array ||
            saved.Deserialize<Passage[]>() is not { Length: > 0 } originals)
            throw new InvalidDataException(UiText.Get("LiteralMissing"));
        int next = 0;
        Block RestoreBlock(Block block)
        {
            if (block.Type == "text" && block.Text?.Contains("[[original-", StringComparison.Ordinal) == true)
            {
                var wanted = originals[Math.Min(next, originals.Length - 1)];
                Contract.Need(next < originals.Length && block.Text == wanted.Key && block.Spans == null &&
                    !(wanted.Text.Contains("{{", StringComparison.Ordinal) && block.Id != null &&
                        document.Live?.Bindings?.ContainsKey(block.Id) == true), UiText.Format("LiteralMismatch", wanted.File));
                next++;
                return block with { Text = wanted.Text };
            }
            return block.Blocks == null ? block : block with { Blocks = block.Blocks.Select(RestoreBlock).ToArray() };
        }
        var result = document with { Pages = document.Pages.Select(page => page with
            { Blocks = page.Blocks.Select(RestoreBlock).ToArray() }).ToArray() };
        if (next != originals.Length) throw new InvalidDataException(UiText.Format("LiteralMismatch", originals[next].File));
        Contract.Validate(result);
        return result;
    }
}
