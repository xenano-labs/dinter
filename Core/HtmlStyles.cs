using System.Drawing;
using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Css;
using AngleSharp.Css.Dom;
using AngleSharp.Css.Parser;
using AngleSharp.Dom;

namespace Documentos;

internal sealed partial class HtmlStyles
{
    private sealed record Rule(ISelector Selector, Declaration[] Declarations);
    private sealed record Declaration(string Name, string Value, bool Important);
    private readonly List<Rule> _rules = [];
    private readonly Dictionary<IElement, BlockStyle?> _computed = new(ReferenceEqualityComparer.Instance);
    private const double Rem = 16;
    private const double ReferenceWidth = 1000;

    internal HtmlStyles(IDocument html, string root)
    {
        var parser = new CssSelectorParser();
        int remainingBytes = 256 * 1024;
        foreach (IElement style in html.QuerySelectorAll("style,link[rel~=stylesheet]"))
        {
            string media = style.GetAttribute("media")?.Trim() ?? "";
            if (media.Length > 0 && media is not ("screen" or "all")) continue;
            string? source = style.LocalName == "style" ? style.TextContent : ReadLocal(style.GetAttribute("href"), root, remainingBytes);
            if (string.IsNullOrWhiteSpace(source) || source.Length > remainingBytes) continue;
            remainingBytes -= source.Length;
            string css = LeadingDirectives().Replace(Comments().Replace(source, ""), "");
            ReadOnlySpan<char> remaining = css;
            while (remaining.Length > 0 && _rules.Count < 512)
            {
                int start = remaining.IndexOf('{');
                if (start < 0) break;
                string selectors = remaining[..start].Trim().ToString();
                remaining = remaining[(start + 1)..];
                int end = FindRuleEnd(remaining);
                if (end < 0) break;
                if (selectors.Length > 0 && selectors[0] != '@')
                {
                    Declaration[] declarations = Parse(remaining[..end].ToString()).ToArray();
                    if (declarations.Length > 0)
                    {
                        foreach (string value in Split(selectors, ',').Take(32))
                        {
                            try
                            {
                                ISelector? selector = parser.ParseSelector(value);
                                if (selector is not null) _rules.Add(new Rule(selector, declarations));
                            }
                            catch (DomException) { }
                        }
                    }
                }
                remaining = remaining[(end + 1)..].TrimStart();
            }
        }
    }

