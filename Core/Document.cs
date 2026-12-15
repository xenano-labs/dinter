using System.Text.Json;
using System.Text.Json.Serialization;

namespace Documentos;

public sealed record Document(string Format, int Version, string Title, Page[] Pages,
    Dictionary<string, Dataset>? Data = null, string? Description = null, DocumentTheme? Theme = null, LiveModel? Live = null)
{
    [JsonIgnore] public IReadOnlyDictionary<string, Dataset> Datasets => Data ?? EmptyData;
    private static readonly Dictionary<string, Dataset> EmptyData = new(StringComparer.Ordinal);
    public IEnumerable<Block> AllBlocks() => Pages.SelectMany(page => Walk(page.Blocks));

    internal static IEnumerable<Block> Walk(Block[] blocks)
    {
        foreach (Block block in blocks)
        {
            yield return block;
            if (block.Blocks is not null)
                foreach (Block child in Walk(block.Blocks))
                    yield return child;
        }
    }
}

public sealed record Page(string Id, string Title, Block[] Blocks, BlockStyle? Style = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool HideTitle = false);
public sealed record BlockStyle(string? Foreground = null, string? Background = null, string? BorderColor = null,
    double? BorderWidth = null, double? Radius = null, double? FontSize = null, string? FontFamily = null,
    int? FontWeight = null, bool? Italic = null, string? Alignment = null, double[]? Padding = null,
    double[]? Margin = null, double? MaxWidth = null, string? TableHeaderBackground = null, FlowLayout? Layout = null);
public sealed record FlowLayout(int Columns = 0, double MinimumWidth = 160, double Gap = 0, bool Reverse = false)
{
    public int FittingColumns(double width, int childCount)
    {
        int limit = Math.Clamp(childCount, 1, Columns > 0 ? Columns : 12);
        double step = MinimumWidth + Gap;
        if (step <= 0 || !double.IsFinite(width)) return limit;
        return (int)Math.Clamp(Math.Floor((width + Gap) / step), 1, limit);
    }
}
public sealed record TextSpan(string Text, bool? Bold = null, bool? Italic = null, bool? Code = null, bool? Highlight = null,
    string? Page = null, string? Url = null, string? Note = null);
public sealed record Dataset(Field[] Fields, Dictionary<string, JsonElement>[] Rows);
public sealed record Field(string Id, string Label, string Type, string? Unit = null);
public sealed record SelectionOption(string Label, JsonElement Value);
public sealed record Filter(string Field, string Selector);
public sealed record Block(string Type, string? Id = null, string? Title = null, string? Text = null,
    Block[]? Blocks = null, SelectionOption[]? Options = null, int Default = 0, string? Dataset = null,
    string[]? Columns = null, Filter[]? Filters = null, string[]? Details = null, bool Sort = false,
    bool Compare = false, string? Table = null, string? Operation = null, string? Field = null,
    string? Page = null, string? Url = null, string? Resource = null, BlockStyle? Style = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Search = false,
    TextSpan[]? Spans = null, double? Minimum = null, double? Maximum = null, double? Value = null,
    string? InputKind = null, string? Placeholder = null, string? Initial = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Clearable = false,
    long? OfflineBytes = null, ChartSpec? Chart = null);

public sealed record PublishedDocument(Document Definition, IReadOnlyDictionary<string, byte[]> Resources, byte[] Manifest);

public static class Contract
{
    public const string Format = "interactive-document";
    public const string Extension = ".dint";
    public const string LegacyExtension = ".dinter";
    public static bool IsDocumentPath(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is Extension or LegacyExtension;
    internal const long MaximumOfflineVideoBytes = 128 * 1024 * 1024;
    public const int Version = 1;
    public const int PresentationVersion = 2;
    public const int LiveVersion = 3;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.Strict,
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
        MaxDepth = 48
    };

    public static void WriteJson<T>(Stream stream, T value) => JsonSerializer.Serialize(stream, value, Json);

