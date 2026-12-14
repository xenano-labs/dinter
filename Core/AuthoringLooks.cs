namespace Documentos;

// Each choice expands to standard style properties. Files need no preset catalogue at read time.
public static class AuthoringLooks
{
    private sealed record Palette(string Ink, string Paper, string Accent, string Tint, string Rule);

    private static readonly Dictionary<string, Palette> Palettes = new()
    {
        ["PresentationAtlas"] = new("#142B45", "#F5F8FC", "#14519B", "#E6F0FC", "#B6CEE6"),
        ["PresentationFolio"] = new("#39291E", "#FFFBF2", "#813B21", "#F9ECD8", "#DCC8AA"),
        ["PresentationGrove"] = new("#163533", "#F5FAF8", "#00614F", "#E2F3EC", "#A9D6C6")
    };

    private const string Keep = "PresentationKeep";
    private static InspectorField Choice(string label, params string[] keys)
    {
        string[] options = [Keep, ..keys];
        return new(label, Keep, options, options.Select(key => UiText.Get(key)).ToArray());
    }

    public static PresentationInspector Theme(Document source) => new(
        [Choice("PresentationLook", Palettes.Keys.ToArray())], values =>
        {
            if (values[0] == Keep) return source;
            var colors = Palettes[values[0]];
            var doc = DocumentPresentation.Upgrade(source);
            var page = doc.Theme?.Page ?? new BlockStyle();
            var text = doc.Theme?.Text ?? new BlockStyle();
            var group = doc.Theme?.Group ?? new BlockStyle();
            return doc with { Theme = new(
                page with { Background = colors.Paper, Foreground = colors.Ink, MaxWidth = 1000,
                    Padding = [20, 16, 20, 16] },
                text with { Foreground = colors.Ink, Background = null, FontSize = 17, FontWeight = 400,
                    Margin = [0, 4, 0, 10] },
                group with { Background = "#FFFFFF", Foreground = colors.Ink, BorderColor = colors.Rule,
                    BorderWidth = 1, Radius = 10, Padding = [14, 14, 14, 14] }) };
        });

    public static PresentationInspector Paragraph(Document source, string page, int index) => new(
        [Choice("PresentationRole", "PresentationHeadline", "PresentationSubhead", "PresentationLead",
            "PresentationBody", "PresentationAside", "PresentationCaption")], values =>
        {
            if (values[0] == Keep) return source;
            var colors = Palettes.Values.FirstOrDefault(p => p.Paper == source.Theme?.Page?.Background)
                ?? Palettes["PresentationAtlas"];
            return AuthoringPresentation.Replace(source, page, index, block =>
            {
                if (block.Type != "text") throw new InvalidDataException(UiText.Get("AuthoringSelectedBlock"));
                var style = new BlockStyle(FontFamily: block.Style?.FontFamily,
                    Alignment: block.Style?.Alignment, MaxWidth: block.Style?.MaxWidth);
                var role = values[0] switch
                {
                    "PresentationHeadline" => style with { FontSize = 34, FontWeight = 800, Margin = [0, 18, 0, 6] },
                    "PresentationSubhead" => style with { FontSize = 23, FontWeight = 700, Margin = [0, 15, 0, 4] },
                    "PresentationLead" => style with { FontSize = 20, FontWeight = 500, Margin = [0, 4, 0, 16] },
                    "PresentationBody" => style,
                    "PresentationAside" => style with { FontSize = 18, FontWeight = 600, Foreground = colors.Accent,
                        Background = colors.Tint, BorderColor = colors.Rule, BorderWidth = 1, Radius = 8,
                        Padding = [14, 12, 14, 12], Margin = [0, 8, 0, 12] },
                    "PresentationCaption" => style with { FontSize = 14, Italic = true, Margin = [0, 2, 0, 14] },
                    _ => throw new ArgumentOutOfRangeException(nameof(values))
                };
                return block with { Style = role };
            });
        });
}
