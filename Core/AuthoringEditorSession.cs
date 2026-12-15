namespace Documentos;

public sealed class AuthoringEditorSession : IDisposable
{
    public static Block EmptyParagraph { get; } = new("text", Text: "");

    private AuthoringDraft _draft = new();
    private readonly bool _startEmpty;
    private readonly List<AuthoringMessage> _history = [];
    private IAuthoringProvider? _lastProvider;
    private string _conversation = Guid.NewGuid().ToString("N");
    private int _providerMessages;
    private bool _initialImport;
    private bool _includeDraft;
    private string? _recoveryDirectory;

    public AuthoringEditorSession(bool startEmpty = false, string? recoveryDirectory = null)
    {
        _startEmpty = startEmpty;
        _recoveryDirectory = recoveryDirectory;
        NewDocument();
    }

    public bool HasDocument => _draft.Definition is not null;
    public Document Document => _draft.Definition ?? throw new InvalidOperationException(UiText.Get("AuthoringBegin"));
    public IReadOnlyList<AuthoringAttachment> Attachments => _draft.Attachments;
    public IReadOnlyList<AuthoringMessage> History => _history;
    public bool IsDirty { get; private set; }
    public bool HasHtmlSource => _draft.Source is not null;
    public bool CanUndo => _draft.CanUndo;
    public bool CanRedo => _draft.CanRedo;
    public string? RecoveryError => _draft.RecoveryError;
    public AuthoringProposal? Proposal { get; private set; }

    public void SetRecoveryDirectory(string directory)
    {
        _recoveryDirectory = directory;
        _draft.EnableRecovery(directory);
    }

    public void NewDocument()
    {
        _draft.Dispose();
        _draft = _startEmpty ? new AuthoringDraft() : AuthoringDraft.CreateBlank();
        if (_recoveryDirectory is { } directory) _draft.EnableRecovery(directory);
        ResetConversation();
        _initialImport = _includeDraft = IsDirty = false;
    }

    internal static Document CreateBlankDocument()
    {
        string title = UiText.Get("AuthoringNewDocument");
        return new(Contract.Format, Contract.LiveVersion, title, [NewPage("page-1", title)]);
    }

    public void Open(string path)
    {
        if (!DocumentDelivery.CanOpen(path) && Path.GetExtension(path).ToLowerInvariant() is not (".htm" or ".html"))
            throw new InvalidDataException(UiText.Get("AuthoringOpen"));
        _draft.Open(path);
        ResetConversation();
        _initialImport = IsDirty = HasHtmlSource;
        _includeDraft = true;
    }

    public void Open(PublishedDocument publication)
    {
        _draft.Load(publication.Definition, publication.Resources, null, []);
        ResetConversation();
        _initialImport = IsDirty = false;
        _includeDraft = true;
    }

    public void Apply(string manifest) => Apply(AuthoringDraft.ParseManifest(manifest));

    public void Edit(Func<Document, Document> update) => Apply(update(Document));

    public bool Undo() => Restore(_draft.Undo);
    public bool Redo() => Restore(_draft.Redo);

    public bool RecoverLatest()
    {
        if (!_draft.RecoverLatest()) return false;
        ResetConversation();
        _initialImport = false;
        _includeDraft = IsDirty = true;
        return true;
    }

    private bool Restore(Func<bool> restore)
    {
        if (!restore()) return false;
        _includeDraft = IsDirty = true;
        return true;
    }

    public void Dispose() => _draft.Dispose();

    public void ClearRecovery() => _draft.ClearRecovery();

    public string AddPage()
    {
        string id = "page-" + Guid.NewGuid().ToString("N");
        var document = _draft.Definition ?? new Document(Contract.Format, Contract.Version, UiText.Get("AuthoringNewDocument"), []);
        Apply(DocumentPresentation.Upgrade(document) with { Pages = [.. document.Pages, NewPage(id, UiText.Get("AuthoringNewPage"))] });
        return id;
    }

    public void UpdateDocument(string title, string description) => Apply(Document with { Title = title, Description = description });

    public void UpdateContent(string title, string pageId, string pageTitle, int blockIndex, string text,
        string? blockTitle = null, string? target = null, int row = -1, IReadOnlyList<string>? cells = null)
    {
        var pages = Document.Pages.ToArray();
        int index = Array.FindIndex(pages, page => page.Id == pageId);
        var page = pages[index];
        string? dataset = null;
        var blocks = ChangeBlock(page.Blocks, blockIndex, block =>
        {
            dataset = block.Dataset;
            if (block.Type == "text") block = RichTextEditing.Replace(block, text);
            if (target is not null)
                block = pages.Any(item => item.Id == target)
                    ? block with { Page = target, Url = null }
                    : block with { Page = null, Url = target };
            return blockTitle is null ? block : block with { Title = string.IsNullOrWhiteSpace(blockTitle) ? null : blockTitle };
        });
        pages[index] = page with { Title = pageTitle, Blocks = blocks };
        var revised = Document with { Title = title, Pages = pages };
        if (revised.Version == Contract.Version && revised.AllBlocks().Any(block =>
            block.Type == "text" && string.IsNullOrWhiteSpace(block.Text)))
            revised = DocumentPresentation.Upgrade(revised);
        Apply(cells is not null && dataset is not null ? AuthoringTable.Edit(revised, dataset, row, cells) : revised);
    }

