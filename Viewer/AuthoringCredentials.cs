using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

namespace Documentos.Viewer;

internal static class AuthoringCredentials
{
    private const uint Generic = 1;
    private const uint LocalMachine = 2;
    private const int NotFound = 1168;
    private const int MaxBlobBytes = 2560;

    internal static string? Read(CloudAuthoringService service) => Read(Target(service));
    internal static void Save(CloudAuthoringService service, string secret) => Save(Target(service), secret);
    internal static void Delete(CloudAuthoringService service) => Delete(Target(service));

    internal static bool HasSavedKey(CloudAuthoringService service)
    {
        nint pointer = Find(Target(service));
        if (pointer == 0) return false;
        CredFree(pointer);
        return true;
    }

    internal static string? Read(string target)
    {
        nint pointer = Find(target);
        if (pointer == 0) return null;
        try
        {
            var credential = Marshal.PtrToStructure<Credential>(pointer);
            if (credential.SecretSize == 0) return null;
            if (credential.SecretSize > MaxBlobBytes || credential.SecretSize % 2 != 0 || credential.Secret == 0)
                throw new IOException(UiText.Get("AuthoringCredentialError"));
            return Marshal.PtrToStringUni(credential.Secret, (int)credential.SecretSize / 2);
        }
        finally { CredFree(pointer); }
    }

    internal static void Save(string target, string secret)
    {
        if (secret.Length == 0 || secret.Length > MaxBlobBytes / 2)
            throw new InvalidDataException(UiText.Get("AuthoringApiKeyInvalid"));
        nint buffer = Marshal.StringToCoTaskMemUni(secret);
        try
        {
            var credential = new Credential
            {
                Type = Generic, TargetName = target, Secret = buffer, SecretSize = (uint)(secret.Length * 2),
                Persist = LocalMachine, UserName = "Dinter"
            };
            if (!CredWrite(ref credential, 0)) throw Failure(Marshal.GetLastWin32Error());
        }
        finally { Marshal.ZeroFreeCoTaskMemUnicode(buffer); }
    }

    internal static void Delete(string target)
    {
        if (CredDelete(target, Generic, 0)) return;
        int error = Marshal.GetLastWin32Error();
        if (error != NotFound) throw Failure(error);
    }

    private static string Target(CloudAuthoringService service) => $"Dinter/Authoring/{service}";
    private static IOException Failure(int error) => new(UiText.Get("AuthoringCredentialError"), new Win32Exception(error));

    private static nint Find(string target)
    {
        if (CredRead(target, Generic, 0, out nint pointer)) return pointer;
        int error = Marshal.GetLastWin32Error();
        return error == NotFound ? 0 : throw Failure(error);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Credential
    {
        public uint Flags;
        public uint Type;
        public string? TargetName;
        public string? Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint SecretSize;
        public nint Secret;
        public uint Persist;
        public uint AttributeCount;
        public nint Attributes;
        public string? TargetAlias;
        public string? UserName;
    }

    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredRead(string target, uint type, uint flags, out nint credential);

    [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredWrite(ref Credential credential, uint flags);

    [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredDelete(string target, uint type, uint flags);

    [DllImport("advapi32.dll", ExactSpelling = true)]
    private static extern void CredFree(nint credential);
}
