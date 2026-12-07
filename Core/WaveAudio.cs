using System.Buffers.Binary;

namespace Documentos;

internal static class WaveAudio
{
    internal static void Validate(ReadOnlySpan<byte> data)
    {
        Contract.Need(data.Length > 44 && data[..4].SequenceEqual("RIFF"u8) &&
            BinaryPrimitives.ReadUInt32LittleEndian(data[4..]) == data.Length - 8 &&
            data[8..16].SequenceEqual("WAVEfmt "u8) &&
            BinaryPrimitives.ReadUInt32LittleEndian(data[16..]) == 16 &&
            BinaryPrimitives.ReadUInt16LittleEndian(data[20..]) == 1 &&
            BinaryPrimitives.ReadUInt16LittleEndian(data[34..]) == 16 &&
            data[36..40].SequenceEqual("data"u8) &&
            BinaryPrimitives.ReadUInt32LittleEndian(data[40..]) == data.Length - 44,
            UiText.Get("InvalidAudio"));
        int channels = BinaryPrimitives.ReadUInt16LittleEndian(data[22..]);
        uint rate = BinaryPrimitives.ReadUInt32LittleEndian(data[24..]);
        int frameSize = BinaryPrimitives.ReadUInt16LittleEndian(data[32..]);
        Contract.Need(channels is 1 or 2 && rate is >= 8000 and <= 48000 && frameSize == channels * 2 &&
            BinaryPrimitives.ReadUInt32LittleEndian(data[28..]) == rate * frameSize &&
            (data.Length - 44) % frameSize == 0, UiText.Get("InvalidAudio"));
    }
}