    public static IEnumerable<Block> BlocksForEditing(Page page) => global::Documentos.Document.Walk(page.Blocks);

    public static string BlockCaption(Block block)
    {
        string title = block.Title ?? block.Text?.Split('\n', 2)[0] ?? block.Type;
        title = ShortCaption(title);
        return block.Type == "table" ? UiText.Format("AuthoringTableCaption", title) : title;
    }

    public static string ShortCaption(string text) => DocumentPresentation.ShortCaption(text);

    public void ResetTableWidth(string id, int index)
    {
        var pages = Document.Pages.ToArray();
        int pageIndex = Array.FindIndex(pages, page => page.Id == id);
        var page = pages[pageIndex];
        pages[pageIndex] = page with { Blocks = ChangeBlock(page.Blocks, index, AuthoringTable.UseAvailableWidth) };
        Apply(Document with { Pages = pages });
    }

    public void RemoveBlock(string id, int index, bool addPlaceholder = true)
    {
        var pages = Document.Pages.ToArray();
        int pageIndex = Array.FindIndex(pages, page => page.Id == id);
        var page = pages[pageIndex];
        var blocks = ChangeBlock(page.Blocks, index, _ => null);
        if (blocks.Length == 0)
        {
            Contract.Need(addPlaceholder, UiText.Get("AuthoringLastBlock"));
            blocks = [EmptyParagraph];
        }
        pages[pageIndex] = page with { Blocks = blocks };
        var updated = Document with { Pages = pages };
        Apply(blocks is [var first] && first == EmptyParagraph ? DocumentPresentation.Upgrade(updated) : updated);
    }

    private static Block[] ChangeBlock(Block[] blocks, int index, Func<Block, Block?> change)
    {
        if (index < 0) return blocks;
        int visited = 0;
        bool replaced = false;
        return Visit(blocks);

        Block[] Visit(Block[] items) => items.Select(VisitBlock).OfType<Block>().ToArray();

        Block? VisitBlock(Block block)
        {
            if (replaced) return block;
            if (visited++ == index)
            {
                replaced = true;
                return change(block);
            }
            if (block.Blocks is not { Length: > 0 } children) return block;
            var revised = Visit(children);
            return revised.Length == 0 && block.Type is "section" or "group" or "tabs" ? null : block with
            {
                Blocks = revised, Default = block.Type == "tabs" ? Math.Clamp(block.Default, 0, Math.Max(0, revised.Length - 1)) : block.Default
            };
        }
    }

    public int AddText(string id, string? text = null) => AppendBlock(id, new("text", Text: text ?? ""));

    public int InsertTool(string pageId, int selected, string kind, bool before = false)
    {
        var (document, block) = AuthoringDesigner.Create(Document, kind);
        return InsertBlock(document, pageId, selected, block, before);
    }

    public int InsertDesignerLink(string pageId, int selected, string kind, string title, string? address,
        string? targetPage = null, bool before = false)
    {
        address = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
        if (kind == "youtube" && YouTubeVideo.FromLink(address) is null)
            throw new InvalidDataException(UiText.Get("AuthoringYouTubeAddress"));
        return InsertBlock(Document, pageId, selected, new(kind == "video" ? "video" : "link",
            Title: title.Trim(), Page: address is null ? targetPage : null, Url: address), before);
    }

    public int InsertDesignerTable(string pageId, int selected, Dataset data, string title, bool before = false)
    {
        string suffix = Guid.NewGuid().ToString("N");
        string dataset = "data-" + suffix;
        var updated = Document with { Data = new(Document.Datasets, StringComparer.Ordinal) { [dataset] = data } };
        return InsertBlock(updated, pageId, selected,
            new("table", Id: "table-" + suffix, Title: title, Dataset: dataset, Search: true, Sort: true), before);
    }

    public int InsertDesignerImage(string pageId, int selected, AuthoringAttachment image, bool before = false) =>
        InsertResource(pageId, selected, image, new("image", Text: Path.GetFileNameWithoutExtension(image.Name),
            Resource: image.Resource), before);

