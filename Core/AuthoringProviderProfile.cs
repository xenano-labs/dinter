using System.Text.Json;

namespace Documentos;

public sealed record AuthoringProviderProfile(CloudAuthoringService? Cloud, string Endpoint, AuthoringModel Model)
{
    public async Task<IAuthoringProvider?> RestoreAsync(Func<CloudAuthoringService, CancellationToken, Task<string?>> readKey,
        CancellationToken token, HttpClient? client = null, bool allowHttpsEndpoint = false)
    {
        if (Cloud is { } cloud)
        {
            if (AuthoringServiceOption.For(cloud).SessionOnly) return null;
            var key = await readKey(cloud, token);
            return string.IsNullOrWhiteSpace(key) ? null : new CloudAuthoringProvider(cloud, key, client: client).WithSavedModel(Model);
        }

        var provider = new OllamaAuthoringProvider(Endpoint, Model.Id, client, allowHttpsEndpoint);
        await provider.ConnectAsync(token);
        return provider;
    }
}

public sealed class AuthoringProviderProfileStore(string path)
{
    public static AuthoringProviderProfileStore Local { get; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Dinter", "authoring-provider.json"));

    public AuthoringProviderProfile? Load()
    {
        try
        {
            using var stream = File.OpenRead(path);
            if (stream.Length > 16 * 1024) return null;
            var profile = JsonSerializer.Deserialize<AuthoringProviderProfile>(stream);
            return profile is { Model.Id.Length: > 0, Endpoint: not null } &&
                (profile.Cloud is null || (Enum.IsDefined(profile.Cloud.Value) && !AuthoringServiceOption.For(profile.Cloud.Value).SessionOnly)) ? profile : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    public void Save(AuthoringProviderProfile profile)
    {
        string fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        string temporary = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = File.Create(temporary)) JsonSerializer.Serialize(stream, profile);
            File.Move(temporary, fullPath, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }

    public void Clear() => File.Delete(path);
}
