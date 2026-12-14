using Android.Content;
using Android.Security.Keystore;
using Documentos;
using Java.Security;
using Javax.Crypto;
using Javax.Crypto.Spec;
using System.Security.Cryptography;
using System.Text;

namespace Dinter.Mobile;

internal sealed class AndroidAuthoringKeys(Context context) : IAuthoringKeyStore
{
    private const string Store = "AndroidKeyStore";
    private const string Algorithm = "AES/GCM/NoPadding";
    private const int NonceLength = 12;
    private static readonly object Gate = new();

    public Task<string?> ReadAsync(CloudAuthoringService service, CancellationToken token) => Task.Run(() =>
    {
        lock (Gate)
        {
            try
            {
                var name = service.ToString();
                using var settings = Settings();
                if (settings.GetString(name, null) is not { } stored) return null;
                byte[] encrypted = Convert.FromBase64String(stored);
                if (encrypted.Length < NonceLength + 16) throw Failure();
                using var keystore = OpenStore();
                using var key = keystore.GetKey(Alias(name), null) ?? throw Failure();
                using var cipher = Cipher.GetInstance(Algorithm)!;
                using var nonce = new GCMParameterSpec(128, encrypted[..NonceLength]);
                cipher.Init(Javax.Crypto.CipherMode.DecryptMode, key, nonce);
                byte[] value = cipher.DoFinal(encrypted[NonceLength..])!;
                try { return Encoding.UTF8.GetString(value); }
                finally { CryptographicOperations.ZeroMemory(value); }
            }
            catch (Exception error) when (error is Java.Lang.Exception or FormatException) { throw Failure(); }
        }
    }, token);

    public Task SaveAsync(CloudAuthoringService service, string secret, CancellationToken token) => Task.Run(() =>
    {
        lock (Gate)
        {
            byte[] plaintext = Encoding.UTF8.GetBytes(secret);
            try
            {
                var name = service.ToString();
                using var keystore = OpenStore();
                string alias = Alias(name);
                using var key = keystore.GetKey(alias, null) ?? Create(alias);
                using var cipher = Cipher.GetInstance(Algorithm)!;
                cipher.Init(Javax.Crypto.CipherMode.EncryptMode, key);
                byte[] nonce = cipher.GetIV()!;
                if (nonce.Length != NonceLength) throw Failure();
                byte[] encrypted = [.. nonce, .. cipher.DoFinal(plaintext)!];
                using var settings = Settings();
                using var editor = settings.Edit()!;
                editor.PutString(name, Convert.ToBase64String(encrypted));
                if (!editor.Commit()) throw Failure();
            }
            catch (Java.Lang.Exception) { throw Failure(); }
            finally { CryptographicOperations.ZeroMemory(plaintext); }
        }
    }, token);

    public Task DeleteAsync(CloudAuthoringService service, CancellationToken token) => Task.Run(() =>
    {
        lock (Gate)
        {
            try
            {
                var name = service.ToString();
                using var keystore = OpenStore();
                keystore.DeleteEntry(Alias(name));
                using var settings = Settings();
                using var editor = settings.Edit()!;
                editor.Remove(name);
                if (!editor.Commit()) throw Failure();
            }
            catch (Java.Lang.Exception) { throw Failure(); }
        }
    }, token);

    internal static byte[] ProtectNotes(byte[] data,byte[] identity,bool encrypt)
    {
        lock(Gate)
        {
            const string alias="dinter.reading.notes.v1";
            using var store=OpenStore();
            using var key=store.GetKey(alias,null) ?? (encrypt ? Create(alias) : throw Failure());
            using var cipher=Cipher.GetInstance(Algorithm)!;
            if (encrypt)
            {
                cipher.Init(Javax.Crypto.CipherMode.EncryptMode,key);
                cipher.UpdateAAD(identity);
                return [..cipher.GetIV()!,..cipher.DoFinal(data)!];
            }
            if (data.Length<NonceLength+16) throw Failure();
            using var nonce=new GCMParameterSpec(128,data[..NonceLength]);
            cipher.Init(Javax.Crypto.CipherMode.DecryptMode,key,nonce);
            cipher.UpdateAAD(identity);
            return cipher.DoFinal(data[NonceLength..])!;
        }
    }

    private ISharedPreferences Settings() => context.GetSharedPreferences("dinter-authoring-keys", FileCreationMode.Private)!;
    private static string Alias(string provider) => "dinter.authoring." + provider;
    private static IOException Failure() => new(UiText.Get("AuthoringCredentialError"));

    private static KeyStore OpenStore()
    {
        var keystore = KeyStore.GetInstance(Store)!;
        try { keystore.Load(null); return keystore; }
        catch { keystore.Dispose(); throw; }
    }

    private static ISecretKey Create(string alias)
    {
        using var generator = KeyGenerator.GetInstance("AES", Store)!;
        using var builder = new KeyGenParameterSpec.Builder(alias, KeyStorePurpose.Encrypt | KeyStorePurpose.Decrypt);
        builder.SetBlockModes("GCM");
        builder.SetEncryptionPaddings("NoPadding");
        builder.SetKeySize(256);
        using var options = builder.Build()!;
        generator.Init(options);
        return generator.GenerateKey()!;
    }
}
