using Documentos;
using Foundation;
using Security;

namespace Dinter.Mobile;

internal sealed class IosAuthoringKeys : IAuthoringKeyStore
{
    public Task<string?> ReadAsync(CloudAuthoringService service, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var query = Query(service);
        using var record = SecKeyChain.QueryAsRecord(query, out var status);
        if (status == SecStatusCode.ItemNotFound) return Task.FromResult<string?>(null);
        Check(status);
        using var data = record?.ValueData;
        using var value = data?.ToString(NSStringEncoding.UTF8);
        return Task.FromResult<string?>(value?.ToString());
    }

    public Task SaveAsync(CloudAuthoringService service, string secret, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var data = NSData.FromString(secret, NSStringEncoding.UTF8);
        using var record = Query(service);
        record.Accessible = SecAccessible.WhenUnlockedThisDeviceOnly;
        record.ValueData = data;
        var status = SecKeyChain.Add(record);
        if (status == SecStatusCode.DuplicateItem)
        {
            using var query = Query(service);
            using var update = new SecRecord { Accessible = SecAccessible.WhenUnlockedThisDeviceOnly, ValueData = data };
            status = SecKeyChain.Update(query, update);
        }
        Check(status);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(CloudAuthoringService service, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var record = Query(service);
        var status = SecKeyChain.Remove(record);
        if (status != SecStatusCode.ItemNotFound) Check(status);
        return Task.CompletedTask;
    }

    internal static Func<byte[],byte[],bool,byte[]>? Notes()
    {
        static SecRecord NoteQuery() => new(SecKind.GenericPassword)
            {Service="app.dinter.reading",Account="reading-notes-v1"};
        return ReadingProtection.Create(()=>{
            using var query=NoteQuery();
            using var result=SecKeyChain.QueryAsRecord(query,out var status);
            if(status==SecStatusCode.ItemNotFound) return null;
            Check(status);
            using var data=result?.ValueData;
            using var text=data?.ToString(NSStringEncoding.UTF8);
            return text?.ToString();
        },value=>{
            using var record=NoteQuery();
            using var data=NSData.FromString(value,NSStringEncoding.UTF8);
            record.Accessible=SecAccessible.WhenUnlockedThisDeviceOnly;
            record.ValueData=data;
            Check(SecKeyChain.Add(record));
        });
    }

    private static SecRecord Query(CloudAuthoringService service) =>
        new(SecKind.GenericPassword) { Service = "app.dinter.authoring", Account = service.ToString() };

    private static void Check(SecStatusCode status)
    {
        if (status != SecStatusCode.Success) throw new IOException(UiText.Get("AuthoringCredentialError"));
    }
}
