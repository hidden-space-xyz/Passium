using System.Buffers.Binary;
using System.IO.Compression;
using Passium.Internal.Data;

namespace Passium.UnitTests.DataWriters;

/// <summary>
/// Packs a payload in the compressed container that <see cref="DataContainer"/> reads.
/// </summary>
internal static class DataContainerWriter
{
    public static byte[] Pack(ReadOnlySpan<byte> kind, ReadOnlySpan<byte> payload)
    {
        var compressed = new byte[BrotliEncoder.GetMaxCompressedLength(payload.Length)];
        Assert.True(BrotliEncoder.TryCompress(payload, compressed, out var written));
        var header = new byte[DataContainer.HeaderLength];
        "PSM1"u8.CopyTo(header);
        kind.CopyTo(header.AsSpan(4));
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(8), (uint)payload.Length);
        return [.. header, .. compressed.AsSpan(0, written)];
    }
}