    private static string? ReadLocal(string? value, string root, int budget)
    {
        string path = Uri.UnescapeDataString(value ?? "");
        if (!Path.GetExtension(path).Equals(".css", StringComparison.OrdinalIgnoreCase) ||
            path.Split('/').Any(part => part.Length == 0 || part is "." or ".." ||
                part.IndexOfAny(['\\', ':', '?', '#']) >= 0 || part.EndsWith('.') || part.EndsWith(' '))) return null;
        try
        {
            string file = Package.SafeResourceFile(root, path);
            return new FileInfo(file).Length <= budget ? File.ReadAllText(file) : null;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    private static int FindRuleEnd(ReadOnlySpan<char> css)
    {
        int depth = 1;
        char quote = '\0';
        for (int i = 0; i < css.Length; i++)
        {
            char character = css[i];
            if (character == '\\') { i++; continue; }
            if (quote != '\0') { if (character == quote) quote = '\0'; continue; }
            if (character is '\'' or '"') { quote = character; continue; }
            if (character == '{') depth++;
            if (character == '}' && --depth == 0) return i;
        }
        return -1;
    }

    private static IEnumerable<string> Split(string value, char delimiter)
    {
        int start = 0;
        int depth = 0;
        char quote = '\0';
        for (int i = 0; i < value.Length; i++)
        {
            char character = value[i];
            if (character == '\\') { i++; continue; }
            if (quote != '\0') { if (character == quote) quote = '\0'; continue; }
            if (character is '\'' or '"') quote = character;
            else if (character is '(' or '[') depth++;
            else if (character is ')' or ']') depth--;
            else if (character == delimiter && depth == 0)
            {
                yield return value[start..i].Trim();
                start = i + 1;
            }
        }
        yield return value[start..].Trim();
    }

    private static IEnumerable<Declaration> Parse(string source)
    {
        foreach (string rule in Split(Comments().Replace(source, ""), ';'))
        {
            int colon = rule.IndexOf(':');
            if (colon < 1) continue;
            string name = rule[..colon].Trim().ToLowerInvariant();
            string value = rule[(colon + 1)..].Trim();
            bool important = Important().IsMatch(value);
            yield return new Declaration(name, important ? Important().Replace(value, "").TrimEnd() : value, important);
        }
    }

    internal BlockStyle? For(IElement? element)
    {
        if (element is null) return null;
        if (_computed.TryGetValue(element, out BlockStyle? previous)) return previous;
        var candidates = new Dictionary<string, (Declaration Declaration, bool Inline, Priority Specificity)>();
        foreach (Rule rule in _rules)
            if (rule.Selector.Match(element, element.Owner?.DocumentElement!))
                foreach (Declaration declaration in rule.Declarations) Add(declaration, false, rule.Selector.Specificity);
        foreach (Declaration declaration in Parse(element.GetAttribute("style") ?? "")) Add(declaration, true, default);
        void Add(Declaration declaration, bool inline, Priority specificity)
        {
            var precedence = (declaration.Important, inline, specificity);
            if (!candidates.TryGetValue(declaration.Name, out var existing)
                || precedence.CompareTo((existing.Declaration.Important, existing.Inline, existing.Specificity)) >= 0)
                candidates[declaration.Name] = (declaration, inline, specificity);
        }
        string? Value(string name) => candidates.TryGetValue(name, out var found) ? found.Declaration.Value : null;
        BlockStyle? parent = For(element.ParentElement);
        double em = parent?.FontSize ?? Rem;
        double? size = Limit(Length(Value("font-size"), em) ?? FontShorthand(Value("font"), em), 8, 100);
        string? font = Family(Value("font-family")) ?? Family(FontShorthandFamily(Value("font")));
        string? alignment = Value("text-align")?.ToLowerInvariant();
        string? weightValue = Value("font-weight");
        int? weight = weightValue switch { "bold" => 700, "normal" => 400, _ => null };
        if (int.TryParse(weightValue, out int weightNumber) && weightNumber is >= 100 and <= 900) weight = weightNumber;
        string? border = Value("border");
        string? background = ReadColor(Value("background-color")) ?? ReadColor(Value("background"));
        string? borderColor = ReadColor(Value("border-color")) ?? border?.Split(' ').Select(ReadColor).FirstOrDefault(c => c is not null);
        double? width = Limit(Length(Value("border-width") ?? border?.Split(' ')[0], em), 0, 12);
        string? fontStyle = Value("font-style");
        var result = new BlockStyle(
            Foreground: ReadColor(Value("color")) ?? parent?.Foreground, Background: background,
            BorderColor: borderColor, BorderWidth: width,
            Radius: Limit(Length(Value("border-radius"), em), 0, 80),
            FontSize: size ?? (element.LocalName switch
            {
                "h1" => em * 2, "h2" => em * 1.5, "h3" => em * 1.17, _ => parent?.FontSize
            }), FontFamily: font ?? parent?.FontFamily,
            FontWeight: weight ?? parent?.FontWeight, Italic: fontStyle switch
            { "italic" or "oblique" => true, "normal" => false, _ => parent?.Italic },
            Alignment: alignment is "left" or "right" or "center" or "justify" ? alignment : parent?.Alignment,
            Padding: Edges(Value("padding"), Value("padding-block"), em),
            Margin: Edges(Value("margin"), Value("margin-block"), em, Value("margin-top")),
            MaxWidth: Limit(Length(Value("max-width") ??
                (Value("width") is { } widthRule && widthRule.EndsWith('%') == false ? widthRule : null), em), 160, 1600),
            Layout: TranslateLayout(Value, em));
        return _computed[element] = result == new BlockStyle() ? null : result;
    }

    private static FlowLayout? TranslateLayout(Func<string, string?> value, double em)
    {
        string? display = value("display")?.ToLowerInvariant();
        if (display is not ("grid" or "inline-grid" or "flex" or "inline-flex")) return null;
        double gap = Limit(Length(Split(value("gap") ?? value("column-gap") ?? "", ' ').First(), em), 0, 64) ?? 0;
        if (display is "flex" or "inline-flex")
        {
            string[] flow = (value("flex-flow") ?? "").ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string direction = (value("flex-direction") ?? flow.FirstOrDefault(item =>
                item is "row" or "row-reverse" or "column" or "column-reverse") ?? "row").ToLowerInvariant();
            bool wraps = (value("flex-wrap") ?? flow.FirstOrDefault(item => item.StartsWith("wrap", StringComparison.Ordinal))) is "wrap" or "wrap-reverse";
            return direction.StartsWith("column", StringComparison.Ordinal)
                ? new FlowLayout(1, 0, gap, direction.EndsWith("-reverse", StringComparison.Ordinal))
                : new FlowLayout(0, wraps ? 160 : 96, gap, direction.EndsWith("-reverse", StringComparison.Ordinal));
        }

        string template = value("grid-template-columns")?.ToLowerInvariant() ?? "";
        var repeat = RepeatColumns().Match(template);
        var track = MinimumTrack().Match(template);
        double minimum = track.Success ? Limit(Length(track.Groups[1].Value, em), 64, 600) ?? 160 : 128;
        if (repeat.Success)
        {
            if (int.TryParse(repeat.Groups[1].Value, out int count))
                return new FlowLayout(Math.Clamp(count, 1, 12), minimum, gap);
            return new FlowLayout(MinimumWidth: minimum, Gap: gap);
        }
        int columns = Split(template, ' ').Count(token => token.Length > 0);
        return new FlowLayout(Math.Clamp(columns, 1, 12), minimum, gap);
    }

    private static double? FontShorthand(string? value, double em) =>
        value is not null && FontPattern().Match(value) is { Success: true } match ? Length(match.Groups[1].Value, em) : null;
    private static string? FontShorthandFamily(string? value) =>
        value is not null && FontPattern().Match(value) is { Success: true } match ? match.Groups[2].Value : null;

    private static string? Family(string? css)
    {
        string? first = css?.Split(',')[0].Trim(' ', '\'', '"');
        return first?.ToLowerInvariant() switch
        {
            "system-ui" or "sans-serif" => "Segoe UI",
            "serif" => "Georgia",
            "monospace" => "Consolas",
            _ => first is { Length: > 0 and <= 100 } && first.All(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_') ? first : null
        };
    }

    private static double? Limit(double? value, double low, double high) => value is { } result ? Math.Clamp(result, low, high) : null;

    private static double? Length(string? raw, double em)
    {
        string? value = raw?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(value)) return null;
        if (value == "0") return 0;
        if (value.StartsWith("clamp(") && value.EndsWith(')'))
        {
            string[] parts = value[6..^1].Split(',');
            if (parts.Length == 3 && parts.All(part => !part.Contains('(')) &&
                Length(parts[0], em) is double min && Length(parts[1], em) is double middle && Length(parts[2], em) is double max && min <= max)
                return Math.Clamp(middle, min, max);
        }
        if (value.StartsWith("min(") && value.EndsWith(')') && !value[4..^1].Contains('('))
            return value[4..^1].Split(',').Select(part => Length(part, em)).Min();
        var match = Dimension().Match(value);
        if (!match.Success || !double.TryParse(match.Groups[1].Value, CultureInfo.InvariantCulture, out double result) ||
            !double.IsFinite(result)) return null;
        return result * (match.Groups[2].Value switch
        {
            "rem" => Rem, "em" => em, "vw" => ReferenceWidth / 100, "%" => em / 100, _ => 1
        });
    }

    private static double[]? Edges(string? all, string? vertical, double em, string? top = null)
    {
        if (all is null && vertical is null && top is null) return null;
        string[] entries = all is null ? [] : Split(all, ' ').Where(value => value.Length > 0).ToArray();
        var measures = entries.Select(token => Limit(Length(token, em), 0, 120) ?? 0).ToArray();
        double[] edges = measures switch
        {
            [var a] => [a, a, a, a], [var a, var b] => [a, b, a, b], [var a, var b, var c] => [a, b, c, b],
            [var a, var b, var c, var d] => [a, b, c, d], _ => [0, 0, 0, 0]
        };
        if (vertical is not null)
        {
            string[] v = Split(vertical, ' ').Where(value => value.Length > 0).ToArray();
            if (v.Length is 1 or 2)
            {
                edges[0] = Limit(Length(v[0], em), 0, 120) ?? edges[0];
                edges[2] = Limit(Length(v[^1], em), 0, 120) ?? edges[2];
            }
        }
        edges[0] = Limit(Length(top, em), 0, 120) ?? edges[0];
        return edges;
    }

    private static string? ReadColor(string? css)
    {
        string? value = css?.Trim();
        if (value is not { Length: > 0 }) return null;
        if (value[0] == '#')
        {
            if (value.Length == 4 && value.Skip(1).All(char.IsAsciiHexDigit))
                return "#" + string.Concat(value.Skip(1).Select(c => new string(c, 2)));
            return value.Length == 7 && value.Skip(1).All(char.IsAsciiHexDigit) ? value : null;
        }
        if (ColorPattern().Match(value) is { Success: true } rgb)
        {
            var numbers = Enumerable.Range(1, 3).Select(i => int.Parse(rgb.Groups[i].Value, CultureInfo.InvariantCulture));
            return "#" + string.Concat(numbers.Select(number => Math.Clamp(number, 0, 255).ToString("X2", CultureInfo.InvariantCulture)));
        }
        var named = Color.FromName(value);
        return named.IsKnownColor && !named.IsSystemColor && named.A == 255 ? $"#{named.R:X2}{named.G:X2}{named.B:X2}" : null;
    }

    [GeneratedRegex(@"/\*[\s\S]*?\*/")] private static partial Regex Comments();
    [GeneratedRegex(@"\s*!\s*important\s*$", RegexOptions.IgnoreCase)] private static partial Regex Important();
    [GeneratedRegex(@"^(?:\s*@(charset|import)\b[^;{}]*;)+", RegexOptions.IgnoreCase)]
    private static partial Regex LeadingDirectives();
    [GeneratedRegex(@"^repeat\(\s*(\d{1,2}|auto-fit|auto-fill)\s*,")]
    private static partial Regex RepeatColumns();
    [GeneratedRegex(@"minmax\(\s*([^,]+),")]
    private static partial Regex MinimumTrack();
    [GeneratedRegex(@"^([+-]?(?:\d+(?:\.\d+)?|\.\d+))(px|rem|em|vw|%)$")] private static partial Regex Dimension();
    [GeneratedRegex(@"(\d*\.?\d+(?:px|rem|em|%))(?:/[^\s]+)?\s+(.+)$")] private static partial Regex FontPattern();
    [GeneratedRegex(@"^rgb\(\s*(\d{1,3})[ ,]+(\d{1,3})[ ,]+(\d{1,3})\s*\)$", RegexOptions.IgnoreCase)] private static partial Regex ColorPattern();
}
