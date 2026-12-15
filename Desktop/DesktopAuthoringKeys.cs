using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Documentos;

namespace Dinter.Desktop;

internal sealed class DesktopAuthoringKeys : IAuthoringKeyStore
{
    internal static Func<byte[],byte[],bool,byte[]>? Notes()
    {
        if (!OperatingSystem.IsMacOS() && !File.Exists("/usr/bin/secret-tool")) return null;
        string? Access(string operation,string? value)
        {
            const string account="reading-notes-v1";
            if(OperatingSystem.IsMacOS()) return Keychain(account,operation,value);
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(5));
            return Task.Run(()=>LinuxAsync(operation,account,value,timeout.Token)).GetAwaiter().GetResult();
        }
        return ReadingProtection.Create(()=>Access("lookup",null),s=>Access("store",s));
    }

    private const int Missing = -25300;
    private const string Security = "/System/Library/Frameworks/Security.framework/Security";
    private static readonly byte[] Service = Encoding.UTF8.GetBytes("app.dinter.authoring");

    public Task<string?> ReadAsync(CloudAuthoringService service, CancellationToken token) =>
        OperatingSystem.IsMacOS() ? Task.Run(() => Keychain(service.ToString(), "lookup", null), token)
            : LinuxAsync("lookup", service.ToString(), null, token);

    public async Task SaveAsync(CloudAuthoringService service, string secret, CancellationToken token)
    {
        if (OperatingSystem.IsMacOS()) await Task.Run(() => Keychain(service.ToString(), "store", secret), token);
        else await LinuxAsync("store", service.ToString(), secret, token);
    }

    public async Task DeleteAsync(CloudAuthoringService service, CancellationToken token)
    {
        if (OperatingSystem.IsMacOS()) await Task.Run(() => Keychain(service.ToString(), "clear", null), token);
        else await LinuxAsync("clear", service.ToString(), null, token);
    }

    private static async Task<string?> LinuxAsync(string operation, string service, string? secret,
        CancellationToken token)
    {
        var start = new ProcessStartInfo("/usr/bin/secret-tool")
        {
            UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.ArgumentList.Add(operation);
        if (secret is not null) start.ArgumentList.Add("--label=Dinter " + service);
        foreach (string value in new[] { "application", "app.dinter.authoring", "provider", service.ToString() })
            start.ArgumentList.Add(value);
        try
        {
            using var process = Process.Start(start) ?? throw Failure();
            try
            {
                var output = process.StandardOutput.ReadToEndAsync(token);
                var error = process.StandardError.ReadToEndAsync(token);
                if (secret is not null) await process.StandardInput.WriteAsync(secret.AsMemory(), token);
                process.StandardInput.Close();
                await process.WaitForExitAsync(token);
                string text = (await output).TrimEnd('\r', '\n');
                if ((await error).Length > 0 || process.ExitCode != 0 && (secret is not null || process.ExitCode != 1))
                    throw Failure();
                return text.Length == 0 ? null : text;
            }
            finally { if (!process.HasExited) process.Kill(); }
        }
        catch (Win32Exception error) { throw new IOException(UiText.Get("AuthoringCredentialError"), error); }
    }

    private static string? Keychain(string service, string operation, string? secret)
    {
        byte[] account = Encoding.UTF8.GetBytes(service.ToString());
        int status = FindPassword(0, (uint)Service.Length, Service, (uint)account.Length, account,
            out uint length, out nint password, out nint item);
        try
        {
            if (status is not (0 or Missing)) throw Failure();
            if (operation == "lookup")
                return status == Missing || length == 0 ? null : Marshal.PtrToStringUTF8(password, checked((int)length));
            if (operation == "clear")
            {
                if (status != Missing && DeleteItem(item) != 0) throw Failure();
                return null;
            }
            if(service=="reading-notes-v1" && status!=Missing) throw Failure();
            byte[] value = Encoding.UTF8.GetBytes(secret!);
            try
            {
                int write = status == Missing
                    ? AddPassword(0, (uint)Service.Length, Service, (uint)account.Length, account, (uint)value.Length, value, 0)
                    : UpdateItem(item, 0, (uint)value.Length, value);
                if (write != 0) throw Failure();
            }
            finally { CryptographicOperations.ZeroMemory(value); }
            return null;
        }
        finally
        {
            if (password != 0) FreeContent(0, password);
            if (item != 0) Release(item);
        }
    }

    private static IOException Failure() => new(UiText.Get("AuthoringCredentialError"));

    [DllImport(Security, EntryPoint = "SecKeychainFindGenericPassword")]
    private static extern int FindPassword(nint keychain, uint serviceLength, byte[] service, uint accountLength, byte[] account,
        out uint length, out nint password, out nint item);
    [DllImport(Security, EntryPoint = "SecKeychainAddGenericPassword")]
    private static extern int AddPassword(nint keychain, uint serviceLength, byte[] service, uint accountLength, byte[] account,
        uint length, byte[] password, nint item);
    [DllImport(Security, EntryPoint = "SecKeychainItemModifyAttributesAndData")]
    private static extern int UpdateItem(nint item, nint attributes, uint length, byte[] password);
    [DllImport(Security, EntryPoint = "SecKeychainItemDelete")]
    private static extern int DeleteItem(nint item);
    [DllImport(Security, EntryPoint = "SecKeychainItemFreeContent")]
    private static extern int FreeContent(nint attributes, nint password);
    [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation", EntryPoint = "CFRelease")]
    private static extern void Release(nint value);
}
