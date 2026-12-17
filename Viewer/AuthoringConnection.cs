namespace Documentos.Viewer;

internal sealed record AuthoringProviderChoice(string Name, string Endpoint, string Model, CloudAuthoringService? Service = null);

internal sealed class AuthoringConnection
{
    private readonly AuthoringProviderProfileStore? _profiles;
    private AuthoringProviderProfile? _profile;
    private bool _restoring;

    internal AuthoringConnection(AuthoringProviderProfileStore? profiles = null)
    {
        _profiles = profiles;
        if ((_profile = profiles?.Load()) is not { } profile) return;
        var service = AuthoringProviderSession.Services.Single(option => option.Cloud == profile.Cloud);
        Choice = new(service.Name, profile.Endpoint, profile.Model.Id, profile.Cloud);
        Models = [profile.Model];
    }

    public event EventHandler? Changed;
    public IAuthoringProvider? Provider { get; private set; }
    public AuthoringProviderChoice? Choice { get; private set; }
    public IReadOnlyList<AuthoringModel> Models { get; private set; } = [];

    internal async Task RestoreAsync(CancellationToken token)
    {
        if (_restoring || Provider is not null || _profile is not { } profile) return;
        _restoring = true;
        try
        {
            var restored = await profile.RestoreAsync((service, _) => Task.FromResult(AuthoringCredentials.Read(service)), token);
            token.ThrowIfCancellationRequested();
            if (ReferenceEquals(_profile, profile) && Provider is null && restored is not null)
            {
                Provider = restored;
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }
        finally { _restoring = false; }
    }

    public async Task ConnectAsync(AuthoringProviderChoice choice, IAuthoringProvider provider, CancellationToken token,
        IReadOnlyList<AuthoringModel>? models = null, Action? saveCredentials = null)
    {
        await provider.ConnectAsync(token);
        token.ThrowIfCancellationRequested();
        saveCredentials?.Invoke();
        var profile = new AuthoringProviderProfile(choice.Service, choice.Endpoint,
            models?.FirstOrDefault(model => model.Id == choice.Model) ?? new AuthoringModel(choice.Model, choice.Model));
        if (choice.Service is { } service && AuthoringServiceOption.For(service).SessionOnly) _profiles?.Clear();
        else _profiles?.Save(profile);
        _profile = profile;
        Choice = choice;
        Provider = provider;
        Models = models ?? [];
        Changed?.Invoke(this, EventArgs.Empty);
    }

    internal void Forget(CloudAuthoringService service)
    {
        if (Choice?.Service != service) return;
        _profile = null;
        Choice = null;
        Models = [];
        Provider = null;
        _profiles?.Clear();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Invalidate(IAuthoringProvider provider)
    {
        if (!ReferenceEquals(Provider, provider)) return;
        Provider = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
