using System.Buffers;
using System.Buffers.Binary;
using System.Text;

namespace Passium.UnitTests.DataWriters;

/// <summary>
/// Writes the primitive fields of an embedded data payload, valid or not, for the tests of its reader.
/// </summary>
internal sealed class PayloadWriter
{
    private readonly ArrayBufferWriter<byte> _buffer = new();

    public void WriteByte(byte value) => _buffer.Write([value]);

    public void WriteUInt16(ushort value)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(_buffer.GetSpan(2), value);
        _buffer.Advance(2);
    }

    public void WriteInt32(int value)
    {
        BinaryPrimitives.WriteInt32LittleEndian(_buffer.GetSpan(4), value);
        _buffer.Advance(4);
    }

    public void WriteBytes(ReadOnlySpan<byte> bytes) => _buffer.Write(bytes);

    public void WriteShortAscii(string value)
    {
        WriteByte(checked((byte)value.Length));
        WriteBytes(Encoding.ASCII.GetBytes(value));
    }

    public byte[] ToArray() => _buffer.WrittenSpan.ToArray();
}
