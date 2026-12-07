using System.Buffers;
using System.Buffers.Binary;

namespace Passium.Internal.Data;

internal sealed class PayloadWriter
{
    private readonly ArrayBufferWriter<byte> _buffer = new(1 << 16);

    public void WriteByte(byte value)
    {
        _buffer.GetSpan(1)[0] = value;
        _buffer.Advance(1);
    }

    public void WriteUInt16(ushort value)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(_buffer.GetSpan(2), value);
        _buffer.Advance(2);
    }

    public void WriteUInt32(uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(_buffer.GetSpan(4), value);
        _buffer.Advance(4);
    }

    public void WriteInt32(int value)
    {
        BinaryPrimitives.WriteInt32LittleEndian(_buffer.GetSpan(4), value);
        _buffer.Advance(4);
    }

    public void WriteUInt64(ulong value)
    {
        BinaryPrimitives.WriteUInt64LittleEndian(_buffer.GetSpan(8), value);
        _buffer.Advance(8);
    }

    public void WriteSingle(float value)
    {
        BinaryPrimitives.WriteSingleLittleEndian(_buffer.GetSpan(4), value);
        _buffer.Advance(4);
    }

    public void WriteBytes(ReadOnlySpan<byte> bytes) => _buffer.Write(bytes);

    public void WriteShortAscii(string value)
    {
        if (value.Length is 0 or > byte.MaxValue)
        {
            throw new ArgumentException("ASCII field must contain between 1 and 255 characters.", nameof(value));
        }

        WriteByte((byte)value.Length);
        Span<byte> bytes = _buffer.GetSpan(value.Length);
        for (int k = 0; k < value.Length; k++)
        {
            char c = value[k];
            if (c is < (char)0x20 or > (char)0x7E)
            {
                throw new ArgumentException("ASCII field contains a character outside printable ASCII.", nameof(value));
            }

            bytes[k] = (byte)c;
        }

        _buffer.Advance(value.Length);
    }

    public byte[] ToArray() => _buffer.WrittenSpan.ToArray();
}