    public static Document Deserialize(byte[] content)
    {
        try
        {
            using var json = JsonDocument.Parse(content, new JsonDocumentOptions { MaxDepth = 48 });
            CheckNames(json.RootElement);
            if (json.RootElement.ValueKind != JsonValueKind.Object
                || !json.RootElement.TryGetProperty("format", out var format)
                || format.ValueKind != JsonValueKind.String || format.GetString() != Format)
                throw new InvalidDataException("La definición no identifica un documento interactivo.");
            if (!json.RootElement.TryGetProperty("version", out var version)
                || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out int number))
                throw new InvalidDataException("Falta una versión de formato válida.");
            CheckVersion(number);
            return JsonSerializer.Deserialize<Document>(content, Json)
                ?? throw new InvalidDataException("La definición está vacía.");
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"Definición JSON incorrecta en {error.Path ?? "$"}. {error.Message}", error);
        }
    }

    private static void CheckNames(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (!names.Add(property.Name))
                    throw new InvalidDataException($"Propiedad repetida: {property.Name}.");
                CheckNames(property.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
            foreach (JsonElement value in element.EnumerateArray())
                CheckNames(value);
    }

    public static HashSet<string> Validate(Document document)
    {
        Need(document.Format == Format, "La definición no identifica un documento interactivo.");
        CheckVersion(document.Version);
        Need(!string.IsNullOrWhiteSpace(document.Title), "Falta el título del documento.");
        Need(document.Pages is { Length: > 0 }, "El documento necesita al menos una página.");
        ValidateData(document.Datasets);
        var pages = new HashSet<string>(StringComparer.Ordinal);
        var ids = new Dictionary<string, Block>(StringComparer.Ordinal);
        var resources = new HashSet<string>(StringComparer.Ordinal);
        foreach (Page page in document.Pages)
        {
            Need(page is not null && ValidId(page.Id) && pages.Add(page.Id), "Hay una página con identificador inválido o repetido.");
            Need(!string.IsNullOrWhiteSpace(page.Title) && page.Blocks is { Length: > 0 }, $"La página {page.Id} requiere un título y bloques.");
            ValidateStyle(page.Style);
            ValidateBlocks(page.Blocks, ids, resources);
        }

        foreach (Block block in document.AllBlocks())
        {
            switch (block.Type)
            {
                case "table":
                    ValidateTable(block, document.Datasets, ids);
                    break;
                case "metric":
                    ValidateMetric(block, document.Datasets, ids);
                    break;
                case "link" when block.Page is not null:
                    Need(pages.Contains(block.Page), $"El enlace apunta a una página inexistente: {block.Page}.");
                    break;
            }
        }
        DocumentPresentation.Validate(document, pages);
        Need(document.Version == LiveVersion || document.Live is null, "live requiere Dinter v3.");
        if (document.Live is not null) LiveEngine.Validate(document, ids, resources);
        return resources;
    }

    private static void CheckVersion(int version) =>
        Need(version is Version or PresentationVersion or LiveVersion, $"Versión {version} incompatible. Esta aplicación admite las versiones 1, 2 y 3.");

    private static void ValidateData(IReadOnlyDictionary<string, Dataset> data)
    {
        foreach ((string id, Dataset dataset) in data)
        {
            Need(ValidId(id) && dataset is { Fields.Length: > 0, Rows: not null }, $"Datos inválidos: {id}.");
            var fields = new Dictionary<string, Field>(StringComparer.Ordinal);
            foreach (Field field in dataset.Fields)
            {
                Need(field is not null && ValidId(field.Id) && fields.TryAdd(field.Id, field),
                    $"Campo repetido o inválido en {id}.");
                Need(!string.IsNullOrWhiteSpace(field.Label) && field.Type is "text" or "number" or "boolean",
                    $"Tipo o etiqueta inválidos para {id}.{field.Id}.");
            }
            for (int index = 0; index < dataset.Rows.Length; index++)
            {
                Dictionary<string, JsonElement> row = dataset.Rows[index];
                Need(row is not null, $"Fila vacía en {id}, posición {index + 1}.");
                foreach ((string name, JsonElement value) in row)
                {
                    Need(fields.TryGetValue(name, out Field? field), $"Campo desconocido {id}.{name}.");
                    Need(MatchesType(value, field.Type), $"Valor inválido en {id}.{name}, fila {index + 1}.");
                }
            }
        }
    }

    private static void ValidateBlocks(Block[] blocks, Dictionary<string, Block> ids, HashSet<string> resources)
    {
        foreach (Block block in blocks)
        {
            Need(block is not null, "Los bloques requieren una definición.");
            ValidateStyle(block.Style);
            Need(block.Title == null || !string.IsNullOrWhiteSpace(block.Title), "Título de bloque vacío.");
            Need(block.Default >= 0, "Selección inicial inválida.");
            Need(block.Resource == null || block.Type is "input" or "image" or "audio" or "video",
                "El bloque no admite recursos.");
            Need(block.Url == null || block.Type is "link" or "video", "El bloque no admite URL.");
            Need(block.Page == null || block.Type == "link", "El bloque no admite un destino de página.");
            Need(block.Dataset == null || block.Type is "table" or "chart", "El bloque no admite datos.");
            if (block.Id is not null)
                Need(ValidId(block.Id) && ids.TryAdd(block.Id, block), $"Identificador inválido o repetido: {block.Id}.");
            switch (block.Type)
            {
                case "text":
                    Need(block.Text is not null, "Falta el texto del bloque.");
                    Need(block.Spans is null || block.Spans.Length > 0 &&
                        block.Spans.All(span => span is not null && !string.IsNullOrEmpty(span.Text)),
                        "Los fragmentos de texto deben contener texto.");
                    break;
                case "section":
                    Need(!string.IsNullOrWhiteSpace(block.Title) && block.Blocks is { Length: > 0 },
                        "Una sección requiere título y contenido.");
                    ValidateBlocks(block.Blocks, ids, resources);
                    break;
                case "group":
                    Need(block.Blocks is { Length: > 0 }, "Un grupo requiere contenido.");
                    ValidateBlocks(block.Blocks, ids, resources);
                    break;
                case "tabs":
                    Need(block.Blocks is { Length: > 0 } && block.Blocks.All(tab =>
                            tab is { Type: "group" } && !string.IsNullOrWhiteSpace(tab.Title)) &&
                        block.Default >= 0 && block.Default < block.Blocks.Length, "Las pestañas requieren paneles con título y selección válida.");
                    ValidateBlocks(block.Blocks, ids, resources);
                    break;
                case "progress":
                    Need(!string.IsNullOrWhiteSpace(block.Title) && block.Minimum is { } minimum &&
                        block.Maximum is { } maximum && double.IsFinite(minimum) && double.IsFinite(maximum) &&
                        minimum < maximum && double.IsFinite(maximum - minimum) &&
                        (block.Value is null || block.Value >= minimum && block.Value <= maximum),
                        "El indicador de progreso requiere un intervalo y un valor válido.");
                    break;
                case "selector":
                    Need(block.Id is not null && !string.IsNullOrWhiteSpace(block.Title) && block.Options is { Length: > 0 },
                        "Un selector requiere identificador, título y opciones.");
                    Need(block.Default >= 0 && block.Default < block.Options.Length, $"Opción inicial inválida en {block.Id}.");
                    foreach (SelectionOption option in block.Options)
                        Need(option is not null && !string.IsNullOrWhiteSpace(option.Label)
                            && (option.Value.ValueKind is JsonValueKind.Null or JsonValueKind.String or JsonValueKind.True or JsonValueKind.False
                                || option.Value.ValueKind == JsonValueKind.Number && option.Value.TryGetDecimal(out _)),
                            $"Opción inválida en el selector {block.Id}.");
                    break;
                case "input":
                    ValidateInput(block, resources);
                    break;
                case "table":
                    Need(block.Id is not null && !string.IsNullOrWhiteSpace(block.Title), "Una tabla requiere identificador y título.");
                    break;
                case "metric":
                    Need(!string.IsNullOrWhiteSpace(block.Title), "Un indicador requiere un título.");
                    break;
                case "chart":
                    break;
                case "image":
                    Need(block.Resource is not null && ResourcePath(block.Resource) && !string.IsNullOrWhiteSpace(block.Text),
                        "Una imagen requiere una ruta local PNG o JPEG y una descripción.");
                    resources.Add(block.Resource);
                    break;
                case "audio":
                    Need(block.Resource is not null && ResourcePath(block.Resource, audio: true) &&
                        !string.IsNullOrWhiteSpace(block.Title) && !string.IsNullOrWhiteSpace(block.Text),
                        "Un audio requiere un WAV local, un título y una transcripción.");
                    resources.Add(block.Resource);
                    break;
                case "video":
                    Need(!string.IsNullOrWhiteSpace(block.Title), "Un vídeo requiere un título.");
                    if (block.Resource is { } videoFile)
                    {
                        Need(block.Url is null && block.OfflineBytes is null && ResourcePath(videoFile, video: true),
                            "Un vídeo incrustado requiere un MP4 local sin URL ni offlineBytes.");
                        resources.Add(videoFile);
                    }
                    else Need(TryVideoUrl(block.Url, out _), "Un vídeo externo requiere una URL HTTPS absoluta a un archivo MP4.");
                    break;
                case "link":
                    Need(!string.IsNullOrWhiteSpace(block.Title) && (block.Page is not null) != (block.Url is not null),
                        "Un enlace requiere texto y un único destino.");
                    if (block.Url is not null)
                        Need(TryWebLink(block.Url, out _),
                            "Los enlaces externos usan HTTP o HTTPS sin credenciales.");
                    break;
                default:
                    throw new InvalidDataException($"Tipo de bloque incompatible: {block.Type}.");
            }
            if (block.OfflineBytes is { } bytes)
                Need(block.Type == "video" && bytes is >= 12 and <= MaximumOfflineVideoBytes &&
                    TryVideoUrl(block.Url, out Uri? video) && !YouTubeVideo.IsYouTubeMedia(video),
                    "offlineBytes requiere un MP4 independiente de YouTube y un tamaño de hasta 128 MiB.");
            if (block.Type is not ("section" or "group" or "tabs"))
                Need(block.Blocks is null, $"El bloque {block.Type} no admite secciones hijas.");
        }
    }

    internal static string InputFieldType(string? kind) => kind switch
    {
        "number" or "range" => "number",
        "checkbox" or "switch" => "boolean",
        _ => "text"
    };

    private static void ValidateInput(Block block, HashSet<string> resources)
    {
        Need(block.Id is not null && !string.IsNullOrWhiteSpace(block.Title) && block.InputKind is
            "text" or "multiline" or "number" or "range" or "date" or "time" or "email" or "tel" or "url" or "color" or "checkbox" or "switch",
            "Un campo requiere identificador, título y un tipo de entrada admitido.");
        Need(block.Initial is null or { Length: <= 4096 } && block.Placeholder is null or { Length: <= 256 },
            "El valor inicial o la indicación del campo es demasiado largo.");
        if (block.Initial is { Length: > 0 } initial)
            Need(InputFieldType(block.InputKind) switch
            {
                "number" => decimal.TryParse(initial, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out _),
                "boolean" => initial is "true" or "false",
                _ => true
            }, "El valor inicial del campo no coincide con su tipo.");
        if (block.InputKind == "range")
            Need(block.Minimum is { } min && block.Maximum is { } max && min >= -1e12 && max <= 1e12 && min < max &&
                (string.IsNullOrEmpty(block.Initial) ||
                    double.TryParse(block.Initial, System.Globalization.CultureInfo.InvariantCulture, out double initialRange) &&
                    initialRange >= min && initialRange <= max), "El deslizador requiere un intervalo y un valor inicial válidos.");
        if (block.Resource is null) return;
        Need(ResourcePath(block.Resource), "El icono del campo debe ser un PNG o JPEG local.");
        resources.Add(block.Resource);
    }

    internal static bool IsColor(string? color) => color is null || color.Length == 7 && color[0] == '#'
        && color.Skip(1).All(char.IsAsciiHexDigit);

    internal static void ValidateStyle(BlockStyle? style)
    {
        if (style is null) return;
        static bool Insets(double[]? edges) => edges is null || edges.Length == 4 && edges.All(edge => edge is >= 0 and <= 120);
        Need(IsColor(style.Foreground) && IsColor(style.Background) && IsColor(style.BorderColor) && IsColor(style.TableHeaderBackground),
            "Los colores de estilo deben usar #RRGGBB.");
        Need(Insets(style.Padding) && Insets(style.Margin) && style.BorderWidth is null or (>= 0 and <= 12) &&
            style.Radius is null or (>= 0 and <= 80) && style.FontSize is null or (>= 8 and <= 100) &&
            style.MaxWidth is null or (>= 160 and <= 1600) && style.FontWeight is null or (>= 100 and <= 900),
            "Las medidas de estilo están fuera del intervalo admitido.");
        Need(style.Alignment is null or "left" or "center" or "right" or "justify" &&
            (style.FontFamily is null || style.FontFamily.Length is > 0 and <= 100 &&
             style.FontFamily.Split(',').All(name => !string.IsNullOrWhiteSpace(name) &&
                 name.All(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_'))),
            "Alineación o fuente de estilo inválida.");
        Need(style.Layout is null or { Columns: >= 0 and <= 12, MinimumWidth: >= 0 and <= 600, Gap: >= 0 and <= 64 },
            "La distribución del grupo está fuera del intervalo admitido.");
    }

    private static void ValidateTable(Block table, IReadOnlyDictionary<string, Dataset> data, Dictionary<string, Block> ids)
    {
        Need(table.Dataset is not null && data.ContainsKey(table.Dataset), $"Origen inválido en la tabla {table.Id}.");
        Dataset dataset = data[table.Dataset];
        foreach (string field in (table.Columns ?? []).Concat(table.Details ?? []))
            Need(dataset.Fields.Any(column => column.Id == field), $"Campo inexistente en {table.Id}: {field}.");
        Need(table.Columns is null || table.Columns.Length > 0 && table.Columns.Distinct().Count() == table.Columns.Length,
            $"Columnas vacías o duplicadas en {table.Id}.");
        foreach (Filter filter in table.Filters ?? [])
        {
            Need(filter is not null && filter.Selector is not null && ids.TryGetValue(filter.Selector, out Block? selector)
                && selector.Type is "selector" or "input", $"Selector o campo inexistente en la tabla {table.Id}.");
            Field? field = dataset.Fields.FirstOrDefault(field => field.Id == filter.Field);
            Block source = ids[filter.Selector];
            Need(field is not null && (source.Type == "input" ? Contract.InputFieldType(source.InputKind) == field.Type
                    : source.Options!.All(option => MatchesType(option.Value, field.Type))),
                $"El filtro {filter.Selector} no coincide con el tipo de {filter.Field}.");
        }
    }

    private static void ValidateMetric(Block metric, IReadOnlyDictionary<string, Dataset> data, Dictionary<string, Block> ids)
    {
        Need(metric.Table is not null && ids.TryGetValue(metric.Table, out Block? table) && table.Type == "table",
            $"Tabla inexistente en el indicador {metric.Title}.");
        Need(metric.Operation is "count" or "sum" or "min" or "max" or "average",
            $"Operación incompatible en {metric.Title}.");
        if (metric.Operation == "count") return;
        Block source = ids[metric.Table];
        Need(source.Dataset is not null && data.TryGetValue(source.Dataset, out Dataset? dataset)
            && dataset.Fields.Any(field => field.Id == metric.Field && field.Type == "number"),
            $"El indicador {metric.Title} necesita un campo numérico.");
    }

    internal static bool MatchesType(JsonElement value, string type) =>
        value.ValueKind == JsonValueKind.Null || (type switch
        {
            "text" => value.ValueKind == JsonValueKind.String,
            "number" => value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out _),
            "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
            _ => false
        });

    internal static bool TryVideoUrl(string? value,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Uri? url) =>
        TryWebLink(value, out url) && url.Scheme == Uri.UriSchemeHttps
        && url.AbsolutePath.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase);

    internal static bool TryWebLink(string? value,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Uri? url) =>
        Uri.TryCreate(value, UriKind.Absolute, out url) &&
        url.Scheme is "http" or "https" && url.UserInfo.Length == 0;

    internal static bool ValidId(string? text) => !string.IsNullOrWhiteSpace(text)
        && text.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');

    internal static bool ResourcePath(string path, bool audio = false, bool video = false)
    {
        string[] parts = path.Split('/');
        return parts.Length >= 2 && parts[0] == "recursos"
            && parts.Skip(1).All(part => part.Length > 0 && part is not "." and not ".." && part.All(character =>
                char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or '_'))
            && (Path.GetExtension(path).ToLowerInvariant() switch
            {
                ".wav" => audio,
                ".mp4" => video,
                ".png" or ".jpg" or ".jpeg" => !audio && !video,
                _ => false
            });
    }

    internal static void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }
}
