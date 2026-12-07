using System.Buffers.Binary;
using System.Text;
using Passium.Internal.Data;
using Passium.Internal.Zxcvbn;

namespace Passium.Tests;

/// <summary>
/// Unit tests for the binary data layer: the payload writer and reader, the compressed container, embedded resource
/// loading and the zxcvbn data format, including the rejection of malformed or tampered payloads.
/// </summary>
public sealed class DataFormatTests
{
    private const int SampleWordCountOffset = 15;
    private const int SampleAlphaOffset = 19;
    private const int SampleBetaOffset = 34;
    private const int SampleAccentedOffset = 54;
    private const int SampleCjkOffset = 71;
    private const int SamplePayloadLength = 107;
    private const string SampleAccentedWord = "ñandú";
    private const string SampleCjkWord = "中";

    [Fact]
    internal void WriterEmitsLittleEndianFieldsThatTheReaderReadsBack()
    {
        var writer = new PayloadWriter();
        writer.WriteByte(0xAB);
        writer.WriteUInt16(0x1234);
        writer.WriteInt32(-2);
        writer.WriteBytes([9, 8, 7]);
        writer.WriteShortAscii("Hi ~!");
        byte[] bytes = writer.ToArray();

        byte[] expected =
        [
            0xAB,
            0x34, 0x12,
            0xFE, 0xFF, 0xFF, 0xFF,
            9, 8, 7,
            5, (byte)'H', (byte)'i', (byte)' ', (byte)'~', (byte)'!',
        ];
        Assert.Equal(expected, bytes);

        var reader = new SpanReader(bytes);
        Assert.Equal(0xAB, reader.ReadByte());
        Assert.Equal(0x1234, reader.ReadUInt16());
        Assert.Equal(-2, reader.ReadInt32());
        byte[] raw = reader.ReadBytes(3).ToArray();
        Assert.Equal(expected[7..10], raw);
        Assert.False(reader.IsAtEnd);
        Assert.Equal("Hi ~!", reader.ReadAscii(reader.ReadByte()));
        Assert.True(reader.IsAtEnd);
        reader.EnsureEnd();
    }

    [Fact]
    internal void WriterGrowsBeyondItsInitialBuffer()
    {
        var writer = new PayloadWriter();
        for (int k = 0; k < 40_000; k++)
        {
            writer.WriteInt32(k);
        }

        byte[] bytes = writer.ToArray();
        Assert.Equal(160_000, bytes.Length);
        Assert.Equal(39_999, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(bytes.Length - 4)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("tab\there")]
    [InlineData("new\nline")]
    [InlineData("café")]
    [InlineData("del\u007F")]
    internal void WriterRejectsAsciiFieldsOutsidePrintableAscii(string value)
    {
        var writer = new PayloadWriter();
        Assert.Throws<ArgumentException>(() => writer.WriteShortAscii(value));
    }

    [Fact]
    internal void WriterRejectsAsciiFieldsLongerThanOneLengthByteCanDescribe()
    {
        var writer = new PayloadWriter();
        writer.WriteShortAscii(new string('a', 255));
        Assert.Equal(256, writer.ToArray().Length);
        Assert.Throws<ArgumentException>(() => writer.WriteShortAscii(new string('a', 256)));
    }

    [Fact]
    internal void ReaderFailsClosedOnOverrunsNegativeCountsAndTrailingData()
    {
        byte[] data = [1, 2, 3];
        Assert.Throws<InvalidDataException>(() =>
        {
            var reader = new SpanReader(data);
            reader.ReadInt32();
        });
        Assert.Throws<InvalidDataException>(() =>
        {
            var reader = new SpanReader(data);
            reader.ReadBytes(-1);
        });
        Assert.Throws<InvalidDataException>(() =>
        {
            var reader = new SpanReader(data);
            reader.ReadByte();
            reader.ReadInt32();
        });
        Assert.Throws<InvalidDataException>(() =>
        {
            var reader = new SpanReader(data);
            reader.ReadUInt16();
            reader.EnsureEnd();
        });
        Assert.Throws<InvalidDataException>(() =>
        {
            var reader = new SpanReader([]);
            reader.ReadUInt16();
        });
    }

    [Theory]
    [InlineData((byte)0x00)]
    [InlineData((byte)0x1F)]
    [InlineData((byte)0x7F)]
    [InlineData((byte)0xFF)]
    internal void ReaderRejectsNonPrintableAscii(byte value)
    {
        byte[] data = [(byte)'a', value, (byte)'b'];
        Assert.Throws<InvalidDataException>(() =>
        {
            var reader = new SpanReader(data);
            reader.ReadAscii(3);
        });
    }

    [Fact]
    internal void ReaderAcceptsTheWholePrintableAsciiRange()
    {
        byte[] data = [.. Enumerable.Range(0x20, 0x7F - 0x20).Select(b => (byte)b)];
        var reader = new SpanReader(data);
        string text = reader.ReadAscii(data.Length);
        Assert.Equal(' ', text[0]);
        Assert.Equal('~', text[^1]);
        Assert.True(reader.IsAtEnd);
    }

    [Fact]
    internal void ContainerRejectsInvalidKindsAndOversizedPayloads()
    {
        Assert.Throws<ArgumentException>(() => DataContainer.Pack("ABC"u8, [1]));
        Assert.Throws<ArgumentException>(() => DataContainer.Pack("ABCDE"u8, [1]));
        Assert.Throws<ArgumentException>(() => DataContainer.Pack("TEST"u8, new byte[DataContainer.MaxPayloadLength + 1]));
    }

    [Fact]
    internal void ContainerRejectsForeignMagicAndKinds()
    {
        byte[] container = DataContainer.Pack("TEST"u8, Encoding.ASCII.GetBytes("passium"));
        byte[] badMagic = (byte[])container.Clone();
        badMagic[0] ^= 0xFF;

        Assert.Throws<InvalidDataException>(() => DataContainer.Unpack(badMagic, "TEST"u8));
        Assert.Throws<InvalidDataException>(() => DataContainer.Unpack(container, "ZXCV"u8));
    }

    [Fact]
    internal void ContainerRejectsDeclaredLengthsThatDoNotMatchThePayload()
    {
        byte[] payload = Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("passium-container", 200)));
        byte[] container = DataContainer.Pack("TEST"u8, payload);
        Assert.Equal("PSM1TEST"u8.ToArray(), container[..8]);
        Assert.Equal((uint)payload.Length, BinaryPrimitives.ReadUInt32LittleEndian(container.AsSpan(8)));

