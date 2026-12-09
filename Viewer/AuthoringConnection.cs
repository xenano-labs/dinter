namespace Documentos.Viewer;

internal sealed record AuthoringProviderChoice(string Name, string Endpoint, string Model);

internal sealed class AuthoringConnection
{
    public event EventHandler? Changed;
    public IAuthoringProvider? Provider { get; private set; }
    public AuthoringProviderChoice? Choice { get; private set; }

    public async Task ConnectAsync(AuthoringProviderChoice choice, IAuthoringProvider provider, CancellationToken token)
    {
        await provider.ConnectAsync(token);
        token.ThrowIfCancellationRequested();
        Choice = choice;
        Provider = provider;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Invalidate(IAuthoringProvider provider)
    {
        if (!ReferenceEquals(Provider, provider)) return;
        Provider = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
