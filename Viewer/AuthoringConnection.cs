namespace Documentos.Viewer;

internal sealed record AuthoringProviderChoice(string Name, string Endpoint, string Model, CloudAuthoringService? Service = null);

internal sealed class AuthoringConnection
{
    public event EventHandler? Changed;
    public IAuthoringProvider? Provider { get; private set; }
    public AuthoringProviderChoice? Choice { get; private set; }
    public IReadOnlyList<AuthoringModel> Models { get; private set; } = [];

    public async Task ConnectAsync(AuthoringProviderChoice choice, IAuthoringProvider provider, CancellationToken token,
        IReadOnlyList<AuthoringModel>? models = null, Action? saveCredentials = null)
    {
        await provider.ConnectAsync(token);
        token.ThrowIfCancellationRequested();
        saveCredentials?.Invoke();
        Choice = choice;
        Provider = provider;
        Models = models ?? [];
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Invalidate(IAuthoringProvider provider)
    {
        if (!ReferenceEquals(Provider, provider)) return;
        Provider = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