        Assert.Throws<InvalidDataException>(() => DataContainer.Unpack(WithDeclaredLength(container, (uint)(payload.Length - 1)), "TEST"u8));
        Assert.Throws<InvalidDataException>(() => DataContainer.Unpack(WithDeclaredLength(container, (uint)(payload.Length + 1)), "TEST"u8));
        Assert.Throws<InvalidDataException>(() => DataContainer.Unpack(WithDeclaredLength(container, (uint)DataContainer.MaxPayloadLength + 1), "TEST"u8));
        Assert.Throws<InvalidDataException>(() => DataContainer.Unpack(WithDeclaredLength(container, uint.MaxValue), "TEST"u8));
        Assert.Throws<InvalidDataException>(() => DataContainer.Unpack(container.AsSpan(0, DataContainer.HeaderLength - 1), "TEST"u8));
        Assert.Throws<InvalidDataException>(() => DataContainer.Unpack(container.AsSpan(0, DataContainer.HeaderLength), "TEST"u8));
        Assert.Equal(payload, DataContainer.Unpack(container, "TEST"u8));
    }

    [Fact]
    internal void CorruptedCompressedStreamsAreRejected()
    {
        byte[] payload = Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("passium-container", 200)));
        byte[] container = DataContainer.Pack("TEST"u8, payload);
        byte[] corrupted = (byte[])container.Clone();
        for (int k = DataContainer.HeaderLength; k < corrupted.Length; k++)
        {
            corrupted[k] = 0xFF;
        }

        Assert.Throws<InvalidDataException>(() => DataContainer.Unpack(corrupted, "TEST"u8));
    }

    [Fact]
    internal void MissingOrMisdeclaredEmbeddedResourcesFailClosed()
    {
        Assert.Throws<InvalidDataException>(() => EmbeddedData.LoadVerifiedPayload("Passium.Data.missing.bin", EmbeddedResourceDigests.Zxcvbn, ZxcvbnDataFormat.Kind));
        Assert.Throws<InvalidDataException>(() => EmbeddedData.LoadVerifiedPayload(EmbeddedData.ZxcvbnResourceName, new byte[EmbeddedResourceDigests.Zxcvbn.Length], ZxcvbnDataFormat.Kind));
        Assert.Throws<InvalidDataException>(() => EmbeddedData.LoadVerifiedPayload(EmbeddedData.ZxcvbnResourceName, EmbeddedResourceDigests.Zxcvbn[..31], ZxcvbnDataFormat.Kind));
        Assert.Throws<InvalidDataException>(() => EmbeddedData.LoadVerifiedPayload(EmbeddedData.ZxcvbnResourceName, [], ZxcvbnDataFormat.Kind));
        Assert.Throws<InvalidDataException>(() => EmbeddedData.LoadVerifiedPayload(EmbeddedData.ZxcvbnResourceName, EmbeddedResourceDigests.Zxcvbn, "TEST"u8));
    }

    [Fact]
    internal void EmbeddedZxcvbnPayloadRoundTripsByteForByte()
    {
        byte[] payload = LoadZxcvbnPayload();
        ZxcvbnRawData raw = ZxcvbnDataFormat.Deserialize(payload);
        byte[] serialized = ZxcvbnDataFormat.Serialize(raw);

        Assert.True(payload.AsSpan().SequenceEqual(serialized));
        Assert.Equal(388, raw.DictionaryNames.Count);
        Assert.Equal(["diceware-common", "passwords-common"], raw.DictionaryNames.Take(2));
        Assert.Equal(["azerty", "dvorak", "jcuken", "keypad", "keypadMac", "qwerty", "qwertz"], raw.Graphs.Select(g => g.Name));
        Assert.Contains(raw.Graphs[0].Keys, key => key.Neighbors.Contains(null));
        Assert.True(raw.Words.Count > 1_000_000);
    }

    [Fact]
    internal void SampleZxcvbnDataRoundTrips()
    {
        byte[] payload = ZxcvbnDataFormat.Serialize(SampleRawData());
        Assert.Equal(SamplePayloadLength, payload.Length);
        Assert.Equal(ZxcvbnDataFormat.Version, BinaryPrimitives.ReadUInt16LittleEndian(payload));

        ZxcvbnRawData copy = ZxcvbnDataFormat.Deserialize(payload);
        Assert.Equal(["words", "more"], copy.DictionaryNames);
        Assert.Equal(["alpha", "beta", SampleAccentedWord, SampleCjkWord], Enumerable.Range(0, copy.Words.Count).Select(copy.Words.GetWord));
        RawGraph graph = Assert.Single(copy.Graphs);
        Assert.Equal("qwerty", graph.Name);
        Assert.Equal(2, graph.SlotCount);
        Assert.Equal(['a', 'b'], graph.Keys.Select(k => k.Key));
        Assert.Equal(["b", null], graph.Keys[0].Neighbors);
        Assert.Equal([null, "a"], graph.Keys[1].Neighbors);
        Assert.True(payload.AsSpan().SequenceEqual(ZxcvbnDataFormat.Serialize(copy)));
    }

    [Fact]
    internal void EmptyZxcvbnDataRoundTrips()
    {
        byte[] payload = ZxcvbnDataFormat.Serialize(new ZxcvbnRawData([], WordIndex.Build([]), []));
        Assert.Equal([2, 0, 0, 0, 0, 0, 0, 0, 0], payload);
        ZxcvbnRawData copy = ZxcvbnDataFormat.Deserialize(payload);
        Assert.Empty(copy.DictionaryNames);
        Assert.Equal(0, copy.Words.Count);
        Assert.Empty(copy.Graphs);
    }

    [Theory]
    [InlineData("version")]
    [InlineData("negative-word-count")]
    [InlineData("excessive-word-count")]
    [InlineData("first-word-shares-a-prefix")]
    [InlineData("prefix-longer-than-previous-word")]
    [InlineData("empty-suffix")]
    [InlineData("unsorted-words")]
    [InlineData("truncated-unit")]
    [InlineData("continuation-byte-out-of-range")]
    [InlineData("overlong-two-byte-unit")]
    [InlineData("overlong-three-byte-unit")]
    [InlineData("invalid-lead-byte")]
    [InlineData("no-dictionary")]
    [InlineData("unknown-dictionary")]
    [InlineData("dictionaries-out-of-order")]
    [InlineData("zero-rank")]
    [InlineData("duplicate-graph-key")]
    [InlineData("empty-neighbor")]
    internal void TamperedZxcvbnPayloadsAreRejected(string tamper)
    {
        byte[] payload = ZxcvbnDataFormat.Serialize(SampleRawData());
        switch (tamper)
        {
            case "version":
                BinaryPrimitives.WriteUInt16LittleEndian(payload, (ushort)(ZxcvbnDataFormat.Version + 1));
                break;
            case "negative-word-count":
                BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(SampleWordCountOffset), -1);
                break;
            case "excessive-word-count":
                BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(SampleWordCountOffset), ZxcvbnDataFormat.MaxWordCount + 1);
                break;
            case "first-word-shares-a-prefix":
                payload[SampleAlphaOffset] = 1;
                break;
            case "prefix-longer-than-previous-word":
                payload[SampleBetaOffset] = 6;
                break;
            case "empty-suffix":
                payload[SampleAlphaOffset + 1] = 0;
                break;
            case "unsorted-words":
                payload[SampleBetaOffset + 2] = (byte)'a';
                break;
            case "truncated-unit":
                payload[SampleAccentedOffset + 2 + 5] = (byte)'x';
                payload[SampleAccentedOffset + 2 + 6] = 0x81;
                break;
            case "continuation-byte-out-of-range":
                payload[SampleAccentedOffset + 3] = 0x80;
                break;
            case "overlong-two-byte-unit":
                payload[SampleAccentedOffset + 2] = 0x80;
                payload[SampleAccentedOffset + 3] = (byte)'a';
                break;
            case "overlong-three-byte-unit":
                payload[SampleCjkOffset + 2] = 0xC0;
                payload[SampleCjkOffset + 3] = 0;
                break;
            case "invalid-lead-byte":
                payload[SampleCjkOffset + 2] = 0xC4;
                break;
            case "no-dictionary":
                BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(SampleAlphaOffset + 7), 0);
                break;
            case "unknown-dictionary":
                BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(SampleAlphaOffset + 9), 2);
                break;
            case "dictionaries-out-of-order":
                BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(SampleBetaOffset + 14), 0);
                break;
            case "zero-rank":
                BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(SampleAlphaOffset + 11), 0);
                break;
            case "duplicate-graph-key":
                BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(SamplePayloadLength - 6), 'a');
                break;
            case "empty-neighbor":
                payload[SamplePayloadLength - 10] = 0;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(tamper));
        }

        Assert.Throws<InvalidDataException>(() => ZxcvbnDataFormat.Deserialize(payload));
    }

    [Theory]
    [InlineData("dictionary-name")]
    [InlineData("duplicate-dictionary-name")]
    [InlineData("graph-name")]
    [InlineData("duplicate-graph-name")]
    internal void InvalidZxcvbnNamesAreRejected(string field)
    {
        var writer = new PayloadWriter();
        writer.WriteUInt16(ZxcvbnDataFormat.Version);
        if (field is "dictionary-name" or "duplicate-dictionary-name")
        {
            writer.WriteUInt16(2);
            if (field == "dictionary-name")
            {
                writer.WriteByte(0);
            }
            else
            {
                writer.WriteShortAscii("words");
                writer.WriteShortAscii("words");
            }

            writer.WriteInt32(0);
            writer.WriteByte(0);
        }
        else
        {
            writer.WriteUInt16(0);
            writer.WriteInt32(0);
            writer.WriteByte(2);
            if (field == "graph-name")
            {
                writer.WriteByte(0);
            }
            else
            {
                for (int g = 0; g < 2; g++)
                {
                    writer.WriteShortAscii("qwerty");
                    writer.WriteByte(1);
                    writer.WriteUInt16(0);
                }
            }
        }

        byte[] payload = writer.ToArray();
        Assert.Throws<InvalidDataException>(() => ZxcvbnDataFormat.Deserialize(payload));
    }

    [Theory]
    [InlineData("word-count")]
    [InlineData("hit-count")]
    [InlineData("key-count")]
    internal void DeclaredZxcvbnSizesBeyondThePayloadAreRejectedBeforeAllocating(string field)
    {
        var writer = new PayloadWriter();
        writer.WriteUInt16(ZxcvbnDataFormat.Version);
        if (field == "word-count")
        {
            writer.WriteUInt16(1);
            writer.WriteShortAscii("words");
            writer.WriteInt32(ZxcvbnDataFormat.MaxWordCount);
        }
        else if (field == "hit-count")
        {
            writer.WriteUInt16(1);
            writer.WriteShortAscii("words");
            writer.WriteInt32(1);
            writer.WriteByte(0);
            writer.WriteByte(1);
            writer.WriteByte((byte)'a');
            writer.WriteUInt16(ushort.MaxValue);
            writer.WriteBytes(new byte[8]);
        }
        else
        {
            writer.WriteUInt16(0);
            writer.WriteInt32(0);
            writer.WriteByte(1);
            writer.WriteShortAscii("qwerty");
            writer.WriteByte(byte.MaxValue);
            writer.WriteUInt16(ushort.MaxValue);
        }

        byte[] payload = writer.ToArray();
        long allocated = BytesAllocatedBy(
            () => Assert.Throws<InvalidDataException>(() => ZxcvbnDataFormat.Deserialize(payload)));
        Assert.True(allocated < 64 * 1024, $"{allocated} bytes were allocated before the payload was rejected.");
    }

    [Fact]
    internal void NeighborsAsLongAsTheNullMarkerCannotBeWritten()
    {
        string longest = new((char)0x0436, byte.MaxValue - 1);
        var data = new ZxcvbnRawData([], WordIndex.Build([]), [new RawGraph("jcuken", 1, [new RawGraphKey((char)0x0436, [longest])])]);
        ZxcvbnRawData copy = ZxcvbnDataFormat.Deserialize(ZxcvbnDataFormat.Serialize(data));
        RawGraphKey key = Assert.Single(Assert.Single(copy.Graphs).Keys);
        Assert.Equal((char)0x0436, key.Key);
        Assert.Equal(longest, key.Neighbors[0]);

        var ambiguous = new ZxcvbnRawData([], WordIndex.Build([]), [new RawGraph("qwerty", 1, [new RawGraphKey('a', [new string('a', byte.MaxValue)])])]);
        Assert.Throws<ArgumentException>(() => ZxcvbnDataFormat.Serialize(ambiguous));
    }

    [Fact]
    internal void EveryTruncationOfAZxcvbnPayloadIsRejected()
    {
        byte[] payload = ZxcvbnDataFormat.Serialize(SampleRawData());
        for (int length = 0; length < payload.Length; length++)
        {
            byte[] truncated = payload[..length];
            Assert.Throws<InvalidDataException>(() => ZxcvbnDataFormat.Deserialize(truncated));
        }

        byte[] extended = [.. payload, 0];
        Assert.Throws<InvalidDataException>(() => ZxcvbnDataFormat.Deserialize(extended));
    }

    [Fact]
    internal void ZxcvbnSerializerRejectsDataItCannotEncode()
    {
        WordIndex words = WordIndex.Build([["ok"]]);
        Assert.Throws<ArgumentNullException>(() => ZxcvbnDataFormat.Serialize(null!));
        Assert.Throws<ArgumentException>(() => ZxcvbnDataFormat.Serialize(new ZxcvbnRawData([], WordIndex.Build([]), [new RawGraph("qwerty", 2, [new RawGraphKey('a', ["b"])])])));
        Assert.Throws<ArgumentException>(() => ZxcvbnDataFormat.Serialize(new ZxcvbnRawData([], WordIndex.Build([]), [new RawGraph("qwerty", 1, [new RawGraphKey('a', [string.Empty])])])));
        Assert.Throws<ArgumentException>(() => ZxcvbnDataFormat.Serialize(new ZxcvbnRawData([], words, [])));
        Assert.Throws<ArgumentException>(() => ZxcvbnDataFormat.Serialize(new ZxcvbnRawData([string.Empty], words, [])));
        Assert.Throws<ArgumentException>(() => ZxcvbnDataFormat.Serialize(new ZxcvbnRawData([.. Enumerable.Range(0, WordIndex.MaxDictionaries + 1).Select(d => "d" + d)], WordIndex.Build([]), [])));
    }

    private static long BytesAllocatedBy(Action action)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        action();
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    private static byte[] LoadZxcvbnPayload() =>
        EmbeddedData.LoadVerifiedPayload(EmbeddedData.ZxcvbnResourceName, EmbeddedResourceDigests.Zxcvbn, ZxcvbnDataFormat.Kind);

    private static byte[] WithDeclaredLength(byte[] container, uint length)
    {
        byte[] copy = (byte[])container.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(copy.AsSpan(8), length);
        return copy;
    }

    private static ZxcvbnRawData SampleRawData() => new(
        ["words", "more"],
        WordIndex.Build([["alpha", "beta", "alpha"], ["beta", SampleAccentedWord, SampleCjkWord]]),
        [new RawGraph("qwerty", 2, [new RawGraphKey('a', ["b", null]), new RawGraphKey('b', [null, "a"])])]);
}
