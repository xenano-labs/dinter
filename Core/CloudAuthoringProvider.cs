using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Documentos;

public sealed partial class CloudAuthoringProvider(CloudAuthoringService service, string apiKey, string? model = null,
    HttpClient? client = null, string endpoint = "") : IAuthoringProvider
{
    private readonly HttpClient _client = client ?? AuthoringHttp.Client;
    private readonly string _key = apiKey.Trim();
    private IReadOnlyList<AuthoringModel>? _available;
    public bool SupportsImageInput => Selected?.SupportsImageInput == true;
    private readonly Uri _endpoint = AuthoringServiceOption.BaseUri(service, endpoint);
    private bool Responses => service is CloudAuthoringService.OpenAI or CloudAuthoringService.CompatibleResponses or CloudAuthoringService.Xai;
    private AuthoringModel? Selected => _available?.FirstOrDefault(candidate => candidate.Id == model);

    public async Task<IReadOnlyList<AuthoringModel>> ListModelsAsync(CancellationToken token)
    {
        var models = new List<AuthoringModel>();
        var cursors = new HashSet<string>(StringComparer.Ordinal);
        string? cursor = null;
        do
        {
            string path = service switch
            {
                CloudAuthoringService.Anthropic => "models?limit=100" + Cursor("&after_id=", cursor),
                CloudAuthoringService.Gemini => "models?pageSize=100" + Cursor("&pageToken=", cursor),
                CloudAuthoringService.OpenCode => "/inference/v1/models",
                _ => "models"
            };
            using var reply = await SendAsync(HttpMethod.Get, path, null, token);
            var root = reply.RootElement;
            string items = service == CloudAuthoringService.Gemini ? "models" : "data";
            if (root.ValueKind != JsonValueKind.Object) throw new InvalidDataException(UiText.Get("AuthoringCatalogInvalid"));
            if (root.TryGetProperty(items, out var entries) && entries.ValueKind == JsonValueKind.Array)
            {
                foreach (var entry in entries.EnumerateArray())
                    if (ReadModel(entry) is { } available) models.Add(available);
            }
            else if (service != CloudAuthoringService.Gemini)
                throw new InvalidDataException(UiText.Get("AuthoringCatalogInvalid"));

            cursor = service switch
            {
                CloudAuthoringService.Anthropic when root.TryGetProperty("has_more", out var more) && more.GetBoolean()
                    => AuthoringHttp.GetString(root, "last_id"),
                CloudAuthoringService.Gemini when root.TryGetProperty("nextPageToken", out var next) => next.GetString(),
                _ => null
            };
            if (!string.IsNullOrEmpty(cursor) && (!cursors.Add(cursor) || cursors.Count >= 30))
                throw new InvalidDataException(UiText.Get("AuthoringCatalogInvalid"));
        } while (!string.IsNullOrEmpty(cursor));
        return _available = models.DistinctBy(item => item.Id, StringComparer.Ordinal).OrderBy(item => Rank(item.Id, item.Label)).ToArray();
    }

    public CloudAuthoringProvider WithModel(string id) => new(service, _key, id, _client, _endpoint.AbsoluteUri) { _available = this._available };

    internal CloudAuthoringProvider WithSavedModel(AuthoringModel saved) => new(service, _key, saved.Id, _client, _endpoint.AbsoluteUri)
    {
        _available = [saved]
    };

    public async Task ConnectAsync(CancellationToken token)
    {
        var available = _available ?? await ListModelsAsync(token);
        if (!available.Any(item => item.Id == model)) throw new AuthoringModelUnsupportedException();
    }

    public async Task<AuthoringReply> GenerateAsync(AuthoringTurn turn, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(model)) throw new InvalidDataException(UiText.Get("AuthoringModelRequired"));
        if (turn.Images.Count > 0 && !SupportsImageInput)
            throw new InvalidDataException(UiText.Get("AuthoringImagesLocalOnly"));
        string input = AuthoringPrompt.Input(turn);
        using var response = service switch
        {
            _ when Responses => await SendAsync(HttpMethod.Post, "responses", OpenAiBody(turn, input), token),
            CloudAuthoringService.Anthropic => await SendAsync(HttpMethod.Post, "messages", AnthropicBody(turn, input), token),
            CloudAuthoringService.Gemini => await SendAsync(HttpMethod.Post,
                $"models/{Uri.EscapeDataString(model)}:generateContent", GeminiBody(turn, input), token),
            _ => await SendAsync(HttpMethod.Post, "chat/completions", ChatBody(turn, input), token)
        };
        string text;
        try { text = ResponseText(response.RootElement); }
        catch (Exception error) when (error is KeyNotFoundException or InvalidOperationException)
        {
            throw new InvalidDataException(UiText.Get("AuthoringNoResponse"), error);
        }
        return AuthoringDraft.ParseReply(text);
    }

    private AuthoringModel? ReadModel(JsonElement entry)
    {
        string id;
        string? label = null;
        switch (service)
        {
            case CloudAuthoringService.Gemini:
                id = AuthoringHttp.GetString(entry, "name");
                if (!id.StartsWith("models/gemini-", StringComparison.Ordinal) || !entry.TryGetProperty("supportedGenerationMethods", out var methods) ||
                    !methods.EnumerateArray().Any(method => method.ValueEquals("generateContent"))) return null;
                id = id["models/".Length..];
                if (entry.TryGetProperty("displayName", out var geminiLabel)) label = geminiLabel.GetString();
                break;
            case CloudAuthoringService.Anthropic:
                id = AuthoringHttp.GetString(entry, "id");
                if (entry.TryGetProperty("display_name", out var claudeLabel)) label = claudeLabel.GetString();
                if (entry.TryGetProperty("lifecycle", out var lifecycle) && lifecycle.ValueEquals("retired")) return null;
                break;
            case CloudAuthoringService.OpenAI:
                id = AuthoringHttp.GetString(entry, "id");
                if (!OpenAiAuthoringModel().IsMatch(id)) return null;
                break;
            default:
                return CompatibleModel(entry);
        }
        if (SpecializedModel().IsMatch(id)) return null;
        string? limitName = service switch
        {
            CloudAuthoringService.Anthropic => "max_tokens",
            CloudAuthoringService.Gemini => "outputTokenLimit",
            _ => null
        };
        int? limit = limitName is not null && entry.TryGetProperty(limitName, out var value) &&
            value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int tokens) && tokens > 0 ? tokens : null;
        return new(id, string.IsNullOrWhiteSpace(label) || label == id ? id : $"{label} ({id})", limit,
            HasImageInput(id, entry));
    }

    private bool HasImageInput(string id, JsonElement entry) => service switch
    {
        CloudAuthoringService.Anthropic => entry.TryGetProperty("capabilities", out var capabilities) &&
            capabilities.ValueKind == JsonValueKind.Object && capabilities.TryGetProperty("image_input", out var imageInput) &&
            imageInput.ValueKind == JsonValueKind.Object && imageInput.TryGetProperty("supported", out var supported) &&
            supported.ValueKind == JsonValueKind.True,
        CloudAuthoringService.OpenAI => OpenAiVisionModel().IsMatch(id),
        CloudAuthoringService.Gemini => GeminiVisionModel().IsMatch(id),
        _ => false
    };

    private int Rank(string id, string label)
    {
        int stability = id.Contains("preview", StringComparison.OrdinalIgnoreCase) || id.Contains("experimental", StringComparison.OrdinalIgnoreCase)
            || label.Contains("preview", StringComparison.OrdinalIgnoreCase) || id.EndsWith("-exp", StringComparison.OrdinalIgnoreCase) ? 10 : 0;
        int preference = service switch
        {
            CloudAuthoringService.OpenAI when id.StartsWith("gpt-", StringComparison.Ordinal) && id.Contains("mini", StringComparison.Ordinal) => 0,
            CloudAuthoringService.OpenAI when id.StartsWith("gpt-", StringComparison.Ordinal) &&
                !id.Contains("pro", StringComparison.Ordinal) && !id.Contains("nano", StringComparison.Ordinal) => 1,
            CloudAuthoringService.Anthropic when id.Contains("sonnet", StringComparison.Ordinal) => 0,
            CloudAuthoringService.Anthropic when id.Contains("haiku", StringComparison.Ordinal) => 1,
            CloudAuthoringService.Gemini when id.Contains("flash", StringComparison.Ordinal) && !id.Contains("lite", StringComparison.Ordinal) => 0,
            CloudAuthoringService.Gemini when id.Contains("flash", StringComparison.Ordinal) => 1,
            _ => 2
        };
        return stability + preference;
    }

    private object OpenAiBody(AuthoringTurn turn, string input)
    {
        var messages = turn.History.Select<AuthoringMessage, object>(entry => new { role = entry.Role, content = entry.Content }).ToList();
        var parts = new List<object> { new { type = "input_text", text = input } };
        parts.AddRange(turn.Images.Select(image => new { type = "input_image", image_url = $"data:{image.MimeType};base64,{Base64(image)}" }));
        messages.Add(new { role = "user", content = parts });
        var body = new Dictionary<string, object>
        {
            ["model"] = model!, ["instructions"] = AuthoringPrompt.ForTurn(turn), ["input"] = messages,
            ["store"] = false, ["max_output_tokens"] = OutputLimit(16_384)
        };
        if (service == CloudAuthoringService.OpenAI || Selected?.SupportsJsonMode == true)
            body["text"] = new { format = new { type = "json_object" } };
        return body;
    }

    private object AnthropicBody(AuthoringTurn turn, string input)
    {
        var messages = turn.History.Select<AuthoringMessage, object>(entry => new { role = entry.Role, content = entry.Content }).ToList();
        var parts = new List<object> { new { type = "text", text = input } };
        parts.AddRange(turn.Images.Select(image => new { type = "image", source = new { type = "base64", media_type = image.MimeType, data = Base64(image) } }));
        messages.Add(new { role = "user", content = parts });
        return new { model, system = AuthoringPrompt.ForTurn(turn), messages, max_tokens = OutputLimit(8192) };
    }

    private object GeminiBody(AuthoringTurn turn, string input)
    {
        var messages = turn.History.Select<AuthoringMessage, object>(entry => new
        {
            role = entry.Role == "assistant" ? "model" : "user", parts = new[] { new { text = entry.Content } }
        }).ToList();
        var parts = new List<object> { new { text = input } };
        parts.AddRange(turn.Images.Select(image => new { inline_data = new { mime_type = image.MimeType, data = Base64(image) } }));
        messages.Add(new { role = "user", parts });
        return new { systemInstruction = new { parts = new[] { new { text = AuthoringPrompt.ForTurn(turn) } } }, contents = messages,
            generationConfig = new { responseMimeType = "application/json", maxOutputTokens = OutputLimit(16_384) } };
    }

    private string ResponseText(JsonElement root)
    {
        IEnumerable<JsonElement> parts;
        switch (service)
        {
            case CloudAuthoringService.OpenAI or CloudAuthoringService.CompatibleResponses or CloudAuthoringService.Xai:
                RequireComplete(root, "status", "completed");
                parts = root.GetProperty("output").EnumerateArray()
                    .Where(item => item.GetProperty("type").ValueEquals("message"))
                    .SelectMany(item => item.GetProperty("content").EnumerateArray())
                    .Where(part => part.GetProperty("type").ValueEquals("output_text"));
                break;
            case CloudAuthoringService.Anthropic:
                RequireComplete(root, "stop_reason", "end_turn");
                parts = root.GetProperty("content").EnumerateArray().Where(part => part.GetProperty("type").ValueEquals("text"));
                break;
            default:
                var choices = root.GetProperty("choices");
                if (choices.GetArrayLength() == 0) throw new InvalidDataException(UiText.Get("AuthoringNoResponse"));
                var choice = choices[0];
                RequireComplete(choice, "finish_reason", "stop");
                var content = choice.GetProperty("message").GetProperty("content");
                if (content.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(content.GetString()))
                    return content.GetString()!;
                if (content.ValueKind != JsonValueKind.Array) throw new InvalidDataException(UiText.Get("AuthoringNoResponse"));
                parts = content.EnumerateArray().Where(part => part.GetProperty("type").ValueEquals("text"));
                break;
            case CloudAuthoringService.Gemini:
                if (!root.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
                    throw new InvalidDataException(UiText.Get("AuthoringNoResponse"));
                var candidate = candidates[0];
                RequireComplete(candidate, "finishReason", "STOP");
                parts = candidate.GetProperty("content").GetProperty("parts").EnumerateArray()
                    .Where(part => !part.TryGetProperty("thought", out var thought) || thought.ValueKind != JsonValueKind.True);
                break;
        }
        string text = string.Concat(parts.Where(part => part.TryGetProperty("text", out _)).Select(part => AuthoringHttp.GetString(part, "text")));
        return string.IsNullOrWhiteSpace(text) ? throw new InvalidDataException(UiText.Get("AuthoringNoResponse")) : text;
    }

    private static void RequireComplete(JsonElement result, string field, string expected)
    {
        if (!result.TryGetProperty(field, out var status) || !status.ValueEquals(expected))
            throw new InvalidDataException(UiText.Get("AuthoringIncompleteResponse"));
    }

    private async Task<JsonDocument> SendAsync(HttpMethod method, string path, object? body, CancellationToken token)
    {
        if (_key.Length == 0 && service is not (CloudAuthoringService.CompatibleChat or CloudAuthoringService.CompatibleResponses or CloudAuthoringService.LMStudio))
            throw new InvalidDataException(UiText.Get("AuthoringApiKeyRequired"));
        if (_key.Any(ch => ch <= ' ' || ch >= 127)) throw new InvalidDataException(UiText.Get("AuthoringApiKeyInvalid"));
        using var request = new HttpRequestMessage(method, new Uri(_endpoint, path));
        if (service == CloudAuthoringService.Gemini) request.Headers.Add("x-goog-api-key", _key);
        else if (_key.Length > 0) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _key);
        if (service == CloudAuthoringService.Anthropic) request.Headers.Add("anthropic-version", "2026-10-21");
        if (body is not null) request.Content = JsonContent.Create(body);
        return await AuthoringHttp.SendAsync(_client, request, token, showRemoteError: false);
    }

    private static string Cursor(string name, string? value) => value is null ? "" : name + Uri.EscapeDataString(value);
    private static string Base64(AuthoringAttachment attachment) => Convert.ToBase64String(attachment.Image!);

    private int OutputLimit(int maximum) => Math.Min(maximum, Selected?.OutputTokenLimit ?? maximum);

    [GeneratedRegex("^(?:gpt-(?:4o|4\\.[15]|[5-9])|o[134](?:-|$))", RegexOptions.CultureInvariant)]
    private static partial Regex OpenAiAuthoringModel();

    // OpenAI and Gemini's listing responses do not report image input for these authoring models.
    // Keep unlisted identifiers text-only instead of guessing from a model name or trying a real image.
    [GeneratedRegex(@"^(?:gpt-4o(?:-mini)?|gpt-4\.1(?:-mini|-nano)?|gpt-5(?:-mini|-nano|-pro)?|gpt-5\.(?:1|2|4|5)(?:-mini|-nano|-pro)?|gpt-5\.6-(?:sol|terra|luna)|gpt-6(?:\.[12])?-(?:astra|sol|terra|luna)|o3|o4-mini)(?:-\d{4}-\d{2}-\d{2})?$", RegexOptions.CultureInvariant)]
    private static partial Regex OpenAiVisionModel();

    [GeneratedRegex(@"^gemini-(?:2\.5-(?:pro|flash|flash-lite)|3-pro-preview|3-flash-preview|3\.1-(?:pro-preview|flash-lite)|3\.8-flash)$", RegexOptions.CultureInvariant)]
    private static partial Regex GeminiVisionModel();

    [GeneratedRegex("(?:^|[-_])(?:audio|image|embedding|embed|codex|realtime|search|tts|live|computer-use|robotics|deep-research|transcribe|transcription|whisper|moderation)(?:[-_]|$)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex SpecializedModel();
}
