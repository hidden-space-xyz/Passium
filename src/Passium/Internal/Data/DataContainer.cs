using System.Buffers.Binary;
using System.IO.Compression;

namespace Passium.Internal.Data;

internal static class DataContainer
{
    public const int HeaderLength = 12;
    public const int MaxPayloadLength = 64 * 1024 * 1024;

    private const int BrotliQuality = 11;
    private const int BrotliWindowBits = 24;

    private static ReadOnlySpan<byte> Magic => "PSM1"u8;

    public static byte[] Pack(ReadOnlySpan<byte> kind, ReadOnlySpan<byte> payload)
    {
        if (kind.Length != 4)
        {
            throw new ArgumentException("Container kind must be exactly four bytes.", nameof(kind));
        }

        if (payload.Length > MaxPayloadLength)
        {
            throw new ArgumentException("Payload is too large.", nameof(payload));
        }

        byte[] compressed = new byte[BrotliEncoder.GetMaxCompressedLength(payload.Length)];
        if (!BrotliEncoder.TryCompress(payload, compressed, out int written, BrotliQuality, BrotliWindowBits))
        {
            throw new InvalidOperationException("Brotli compression failed.");
        }

        byte[] container = new byte[HeaderLength + written];
        Magic.CopyTo(container);
        kind.CopyTo(container.AsSpan(4));
        BinaryPrimitives.WriteUInt32LittleEndian(container.AsSpan(8), (uint)payload.Length);
        compressed.AsSpan(0, written).CopyTo(container.AsSpan(HeaderLength));
        return container;
    }

    public static byte[] Unpack(ReadOnlySpan<byte> container, ReadOnlySpan<byte> expectedKind)
    {
        if (container.Length < HeaderLength
            || !container[..4].SequenceEqual(Magic)
            || !container.Slice(4, 4).SequenceEqual(expectedKind))
        {
            throw new InvalidDataException("Passium embedded data has an unexpected header.");
        }

        uint length = BinaryPrimitives.ReadUInt32LittleEndian(container.Slice(8, 4));
        if (length > MaxPayloadLength)
        {
            throw new InvalidDataException("Passium embedded data declares an invalid length.");
        }

        byte[] payload = new byte[length];
        if (!BrotliDecoder.TryDecompress(container[HeaderLength..], payload, out int written) || written != payload.Length)
        {
            throw new InvalidDataException("Passium embedded data could not be decompressed.");
        }

        return payload;
    }
}
