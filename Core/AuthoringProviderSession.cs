namespace Documentos;

public interface IAuthoringKeyStore
{
    Task<string?> ReadAsync(CloudAuthoringService service, CancellationToken token);
    Task SaveAsync(CloudAuthoringService service, string secret, CancellationToken token);
    Task DeleteAsync(CloudAuthoringService service, CancellationToken token);
}

public sealed record AuthoringServiceOption(string Name, CloudAuthoringService? Cloud = null)
{
    public override string ToString() => Name;
}

public sealed class AuthoringProviderSession(IAuthoringKeyStore keys, HttpClient? client = null)
{
    public static IReadOnlyList<AuthoringServiceOption> Services { get; } =
        [new("Ollama"), new("OpenAI", CloudAuthoringService.OpenAI),
            new("Anthropic (Claude)", CloudAuthoringService.Anthropic), new("Google Gemini", CloudAuthoringService.Gemini)];

    public IAuthoringProvider? Provider { get; private set; }
    public AuthoringServiceOption? Service { get; private set; }
    public string Endpoint { get; private set; } = "http://127.0.0.1:11434";
    public string? Model { get; private set; }

    public async Task<IReadOnlyList<AuthoringModel>> ConfigureAsync(AuthoringServiceOption service, string endpoint,
        string enteredKey, string requestedModel, bool connect, CancellationToken token)
    {
        CloudAuthoringProvider? cloud = null;
        if (service.Cloud is { } hosted)
        {
            string key = enteredKey.Length > 0 ? enteredKey : await keys.ReadAsync(hosted, token) ?? "";
            cloud = new(hosted, key, client: client);
        }

        var models = cloud is null
            ? await OllamaAuthoringProvider.ListModelsAsync(endpoint, token, client, allowHttpsEndpoint: true)
            : await cloud.ListModelsAsync(token);
        if (models.Count == 0)
            throw new InvalidDataException(UiText.Get(cloud is null ? "AuthoringNoOllamaModels" : "AuthoringNoCloudModels"));
        if (!connect) return models;

        var candidates = requestedModel.Length > 0 ? models.Where(model => model.Id == requestedModel) : models;
        foreach (var model in candidates)
        {
            IAuthoringProvider provider = cloud is null
                ? new OllamaAuthoringProvider(endpoint, model.Id, client, allowHttpsEndpoint: true)
                : cloud.WithModel(model.Id);
            try { await provider.ConnectAsync(token); }
            catch (AuthoringModelUnsupportedException) when (requestedModel.Length == 0 && cloud is null) { continue; }
            token.ThrowIfCancellationRequested();
            if (service.Cloud is { } selected && enteredKey.Length > 0)
                await keys.SaveAsync(selected, enteredKey, token);
            Provider = provider;
            Service = service;
            if (cloud is null) Endpoint = endpoint;
            Model = model.Id;
            return models;
        }
        throw new AuthoringModelUnsupportedException();
    }

    public async Task ForgetAsync(CloudAuthoringService service, CancellationToken token)
    {
        await keys.DeleteAsync(service, token);
        if (Service?.Cloud == service) Disconnect();
    }

    public void Disconnect()
    {
        Provider = null;
        Service = null;
        Model = null;
    }
}
