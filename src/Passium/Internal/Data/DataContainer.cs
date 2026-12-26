using System.Buffers.Binary;
using System.IO.Compression;

namespace Passium.Internal.Data;

internal static class DataContainer
{
    public const int HeaderLength = 12;
    public const int MaxPayloadLength = 64 * 1024 * 1024;

    private static ReadOnlySpan<byte> Magic => "PSM1"u8;

    public static byte[] Unpack(ReadOnlySpan<byte> container, ReadOnlySpan<byte> expectedKind)
    {
        if (container.Length < HeaderLength
            || !container[..4].SequenceEqual(Magic)
            || !container.Slice(4, 4).SequenceEqual(expectedKind))
        {
            throw new InvalidDataException("Passium embedded data has an unexpected header.");
        }

        var length = BinaryPrimitives.ReadUInt32LittleEndian(container.Slice(8, 4));
        if (length > MaxPayloadLength)
        {
            throw new InvalidDataException("Passium embedded data declares an invalid length.");
        }

        var payload = new byte[length];
        if (!BrotliDecoder.TryDecompress(container[HeaderLength..], payload, out var written) || written != payload.Length)
        {
            throw new InvalidDataException("Passium embedded data could not be decompressed.");
        }

        return payload;
    }
}
