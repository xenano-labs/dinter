using System.Text.Json;

namespace Documentos;

public sealed partial class CloudAuthoringProvider
{
    // Providers expose different subsets of model metadata. Absence of vision metadata
    // must never enable image sharing. A bare model id is enough for a text request.
    private static AuthoringModel? CompatibleModel(JsonElement entry)
    {
        static JsonElement Field(JsonElement obj, string key) =>
            obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key, out var item) ? item : default;
        static int? Limit(JsonElement obj, string key) =>
            Field(obj, key) is { ValueKind: JsonValueKind.Number } number && number.TryGetInt32(out int n) && n > 0 ? n : null;
        static bool Includes(JsonElement items, string value) =>
            items.ValueKind == JsonValueKind.Array && items.EnumerateArray().Any(i => i.ValueKind == JsonValueKind.String && i.ValueEquals(value));

        if (Field(entry, "id") is not { ValueKind: JsonValueKind.String } key || key.GetString() is not { } id ||
            string.IsNullOrWhiteSpace(id) || id.Any(char.IsControl) || SpecializedModel().IsMatch(id) ||
            Field(entry, "active").ValueKind == JsonValueKind.False) return null;
        var caps = Field(entry, "capabilities");
        var architecture = Field(entry, "architecture");
        var modalities = Field(entry, "modalities");
        var outputs = Field(architecture, "output_modalities");
        if (outputs.ValueKind == JsonValueKind.Undefined) outputs = Field(modalities, "output");
        if (outputs.ValueKind == JsonValueKind.Undefined) outputs = Field(entry, "output_modalities");
        if (Field(entry, "type") is { ValueKind: JsonValueKind.String } type &&
            type.GetString() is "embedding" or "image" or "audio" or "rerank" or "video") return null;
        if (Field(caps, "completion_chat").ValueKind == JsonValueKind.False ||
            (outputs.ValueKind == JsonValueKind.Array && !Includes(outputs, "text"))) return null;
        var inputs = Field(architecture, "input_modalities");
        if (inputs.ValueKind == JsonValueKind.Undefined) inputs = Field(modalities, "input");
        if (inputs.ValueKind == JsonValueKind.Undefined) inputs = Field(entry, "input_modalities");
        if (inputs.ValueKind == JsonValueKind.Array && !Includes(inputs, "text")) return null;
        bool vision = inputs.ValueKind == JsonValueKind.Array ? Includes(inputs, "image") :
            Field(caps, "vision").ValueKind == JsonValueKind.True || Includes(caps, "vision");
        bool json = Includes(Field(entry, "supported_parameters"), "response_format") ||
            Field(caps, "json_mode").ValueKind == JsonValueKind.True;
        int? output = Limit(entry, "max_completion_tokens") ?? Limit(entry, "max_output_tokens") ??
            Limit(Field(entry, "top_provider"), "max_completion_tokens") ?? Limit(Field(entry, "limit"), "output");
        int? context = Limit(entry, "context_length") ?? Limit(entry, "max_context_length") ??
            Limit(entry, "context_window") ?? Limit(Field(entry, "limit"), "context");
        string label = Field(entry, "name") is { ValueKind: JsonValueKind.String } name &&
            name.GetString() is { Length: > 0 } display && display != id ? $"{display} ({id})" : id;
        if (context.HasValue) label += " · " + UiText.Format("AuthoringTokenContext", context.Value);
        if (output.HasValue) label += " · " + UiText.Format("AuthoringTokenOutput", output.Value);
        return new(id, label, output, vision, context, json);
    }

    private object ChatBody(AuthoringTurn turn, string input)
    {
        var messages = new List<object> { new { role = "system", content = AuthoringPrompt.ForTurn(turn) } };
        messages.AddRange(turn.History.Select(entry => new { role = entry.Role, content = entry.Content }));
        if (turn.Images.Count == 0)
            messages.Add(new { role = "user", content = input });
        else
        {
            var parts = new List<object> { new { type = "text", text = input } };
            parts.AddRange(turn.Images.Select(image => new
            {
                type = "image_url", image_url = new { url = $"data:{image.MimeType};base64,{Base64(image)}" }
            }));
            messages.Add(new { role = "user", content = parts });
        }

        var body = new Dictionary<string, object> { ["model"] = model!, ["messages"] = messages };
        // Unknown ceilings are left to the server. Some local backends reject a cap above the context size.
        if (Selected?.OutputTokenLimit is not null)
            body[service == CloudAuthoringService.Groq ? "max_completion_tokens" : "max_tokens"] = OutputLimit(16_384);
        if (Selected?.SupportsJsonMode == true) body["response_format"] = new { type = "json_object" };
        return body;
    }
}
