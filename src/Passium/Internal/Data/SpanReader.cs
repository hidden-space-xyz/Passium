using System.Buffers.Binary;
using System.Text;

namespace Passium.Internal.Data;

internal ref struct SpanReader
{
    private readonly ReadOnlySpan<byte> _data;
    private int _position;

    public SpanReader(ReadOnlySpan<byte> data)
    {
        _data = data;
        _position = 0;
    }

    public readonly bool IsAtEnd => _position == _data.Length;

    public byte ReadByte() => Take(1)[0];

    public ushort ReadUInt16() => BinaryPrimitives.ReadUInt16LittleEndian(Take(2));

    public uint ReadUInt32() => BinaryPrimitives.ReadUInt32LittleEndian(Take(4));

    public int ReadInt32() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));

    public ulong ReadUInt64() => BinaryPrimitives.ReadUInt64LittleEndian(Take(8));

    public float ReadSingle() => BinaryPrimitives.ReadSingleLittleEndian(Take(4));

    public ReadOnlySpan<byte> ReadBytes(int count)
    {
        if (count < 0)
        {
            throw Invalid();
        }

        return Take(count);
    }

    public string ReadAscii(int length)
    {
        ReadOnlySpan<byte> bytes = ReadBytes(length);
        foreach (byte b in bytes)
        {
            if (b is < 0x20 or > 0x7E)
            {
                throw Invalid();
            }
        }

        return Encoding.ASCII.GetString(bytes);
    }

    public string ReadShortAscii()
    {
        byte length = ReadByte();
        if (length == 0)
        {
            throw Invalid();
        }

        return ReadAscii(length);
    }

    public readonly void EnsureAvailable(ulong count)
    {
        if (count > (ulong)(_data.Length - _position))
        {
            throw Invalid();
        }
    }

    public readonly void EnsureEnd()
    {
        if (!IsAtEnd)
        {
            throw Invalid();
        }
    }

    private ReadOnlySpan<byte> Take(int count)
    {
        if (count > _data.Length - _position)
        {
            throw Invalid();
        }

        ReadOnlySpan<byte> slice = _data.Slice(_position, count);
        _position += count;
        return slice;
    }

    private static InvalidDataException Invalid() => new("Passium embedded data is malformed.");
}
