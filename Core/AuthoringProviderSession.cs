namespace Documentos;

public interface IAuthoringKeyStore
{
    Task<string?> ReadAsync(CloudAuthoringService service, CancellationToken token);
    Task SaveAsync(CloudAuthoringService service, string secret, CancellationToken token);
    Task DeleteAsync(CloudAuthoringService service, CancellationToken token);
}

public sealed class AuthoringProviderSession(IAuthoringKeyStore keys, HttpClient? client = null,
    AuthoringProviderProfileStore? profiles = null)
{
    public static IReadOnlyList<AuthoringServiceOption> Services => AuthoringServiceOption.All;

    private AuthoringProviderProfile? _profile = profiles?.Load();
    public IAuthoringProvider? Provider { get; private set; }
    public AuthoringServiceOption? Service => _profile is { } profile ? Services.Single(option => option.Cloud == profile.Cloud) : null;
    public string Endpoint => _profile?.Endpoint ?? AuthoringServiceOption.OllamaEndpoint;
    public string? Model => _profile?.Model.Id;
    public AuthoringModel? SelectedModel => _profile?.Model;

    public async Task RestoreAsync(CancellationToken token)
    {
        if (Provider is not null || _profile is not { } profile) return;
        var restored = await profile.RestoreAsync(keys.ReadAsync, token, client, allowHttpsEndpoint: true);
        token.ThrowIfCancellationRequested();
        if (ReferenceEquals(_profile, profile) && Provider is null) Provider = restored;
    }

    public async Task<IReadOnlyList<AuthoringModel>> ConfigureAsync(AuthoringServiceOption service, string endpoint,
        string enteredKey, string requestedModel, bool connect, CancellationToken token)
    {
        CloudAuthoringProvider? cloud = null;
        if (service.Cloud is { } hosted)
        {
            string key = !service.RememberKey || enteredKey.Length > 0 ? enteredKey : await keys.ReadAsync(hosted, token) ?? "";
            cloud = new(hosted, key, client: client, endpoint: endpoint);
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
            if (service.RememberKey && service.Cloud is { } selected && enteredKey.Length > 0)
                await keys.SaveAsync(selected, enteredKey, token);
            var profile = new AuthoringProviderProfile(service.Cloud, service.EditableEndpoint ? endpoint : "", model);
            profiles?.Save(profile);
            _profile = profile;
            Provider = provider;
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
        _profile = null;
        profiles?.Clear();
    }
}