    public int InsertDesignerMedia(string pageId, int selected, string name, byte[] bytes, string title,
        string description, bool before = false)
    {
        string extension = Path.GetExtension(name).ToLowerInvariant();
        bool audio = extension == ".wav";
        Contract.Need(audio || extension == ".mp4", UiText.Get("AuthoringSupportedFiles"));
        Contract.Need(bytes.Length <= Package.MaxResource,
            UiText.Format("AuthoringMediaLimit", Package.MaxResource / (1024 * 1024)));
        string resource = $"recursos/{Guid.NewGuid():N}{extension}";
        Package.ValidateResource(resource, bytes);
        var media = new AuthoringAttachment(name, null, resource, audio ? "audio/wav" : "video/mp4", bytes);
        return InsertResource(pageId, selected, media, new(audio ? "audio" : "video", Title: title.Trim(),
            Text: description.Trim(), Resource: resource), before);
    }

    public string DescribeMediaSize(long length)
    {
        static string MiB(long bytes) => (bytes / (1024d * 1024)).ToString("0.##", System.Globalization.CultureInfo.CurrentCulture);
        return UiText.Format("AuthoringEmbedSize", MiB(length),
            MiB(length + Preview().Resources.Values.Sum(bytes => bytes.LongLength) +
                System.Text.Encoding.UTF8.GetByteCount(AuthoringDraft.Manifest(Document))));
    }

    private int InsertResource(string pageId, int selected, AuthoringAttachment attachment, Block block, bool before)
    {
        _draft.Attach(attachment);
        try { return InsertBlock(Document, pageId, selected, block, before); }
        finally { _draft.Detach(attachment); }
    }

    private int InsertBlock(Document document, string pageId, int selected, Block inserted, bool before)
    {
        var pages = document.Pages.ToArray();
        int index = Array.FindIndex(pages, page => page.Id == pageId);
        var page = pages[index];
        int visited = 0;
        bool changed = false;
        Block[] blocks = selected < 0 ? Append(page.Blocks) : Visit(page.Blocks, null);
        if (selected >= 0 && !changed) blocks = Append(blocks);
        pages[index] = page with { Blocks = blocks };
        var revised = document with { Pages = pages };
        if (revised.Version == Contract.Version && (inserted is { Type: "video", Resource: not null } ||
            inserted.Type == "text" && string.IsNullOrWhiteSpace(inserted.Text) || inserted.Blocks is not null))
            revised = DocumentPresentation.Upgrade(revised);
        var assets = _draft.AssetsFor(revised);
        Contract.Need(assets.Values.Sum(bytes => bytes.LongLength) +
            System.Text.Encoding.UTF8.GetByteCount(AuthoringDraft.Manifest(revised)) <= Package.MaxTotal,
            UiText.Format("AuthoringMediaTotalLimit", Package.MaxTotal / (1024 * 1024)));
        int result = Array.FindIndex(BlocksForEditing(pages[index]).ToArray(), item => ReferenceEquals(item, inserted));
        Apply(revised);
        return result;

        Block[] Append(Block[] items) => items is [var first] && first == EmptyParagraph ? [inserted] : [..items, inserted];
        Block[] Visit(Block[] items, Block? parent)
        {
            for (int position = 0; position < items.Length; position++)
            {
                var item = items[position];
                if (visited++ == selected)
                {
                    if (!before && item.Type is "section" or "group")
                    {
                        var copy = (Block[])items.Clone();
                        copy[position] = item with { Blocks = Append(item.Blocks!) };
                        changed = true;
                        return copy;
                    }
                    if (parent?.Type == "tabs") return items;
                    changed = true;
                    if (item == EmptyParagraph && items.Length == 1) return [inserted];
                    int slot = before ? position : position + 1;
                    return [..items[..slot], inserted, ..items[slot..]];
                }
                if (item.Blocks is not { } nested) continue;
                var children = Visit(nested, item);
                if (!changed) continue;
                var revised = (Block[])items.Clone();
                revised[position] = item with { Blocks = children };
                return revised;
            }
            return items;
        }
    }

    public int InsertImage(string id, AuthoringAttachment attachment) =>
        AppendBlock(id, new("image", Text: attachment.Name,
            Resource: attachment.Resource ?? throw new InvalidDataException(UiText.Get("AuthoringSelectImage"))));

    public void Attach(AuthoringAttachment attachment) => _draft.Attach(attachment);
    public Task<string> AttachFilesAsync<T>(IEnumerable<T> sources, Func<T, Task<AuthoringAttachment>> read, CancellationToken token) =>
        _draft.AttachFilesAsync(sources, read, token);
    public void Detach(AuthoringAttachment attachment) => _draft.Detach(attachment);

    public void Save(string path, bool replace = false) => _draft.Save(path, replace);
    public void MarkSaved()
    {
        _draft.ClearRecovery();
        IsDirty = false;
    }
    public PublishedDocument Preview() => new(Document, _draft.AssetsFor(Document),
        System.Text.Encoding.UTF8.GetBytes(AuthoringDraft.Manifest(Document)));

