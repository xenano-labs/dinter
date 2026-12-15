// SPDX-License-Identifier: MPL-2.0
using Documentos;

namespace Dinter.Sdk;

/// <summary>Build a native document or open one with its embedded media.</summary>
public sealed class DinterDocument
{
    private readonly Document template;
    private readonly Dictionary<string, byte[]> media;
    private readonly List<DinterPage> pages = [];
    private long mediaBytes;

    public DinterDocument(string title)
        : this(new Document(Contract.Format, Contract.LiveVersion, title, []), new Dictionary<string, byte[]>()) { }

    public DinterDocument(Document definition, IReadOnlyDictionary<string, byte[]> resources)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentException.ThrowIfNullOrWhiteSpace(definition.Title);
        template = definition;
        media = new(resources, StringComparer.Ordinal);
        mediaBytes = media.Values.Sum(bytes => bytes.LongLength);
        foreach (var page in definition.Pages) pages.Add(new DinterPage(this, page));
    }

    public string Title => template.Title;
    public IReadOnlyList<DinterPage> Pages => pages.AsReadOnly();
    public IReadOnlyDictionary<string, byte[]> Resources => media.AsReadOnly();
    public Document Definition
    {
        get
        {
            var document = template with { Pages = pages.Select(page => page.Definition).ToArray() };
            // Use the reader's compatibility rules, including blocks nested inside groups and tabs.
            return document.Version == Contract.Version && DocumentPresentation.Version1Losses(document).Count > 0
                ? DocumentPresentation.Upgrade(document)
                : document;
        }
    }

    public static DinterDocument Open(string path)
    {
        var file = Package.Open(path);
        return new DinterDocument(file.Definition, file.Resources);
    }

    public static void Pack(string manifestPath, string destination) => Package.Pack(manifestPath, destination);

    public DinterPage AddPage(string title, string? id = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        if (id == null)
        {
            int number = pages.Count;
            do { id = $"page{++number}"; } while (pages.Any(page => page.Id == id));
        }
        if (!Contract.ValidId(id) || pages.Any(page => page.Id == id))
            throw new ArgumentException("Expected a unique page ID using ASCII letters, digits, '-' or '_'.", nameof(id));
        var page = new DinterPage(this, new Page(id, title, []));
        pages.Add(page);
        return page;
    }

    internal string Embed(string path, params string[] extensions)
    {
        string extension = Path.GetExtension(path).ToLowerInvariant();
        if (!extensions.Contains(extension)) throw new ArgumentException("Unsupported media extension.", nameof(path));
        int index = media.Count;
        string key;
        do { key = $"recursos/media{++index}{extension}"; } while (media.ContainsKey(key));
        using var stream = File.OpenRead(path);
        if (stream.Length > Package.MaxResource || stream.Length > Package.MaxTotal - mediaBytes)
            throw new InvalidDataException("Media exceeds Dinter package limits.");
        var bytes = new byte[(int)stream.Length];
        stream.ReadExactly(bytes);
        Package.ValidateResource(key, bytes);
        media.Add(key, bytes);
        mediaBytes += bytes.Length;
        return key;
    }

    public ReaderSession CreateSession()
    {
        var doc = Definition;
        Contract.Validate(doc);
        return new ReaderSession(doc);
    }

    public string[] Review()
    {
        var doc = Definition;
        Contract.Validate(doc);
        return PublicationReview.Issues(doc).ToArray();
    }

    /// <summary>Validate and save to a new file. Existing files are never overwritten.</summary>
    public void Save(string destination) => Package.Pack(Definition, media, destination);
}

public sealed class DinterPage
{
    private readonly DinterDocument owner;
    private readonly Page template;
    private readonly List<Block> blocks;

    internal DinterPage(DinterDocument owner, Page page)
    {
        this.owner = owner;
        template = page;
        blocks = new(page.Blocks);
    }

    public string Id => template.Id;
    public string Title => template.Title;
    public IReadOnlyList<Block> Blocks => blocks.AsReadOnly();
    internal Page Definition => template with { Blocks = blocks.ToArray() };

    public DinterPage AddBlock(Block block)
    {
        ArgumentNullException.ThrowIfNull(block);
        blocks.Add(block);
        return this;
    }

    public DinterPage AddHeading(string text) => AddBlock(new Block("text", Text: text,
        Style: new BlockStyle(FontSize: 28, FontWeight: 700)));

    public DinterPage AddText(string text) => AddBlock(new Block("text", Text: text));

    public DinterPage AddLink(string title, string pageId) => AddBlock(new Block("link", Title: title, Page: pageId));

    public DinterPage AddImage(string path, string? description = null)
    {
        description ??= Path.GetFileNameWithoutExtension(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        return AddBlock(new Block("image", Text: description, Resource: owner.Embed(path, ".png", ".jpg", ".jpeg")));
    }

    public DinterPage AddAudio(string path, string title, string transcript)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(transcript);
        return AddBlock(new Block("audio", Title: title, Text: transcript, Resource: owner.Embed(path, ".wav")));
    }

    public DinterPage AddVideo(string path, string title)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        return AddBlock(new Block("video", Title: title, Resource: owner.Embed(path, ".mp4")));
    }
}
