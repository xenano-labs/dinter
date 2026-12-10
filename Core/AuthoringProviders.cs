using System.Net.Http.Json;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Documentos;

public sealed record AuthoringMessage(string Role, string Content);
public sealed record AuthoringTurn(string Message, JsonElement Context,
    IReadOnlyList<AuthoringAttachment> Images, string ConversationId, IReadOnlyList<AuthoringMessage> History);

public interface IAuthoringProvider
{
    Task ConnectAsync(CancellationToken cancellationToken);
    Task<AuthoringReply> GenerateAsync(AuthoringTurn turn, CancellationToken cancellationToken);
}

public sealed class OllamaAuthoringProvider(string endpoint, string model, HttpClient? client = null) : IAuthoringProvider
{
    private static readonly JsonSerializerOptions ModelText = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
    private readonly Uri _endpoint = AuthoringHttp.LocalEndpoint(endpoint);
    private readonly HttpClient _client = client ?? AuthoringHttp.Client;
    private int _modelContextLimit = 32_768;
    private bool _supportsThinking;

    public async Task ConnectAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(model)) throw new InvalidDataException(UiText.Get("AuthoringModelRequired"));
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(_endpoint, "/api/show"))
        {
            Content = JsonContent.Create(new { model = model.Trim() })
        };
        using var response = await AuthoringHttp.SendAsync(_client, request, cancellationToken);
        if (!response.RootElement.TryGetProperty("capabilities", out var capabilities) ||
            capabilities.ValueKind != JsonValueKind.Array || !capabilities.EnumerateArray().Any(c => c.ValueEquals("completion")))
            throw new InvalidDataException(UiText.Get("AuthoringModelUnsupported"));
        _supportsThinking = capabilities.EnumerateArray().Any(c => c.ValueEquals("thinking"));
        if (response.RootElement.TryGetProperty("model_info", out var info) &&
            info.TryGetProperty("general.architecture", out var architecture) && architecture.ValueKind == JsonValueKind.String &&
            info.TryGetProperty($"{architecture.GetString()}.context_length", out var maxContext) &&
            maxContext.ValueKind == JsonValueKind.Number && maxContext.TryGetInt32(out int tokens) && tokens > 0)
            _modelContextLimit = Math.Min(tokens, 32_768);
    }

    public async Task<AuthoringReply> GenerateAsync(AuthoringTurn turn, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(model)) throw new InvalidDataException(UiText.Get("AuthoringModelRequired"));
        string instructions = AuthoringRules.Instructions + """

            Devuelve un objeto JSON con "message" (texto) y "manifest" (objeto o null cuando solo respondas a una pregunta).
            """;
        string input = JsonSerializer.Serialize(new { request = turn.Message, sourceData = turn.Context }, ModelText);
        var messages = new List<object> { new { role = "system", content = instructions } };
        messages.AddRange(turn.History.Select(m => new { role = m.Role, content = m.Content }));
        messages.Add(new
        {
            role = "user",
            content = input,
            images = turn.Images.Select(a => Convert.ToBase64String(a.Image!)).ToArray()
        });
        int bytes = Encoding.UTF8.GetByteCount(instructions) + Encoding.UTF8.GetByteCount(input) +
            turn.History.Sum(item => Encoding.UTF8.GetByteCount(item.Content));
        int desiredContext = bytes / 3 + 4096 + turn.Images.Count * 1024;
        int context = Math.Min(_modelContextLimit, Math.Max(8192, (desiredContext + 1023) / 1024 * 1024));
        var payload = new Dictionary<string, object>
        {
            ["model"] = model.Trim(),
            ["messages"] = messages,
            ["stream"] = false,
            ["format"] = "json",
            ["options"] = new { num_ctx = context }
        };
        if (_supportsThinking) payload["think"] = false;
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(_endpoint, "/api/chat"))
        {
            Content = JsonContent.Create(payload)
        };
        using var response = await AuthoringHttp.SendAsync(_client, request, cancellationToken);
        if (response.RootElement.TryGetProperty("done_reason", out var reason) &&
            reason.ValueKind == JsonValueKind.String && reason.ValueEquals("length"))
            throw new InvalidDataException(UiText.Get("AuthoringOllamaTruncated"));
        return AuthoringDraft.ParseReply(AuthoringHttp.GetString(response.RootElement.GetProperty("message"), "content"));
    }
}

internal static class AuthoringHttp
{
    private const int MaxReplyBytes = 8 * 1024 * 1024;
    public static readonly HttpClient Client = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseProxy = false
    }) { Timeout = Timeout.InfiniteTimeSpan };

    public static Uri LocalEndpoint(string value)
    {
        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) || !uri.IsLoopback ||
            uri.Scheme is not ("http" or "https") || uri.UserInfo.Length != 0 ||
            uri.AbsolutePath != "/" || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new InvalidDataException(UiText.Get("AuthoringLocalEndpoint"));
        return uri;
    }

    public static string GetString(JsonElement value, string property) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(property, out var child) &&
        child.ValueKind == JsonValueKind.String ? child.GetString()! :
        throw new InvalidDataException($"El proveedor no devolvió el campo {property}.");

    public static string Error(JsonElement value, string fallback)
    {
        if (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty("error", out var error)) return fallback;
        if (error.ValueKind == JsonValueKind.String) return error.GetString()!;
        return error.ValueKind == JsonValueKind.Object && error.TryGetProperty("message", out var message) &&
            message.ValueKind == JsonValueKind.String ? message.GetString()! : fallback;
    }

    public static async Task<JsonDocument> SendAsync(HttpClient client, HttpRequestMessage request, CancellationToken token)
    {
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        using var stream = await response.Content.ReadAsStreamAsync(token);
        using var data = new MemoryStream();
        byte[] buffer = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(buffer, token)) != 0)
        {
            if (data.Length + read > MaxReplyBytes) throw new InvalidDataException("La respuesta supera el límite de Dinter.");
            data.Write(buffer, 0, read);
        }
        if (!response.IsSuccessStatusCode)
        {
            string message = $"El proveedor respondió con HTTP {(int)response.StatusCode}.";
            try { using var error = JsonDocument.Parse(data.ToArray()); message = Error(error.RootElement, message); }
            catch (JsonException) { }
            throw new HttpRequestException(message, null, response.StatusCode);
        }
        try { return JsonDocument.Parse(data.ToArray()); }
        catch (JsonException error) { throw new InvalidDataException("El proveedor no devolvió JSON válido.", error); }
    }
}