    public static string NormalizePrompt(string message) =>
        AuthoringOriginals.Requested(message) ? message.TrimStart() : message.Trim();

    public async Task<AuthoringReply> SendAsync(IAuthoringProvider provider, string message, bool shareImages,
        CancellationToken token, Action<string>? activity = null, bool reviewChanges = false)
    {
        message = NormalizePrompt(message);
        Contract.Need(message.Length is > 0 and <= 20_000, UiText.Get("AuthoringQueryLimit"));
        if (!ReferenceEquals(_lastProvider, provider))
        {
            _lastProvider = provider;
            _providerMessages = 0;
            _conversation = Guid.NewGuid().ToString("N");
        }
        var draft = _draft;
        using var snapshot = reviewChanges ? draft.SnapshotForAssistant() : null;
        var source = snapshot ?? draft;
        var baseline = source.Definition;
        string conversation = _conversation;
        bool includeDraft = _includeDraft;
        bool initialImport = _initialImport;
        var history = _history.TakeLast(_providerMessages).ToArray();
        activity?.Invoke(UiText.Get("AuthoringPreparingRequest"));
        var (context, images) = await Task.Run(() =>
        {
            var payload = source.BuildContext(shareImages && provider.SupportsImageInput, out var attachments, includeDraft, message);
            return (payload, attachments);
        }, token);
        var turn = new AuthoringTurn(message, context, images, conversation, history,
            AuthoringGeneration.WantsDocument(message) || initialImport && message == UiText.Get("AuthoringInitialPrompt"));
        var reply = await AuthoringGeneration.GenerateAsync(provider, turn, token, activity);
        token.ThrowIfCancellationRequested();
        activity?.Invoke(UiText.Get("AuthoringCheckingReply"));
        reply = await Task.Run(() => source.ApplyProviderReply(reply, turn, initialImport, token), token);
        token.ThrowIfCancellationRequested();
        if (conversation != _conversation) return reply with { Document = null };
        if (reply.Document is { } document)
        {
            if (reviewChanges) Proposal = new(draft, baseline, document);
            else MarkProposalApplied();
        }
        _history.Add(new("user", message));
        _history.Add(new("assistant", reply.Message.Length <= 2000 ? reply.Message : reply.Message[..2000]));
        if (_history.Count > 12) _history.RemoveRange(0, _history.Count - 12);
        _providerMessages = Math.Min(12, _providerMessages + 2);
        return reply;
    }

    public void ApplyProposal()
    {
        if (Proposal is not { } proposal) return;
        proposal.Apply();
        Proposal = null;
        MarkProposalApplied();
    }

    public void DiscardProposal() => Proposal = null;

    private void MarkProposalApplied()
    {
        _initialImport = false;
        _includeDraft = IsDirty = true;
    }

    private int AppendBlock(string id, Block block)
    {
        var pages = Document.Pages.ToArray();
        int index = Array.FindIndex(pages, page => page.Id == id);
        var page = pages[index];
        bool empty = page.Blocks is [var first] && first == EmptyParagraph;
        pages[index] = page with { Blocks = empty ? [block] : [.. page.Blocks, block] };
        var updated = Document with { Pages = pages };
        Apply(block is { Type: "text" } && string.IsNullOrWhiteSpace(block.Text) ? DocumentPresentation.Upgrade(updated) : updated);
        return empty ? 0 : BlocksForEditing(page).Count();
    }

    private void Apply(Document document)
    {
        if (_draft.Definition is { } current && AuthoringDraft.Manifest(document) == AuthoringDraft.Manifest(current)) return;
        _draft.Apply(document);
        _includeDraft = IsDirty = true;
    }

    private void ResetConversation()
    {
        Proposal = null;
        _history.Clear();
        _providerMessages = 0;
        _conversation = Guid.NewGuid().ToString("N");
    }

    private static Page NewPage(string id, string title) =>
        new(id, title, [EmptyParagraph]);

    public static string BlockText(Block block) => RichTextEditing.Text(block);
}

public static class AuthoringFile
{
    public static string AttachmentName(string name) =>
        Path.GetFileName(name.Replace('\\', '/')) is { Length: > 0 } file && file is not ("." or "..")
            ? file : throw new InvalidDataException(UiText.Get("AuthoringSupportedFiles"));

    public static async Task StageAsync(Stream stream, string path, long limit, CancellationToken token)
    {
        await using var target = File.Create(path);
        byte[] buffer = new byte[64 * 1024];
        while (await stream.ReadAsync(buffer, token) is > 0 and var count)
        {
            if (target.Length + count > limit) throw new InvalidDataException(UiText.Get("FileTooLarge"));
            await target.WriteAsync(buffer.AsMemory(0, count), token);
        }
    }
}
