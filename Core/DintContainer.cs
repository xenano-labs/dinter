using System.Buffers;
using System.IO.Compression;
using System.Text;

namespace Documentos;

/// <summary>Reads Dint containers. The legacy ZIP reader is used only for compatibility.</summary>
public sealed class DintContainer : IDisposable
{
    private static ReadOnlySpan<byte> Magic => "DINT\r\n\u001a\n"u8;
    private const byte Revision = 1;
    private const int HeaderSize = 8 + 1 + 8 + 4;
    private const int MaxIndexBytes = 8 * 1024 * 1024;
    private const int MaxEntries = 65_535;
    private static readonly UTF8Encoding Utf8 = new(false, true);

    private readonly Stream _file;
    private readonly ZipArchive? _legacy;
    private readonly Dictionary<string, NativeEntry> _nativeEntries = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ZipArchiveEntry> _legacyEntries = new(StringComparer.Ordinal);
    public IReadOnlyDictionary<string, long> Entries { get; }

    public DintContainer(Stream file)
    {
        _file = file;
        if (file.Length > Package.MaxArchiveBytes || file.Length < Magic.Length)
            throw InvalidContainer();

        file.Position = 0;
        Span<byte> signature = stackalloc byte[8];
        file.ReadExactly(signature);
        if (signature.SequenceEqual(Magic))
        {
            ReadIndex();
            Entries = _nativeEntries.ToDictionary(pair => pair.Key, pair => (long)pair.Value.Length,
                StringComparer.Ordinal);
            return;
        }

        if (!signature.StartsWith("PK\u0003\u0004"u8)) throw InvalidContainer();
        file.Position = 0;
        _legacy = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: true);
        try
        {
            if (_legacy.Entries.Count is < 1 or > MaxEntries) throw InvalidContainer();
            foreach (ZipArchiveEntry entry in _legacy.Entries)
                if (entry.Length < 0 || !_legacyEntries.TryAdd(entry.FullName, entry)) throw InvalidContainer();
            Entries = _legacyEntries.ToDictionary(pair => pair.Key, pair => pair.Value.Length,
                StringComparer.Ordinal);
        }
        catch
        {
            _legacy.Dispose();
            throw;
        }
    }

    private void ReadIndex()
    {
        using var header = new BinaryReader(_file, Utf8, leaveOpen: true);
        if (header.ReadByte() != Revision) throw InvalidContainer();
        long offset = header.ReadInt64();
        int length = header.ReadInt32();
        if (offset < HeaderSize || offset >= _file.Length || length is < 4 or > MaxIndexBytes)
            throw InvalidContainer();
        byte[] directory = ReadBlock(offset, length, checked((int)(_file.Length - offset)));

        using var index = new BinaryReader(new MemoryStream(directory, writable: false), Utf8);
        int count = index.ReadInt32();
        if (count is < 1 or > MaxEntries) throw InvalidContainer();
        long position = HeaderSize;
        for (int i = 0; i < count; i++)
        {
            int nameLength = index.ReadUInt16();
            if (nameLength == 0 || nameLength > index.BaseStream.Length - index.BaseStream.Position - 8)
                throw InvalidContainer();
            string name = Utf8.GetString(index.ReadBytes(nameLength));
            int plain = index.ReadInt32();
            int packed = index.ReadInt32();
            if (plain < 0 || packed <= 0 || packed > offset - position ||
                !_nativeEntries.TryAdd(name, new NativeEntry(position, plain, packed)))
                throw InvalidContainer();
            position += packed;
        }
        if (position != offset || index.BaseStream.Position != index.BaseStream.Length)
            throw InvalidContainer();
    }

    public byte[] ReadEntry(string name, int maximum)
    {
        if (!Entries.TryGetValue(name, out long length) || length > maximum) throw InvalidContainer();
        if (_nativeEntries.TryGetValue(name, out NativeEntry entry))
            return ReadBlock(entry.Position, entry.Length, entry.PackedLength);

        using Stream source = _legacyEntries[name].Open();
        byte[] output = new byte[checked((int)length)];
        source.ReadExactly(output);
        if (source.ReadByte() != -1) throw InvalidContainer();
        return output;
    }

    private byte[] ReadBlock(long position, int length, int packedLength)
    {
        if (packedLength > (long)length + 65_536) throw InvalidContainer();
        _file.Position = position;
        byte[] packed = new byte[packedLength];
        _file.ReadExactly(packed);
        byte[] output = new byte[length == 0 ? 1 : length];
        var decoder = new BrotliDecoder();
        try
        {
            if (decoder.Decompress(packed, output, out int consumed, out int produced) != OperationStatus.Done ||
                consumed != packed.Length || produced != length)
                throw InvalidContainer();
        }
        finally { decoder.Dispose(); }
        return length == 0 ? [] : output;
    }

    public static void Write(Stream destination, int count, IEnumerable<(string Name, byte[] Bytes)> entries)
    {
        if (count is < 1 or > MaxEntries || destination.Position != 0 || destination.Length != 0) throw InvalidContainer();
        destination.Write(Magic);
        using var header = new BinaryWriter(destination, Utf8, leaveOpen: true);
        header.Write(Revision);
        header.Write(0L);
        header.Write(0);

        using var directory = new MemoryStream();
        using var index = new BinaryWriter(directory, Utf8, leaveOpen: true);
        index.Write(count);
        int written = 0;
        foreach (var (name, bytes) in entries)
        {
            byte[] nameBytes = Utf8.GetBytes(name);
            if (nameBytes.Length is < 1 or > ushort.MaxValue ||
                directory.Length + nameBytes.Length + 10 > MaxIndexBytes || ++written > count)
                throw InvalidContainer();

            long start = destination.Position;
            using (var compressor = new BrotliStream(destination, CompressionLevel.Optimal, leaveOpen: true))
                compressor.Write(bytes);
            index.Write((ushort)nameBytes.Length);
            index.Write(nameBytes);
            index.Write(bytes.Length);
            index.Write(checked((int)(destination.Position - start)));
            if (destination.Position > Package.MaxArchiveBytes) throw InvalidContainer();
        }
        if (written != count) throw InvalidContainer();

        long offset = destination.Position;
        directory.Position = 0;
        using (var compressor = new BrotliStream(destination, CompressionLevel.Optimal, leaveOpen: true))
            directory.CopyTo(compressor);
        long end = destination.Position;
        if (end > Package.MaxArchiveBytes) throw InvalidContainer();
        destination.Position = Magic.Length + 1;
        header.Write(offset);
        header.Write(checked((int)directory.Length));
        destination.Position = end;
    }

    private static InvalidDataException InvalidContainer() => new(UiText.Get("InvalidDintContainer"));
    public void Dispose() => _legacy?.Dispose();
    private readonly record struct NativeEntry(long Position, int Length, int PackedLength);
}
