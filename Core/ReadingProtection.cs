using System.Security.Cryptography;

namespace Documentos;

/// <summary>Note encryption for platforms with a system secret store. A missing key never resets the store.</summary>
public static class ReadingProtection
{
    public static Func<byte[],byte[],bool,byte[]>? Create(Func<string?> read,Action<string> save)
    {
        if (!AesGcm.IsSupported) return null;
        byte[]? key=null;
        object gate=new();
        return (content,identity,encrypt)=>
        {
            lock(gate)
            {
                if(key==null)
                {
                    var existing=read();
                    if(existing==null && encrypt)
                    {
                        byte[] random=RandomNumberGenerator.GetBytes(32);
                        try
                        {
                            string encoded=Convert.ToBase64String(random);
                            save(encoded);
                            existing=read();
                            if(existing!=encoded) throw new CryptographicException();
                        }
                        finally { CryptographicOperations.ZeroMemory(random); }
                    }
                    if(existing==null) throw new CryptographicException();
                    var bytes=Convert.FromBase64String(existing);
                    if(bytes.Length!=32) throw new CryptographicException();
                    key=bytes;
                }
                using var cipher=new AesGcm(key,16);
                if(encrypt)
                {
                    byte[] sealedNote=new byte[content.Length+28];
                    RandomNumberGenerator.Fill(sealedNote.AsSpan(0,12));
                    cipher.Encrypt(sealedNote.AsSpan(0,12),content,sealedNote.AsSpan(28),sealedNote.AsSpan(12,16),identity);
                    return sealedNote;
                }
                if(content.Length<28) throw new CryptographicException();
                var plain=new byte[content.Length-28];
                cipher.Decrypt(content.AsSpan(0,12),content.AsSpan(28),content.AsSpan(12,16),plain,identity);
                return plain;
            }
        };
    }
}
