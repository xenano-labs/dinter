namespace Documentos;

// Profiles store the numeric service id. Keep existing ids stable.
public enum CloudAuthoringService
{
    OpenAI = 0, Anthropic = 1, Gemini = 2,
    OpenRouter, DeepSeek, Mistral, Qwen, Kimi, Groq, Xai, OpenCode, LMStudio, CompatibleChat, CompatibleResponses
}

public sealed record AuthoringServiceOption(string Name, CloudAuthoringService? Cloud = null)
{
    public const string OllamaEndpoint = "http://127.0.0.1:11434";
    public static IReadOnlyList<AuthoringServiceOption> All { get; } =
    [
        new("Ollama"), new("LM Studio", CloudAuthoringService.LMStudio),
        new("OpenAI", CloudAuthoringService.OpenAI), new("Anthropic (Claude)", CloudAuthoringService.Anthropic),
        new("Google Gemini", CloudAuthoringService.Gemini), new("OpenRouter", CloudAuthoringService.OpenRouter),
        new("DeepSeek", CloudAuthoringService.DeepSeek), new("Mistral AI", CloudAuthoringService.Mistral),
        new("Qwen (Model Studio)", CloudAuthoringService.Qwen), new("Kimi", CloudAuthoringService.Kimi),
        new("Groq", CloudAuthoringService.Groq), new("xAI (Grok)", CloudAuthoringService.Xai),
        new("OpenCode Console", CloudAuthoringService.OpenCode),
        new("Compatible · Chat Completions", CloudAuthoringService.CompatibleChat),
        new("Compatible · Responses", CloudAuthoringService.CompatibleResponses)
    ];

    public static AuthoringServiceOption For(CloudAuthoringService service) => All.Single(item => item.Cloud == service);
    public bool EditableEndpoint => Cloud is null or CloudAuthoringService.Qwen or
        CloudAuthoringService.CompatibleChat or CloudAuthoringService.CompatibleResponses;
    public bool SessionOnly => Cloud is not null && (EditableEndpoint || Cloud == CloudAuthoringService.LMStudio);
    public bool RememberKey => Cloud is not null && !SessionOnly;
    public string DefaultEndpoint => Cloud is null ? OllamaEndpoint : "";
    public string DisplayName(string endpoint) =>
        EditableEndpoint && Cloud is not null ? $"{Name} · {new Uri(endpoint).Authority}" : Name;

    public string Hint => UiText.Get(Cloud switch
    {
        null => "AuthoringLocalModelHint",
        CloudAuthoringService.Qwen => "AuthoringQwenHint",
        CloudAuthoringService.LMStudio => "AuthoringStudioHint",
        _ when EditableEndpoint => "AuthoringCompatibleHint",
        _ => "AuthoringCloudHint"
    });

    internal static Uri BaseUri(CloudAuthoringService service, string endpoint) => service switch
    {
        CloudAuthoringService.OpenAI => new("https://api.openai.com/v1/"),
        CloudAuthoringService.Anthropic => new("https://api.anthropic.com/v1/"),
        CloudAuthoringService.Gemini => new("https://generativelanguage.googleapis.com/v1beta/"),
        CloudAuthoringService.OpenRouter => new("https://openrouter.ai/api/v1/"),
        CloudAuthoringService.DeepSeek => new("https://api.deepseek.com/"),
        CloudAuthoringService.Mistral => new("https://api.mistral.ai/v1/"),
        CloudAuthoringService.Kimi => new("https://api.moonshot.ai/v1/"),
        CloudAuthoringService.Groq => new("https://api.groq.com/openai/v1/"),
        CloudAuthoringService.Xai => new("https://api.x.ai/v1/"),
        CloudAuthoringService.OpenCode => new("https://opencode.ai/inference/openai/v1/"),
        CloudAuthoringService.LMStudio => new("http://127.0.0.1:1234/v1/"),
        CloudAuthoringService.Qwen or CloudAuthoringService.CompatibleChat or CloudAuthoringService.CompatibleResponses
            => CustomEndpoint(endpoint.Trim(), service == CloudAuthoringService.Qwen),
        _ => throw new ArgumentOutOfRangeException(nameof(service))
    };

    private static Uri CustomEndpoint(string value, bool qwen)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || !uri.IsWellFormedOriginalString() ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 ||
            (uri.Scheme != "https" && !(uri.Scheme == "http" && uri.IsLoopback)) ||
            (qwen && (uri.Scheme != "https" || !uri.IdnHost.EndsWith(".aliyuncs.com", StringComparison.OrdinalIgnoreCase)
                || uri.AbsolutePath.TrimEnd('/') != "/compatible-mode/v1")))
            throw new InvalidDataException(UiText.Get(qwen ? "AuthoringQwenHint" : "AuthoringCompatibleHint"));
        return new Uri(uri.AbsoluteUri.TrimEnd('/') + "/");
    }

    public override string ToString() => Name;
}
