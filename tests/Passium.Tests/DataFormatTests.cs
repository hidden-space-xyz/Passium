using System.Buffers.Binary;
using System.Text;
using Passium.Internal.Data;
using Passium.Internal.Markov;
using Passium.Internal.Zxcvbn;

namespace Passium.Tests;

/// <summary>
/// Unit tests for the binary data layer: the payload writer and reader, the compressed container, embedded resource
/// loading and the zxcvbn data format, including the rejection of malformed or tampered payloads.
/// </summary>
public sealed class DataFormatTests
{
    private const int SampleWordCountOffset = 9;
    private const int SampleFirstWordOffset = 14;
    private const int SampleGraphKeyOffset = 35;
    private const int SamplePayloadLength = 45;

    [Fact]
    internal void WriterEmitsLittleEndianFieldsThatTheReaderReadsBack()
    {
        var writer = new PayloadWriter();
        writer.WriteByte(0xAB);
        writer.WriteUInt16(0x1234);
        writer.WriteUInt32(0xDEADBEEF);
        writer.WriteInt32(-2);
        writer.WriteUInt64(0x0102030405060708);
        writer.WriteSingle(1.5f);
        writer.WriteBytes([9, 8, 7]);
        writer.WriteShortAscii("Hi ~!");
        byte[] bytes = writer.ToArray();

        byte[] expected =
        [
            0xAB,
            0x34, 0x12,
            0xEF, 0xBE, 0xAD, 0xDE,
            0xFE, 0xFF, 0xFF, 0xFF,
            0x08, 0x07, 0x06, 0x05, 0x04, 0x03, 0x02, 0x01,
            0x00, 0x00, 0xC0, 0x3F,
            9, 8, 7,
            5, (byte)'H', (byte)'i', (byte)' ', (byte)'~', (byte)'!',
        ];
        Assert.Equal(expected, bytes);

        var reader = new SpanReader(bytes);
        Assert.Equal(0xAB, reader.ReadByte());
        Assert.Equal(0x1234, reader.ReadUInt16());
        Assert.Equal(0xDEADBEEFu, reader.ReadUInt32());
        Assert.Equal(-2, reader.ReadInt32());
        Assert.Equal(0x0102030405060708UL, reader.ReadUInt64());
        Assert.Equal(1.5f, reader.ReadSingle());
        byte[] raw = reader.ReadBytes(3).ToArray();
        Assert.Equal(expected[23..26], raw);
        Assert.False(reader.IsAtEnd);
        Assert.Equal("Hi ~!", reader.ReadAscii(reader.ReadByte()));
        Assert.True(reader.IsAtEnd);
        reader.EnsureEnd();
    }

    [Fact]
    internal void WriterGrowsBeyondItsInitialBuffer()
    {
        var writer = new PayloadWriter();
        for (uint k = 0; k < 40_000; k++)
        {
            writer.WriteUInt32(k);
        }

        byte[] bytes = writer.ToArray();
        Assert.Equal(160_000, bytes.Length);
        Assert.Equal(39_999u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(bytes.Length - 4)));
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
            reader.ReadUInt32();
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
            reader.ReadUInt64();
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
            reader.ReadSingle();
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
        Assert.Throws<InvalidDataException>(() => EmbeddedData.LoadVerifiedPayload(EmbeddedData.ZxcvbnResourceName, EmbeddedResourceDigests.Zxcvbn[..31], ZxcvbnDataFormat.Kind));
        Assert.Throws<InvalidDataException>(() => EmbeddedData.LoadVerifiedPayload(EmbeddedData.ZxcvbnResourceName, [], ZxcvbnDataFormat.Kind));
        Assert.Throws<InvalidDataException>(() => EmbeddedData.LoadVerifiedPayload(EmbeddedData.ZxcvbnResourceName, EmbeddedResourceDigests.Zxcvbn, MarkovModelFormat.Kind));
    }

    [Fact]
    internal void EmbeddedZxcvbnPayloadRoundTripsByteForByte()
    {
        byte[] payload = LoadZxcvbnPayload();
        ZxcvbnRawData raw = ZxcvbnDataFormat.Deserialize(payload);
        byte[] serialized = ZxcvbnDataFormat.Serialize(raw);

        Assert.Equal(payload.Length, serialized.Length);
        Assert.True(payload.AsSpan().SequenceEqual(serialized));
        Assert.Equal(["passwords", "english_wikipedia", "female_names", "surnames", "us_tv_and_film", "male_names"], raw.Dictionaries.Select(d => d.Name));
        Assert.Equal(["qwerty", "dvorak", "keypad", "mac_keypad"], raw.Graphs.Select(g => g.Name));
        Assert.Contains(raw.Graphs[0].Keys, key => key.Neighbors.Contains(null));
        Assert.Equal(payload, DataContainer.Unpack(DataContainer.Pack(ZxcvbnDataFormat.Kind, serialized), ZxcvbnDataFormat.Kind));
    }

    [Fact]
    internal void SampleZxcvbnDataRoundTripsWithNullNeighbors()
    {
        byte[] payload = ZxcvbnDataFormat.Serialize(SampleRawData());
        Assert.Equal(SamplePayloadLength, payload.Length);
        Assert.Equal(ZxcvbnDataFormat.Version, BinaryPrimitives.ReadUInt16LittleEndian(payload));

        ZxcvbnRawData copy = ZxcvbnDataFormat.Deserialize(payload);
        RawDictionary dictionary = Assert.Single(copy.Dictionaries);
        Assert.Equal("words", dictionary.Name);
        Assert.Equal(["alpha", "beta"], dictionary.Words);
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
        byte[] payload = ZxcvbnDataFormat.Serialize(new ZxcvbnRawData([], []));
        Assert.Equal([1, 0, 0, 0], payload);
        ZxcvbnRawData copy = ZxcvbnDataFormat.Deserialize(payload);
        Assert.Empty(copy.Dictionaries);
        Assert.Empty(copy.Graphs);
    }

    [Theory]
    [InlineData("version")]
    [InlineData("negative-word-count")]
    [InlineData("excessive-word-count")]
    [InlineData("non-printable-word")]
    [InlineData("non-printable-neighbor")]
    [InlineData("oversized-dictionary-count")]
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
                BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(SampleWordCountOffset), 10_000_001);
                break;
            case "non-printable-word":
                payload[SampleFirstWordOffset] = 0x07;
                break;
            case "non-printable-neighbor":
                payload[SampleGraphKeyOffset + 3] = 0x80;
                break;
            case "oversized-dictionary-count":
                payload[2] = 2;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(tamper));
        }

        Assert.Throws<InvalidDataException>(() => ZxcvbnDataFormat.Deserialize(payload));
    }

    [Theory]
    [InlineData("dictionary-name")]
    [InlineData("word")]
    [InlineData("graph-name")]
    [InlineData("neighbor")]
    internal void EmptyZxcvbnFieldsAreRejectedLikeTheWriterRejectsThem(string field)
    {
        var writer = new PayloadWriter();
        writer.WriteUInt16(ZxcvbnDataFormat.Version);
        if (field is "dictionary-name" or "word")
        {
            writer.WriteByte(1);
            if (field == "dictionary-name")
            {
                writer.WriteByte(0);
                writer.WriteInt32(0);
            }
            else
            {
                writer.WriteShortAscii("words");
                writer.WriteInt32(1);
                writer.WriteByte(0);
            }

            writer.WriteByte(0);
        }
        else
        {
            writer.WriteByte(0);
            writer.WriteByte(1);
            if (field == "graph-name")
            {
                writer.WriteByte(0);
                writer.WriteByte(1);
                writer.WriteUInt16(0);
            }
            else
            {
                writer.WriteShortAscii("qwerty");
                writer.WriteByte(1);
                writer.WriteUInt16(1);
                writer.WriteUInt16('a');
                writer.WriteByte(0);
            }
        }

        byte[] payload = writer.ToArray();
        Assert.Throws<InvalidDataException>(() => ZxcvbnDataFormat.Deserialize(payload));
    }

    [Theory]
    [InlineData("word-count")]
    [InlineData("key-count")]
    internal void DeclaredZxcvbnSizesBeyondThePayloadAreRejectedBeforeAllocating(string field)
    {
        var writer = new PayloadWriter();
        writer.WriteUInt16(ZxcvbnDataFormat.Version);
        if (field == "word-count")
        {
            writer.WriteByte(1);
            writer.WriteShortAscii("words");
            writer.WriteInt32(10_000_000);
        }
        else
        {
            writer.WriteByte(0);
            writer.WriteByte(1);
            writer.WriteShortAscii("qwerty");
            writer.WriteByte(byte.MaxValue);
            writer.WriteUInt16(ushort.MaxValue);
        }

        byte[] payload = writer.ToArray();
        long allocated = AllocationProbe.BytesAllocatedBy(
            () => Assert.Throws<InvalidDataException>(() => ZxcvbnDataFormat.Deserialize(payload)));
        Assert.True(allocated < 64 * 1024, $"{allocated} bytes were allocated before the payload was rejected.");
    }

    [Fact]
    internal void NeighborsAsLongAsTheNullMarkerCannotBeWritten()
    {
        string longest = new('a', byte.MaxValue - 1);
        var data = new ZxcvbnRawData([], [new RawGraph("qwerty", 1, [new RawGraphKey('a', [longest])])]);
        ZxcvbnRawData copy = ZxcvbnDataFormat.Deserialize(ZxcvbnDataFormat.Serialize(data));
        Assert.Equal(longest, Assert.Single(Assert.Single(copy.Graphs).Keys).Neighbors[0]);

        var ambiguous = new ZxcvbnRawData([], [new RawGraph("qwerty", 1, [new RawGraphKey('a', [new string('a', byte.MaxValue)])])]);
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
        Assert.Throws<ArgumentNullException>(() => ZxcvbnDataFormat.Serialize(null!));
        Assert.Throws<ArgumentException>(() => ZxcvbnDataFormat.Serialize(new ZxcvbnRawData(
            [],
            [new RawGraph("qwerty", 2, [new RawGraphKey('a', ["b"])])])));
        Assert.Throws<ArgumentException>(() => ZxcvbnDataFormat.Serialize(new ZxcvbnRawData([new RawDictionary("words", ["ok", ""])], [])));
        Assert.Throws<ArgumentException>(() => ZxcvbnDataFormat.Serialize(new ZxcvbnRawData([new RawDictionary(string.Empty, ["ok"])], [])));
        Assert.Throws<ArgumentException>(() => ZxcvbnDataFormat.Serialize(new ZxcvbnRawData([], [new RawGraph("qwerty", 1, [new RawGraphKey('a', ["é"])])])));
    }

    [Fact]
    internal void ZxcvbnDataRequiresTheFourGraphsInOrder()
    {
        RawGraph[] graphs = [SampleGraph("qwerty"), SampleGraph("dvorak"), SampleGraph("keypad"), SampleGraph("mac_keypad")];
        RawDictionary[] dictionaries = [new RawDictionary("passwords", ["password", "123456"])];

        ZxcvbnData data = ZxcvbnData.Create(new ZxcvbnRawData(dictionaries, graphs));
        Assert.Equal(["passwords"], data.DictionaryNames);
        Assert.Equal(2, data.KeyboardStartingPositions);
        Assert.Equal(1.0, data.KeyboardAverageDegree);
        Assert.Equal(2, data.KeypadStartingPositions);
        Assert.Equal(1.0, data.KeypadAverageDegree);
        Assert.True(data.Trie.TryGetFirstEntry("123456", out TrieEntry entry));
        Assert.Equal(new TrieEntry(0, 2), entry);

        Assert.Throws<ArgumentNullException>(() => ZxcvbnData.Create(null!));
        Assert.Throws<InvalidDataException>(() => ZxcvbnData.Create(new ZxcvbnRawData(dictionaries, graphs[..3])));
        Assert.Throws<InvalidDataException>(() => ZxcvbnData.Create(new ZxcvbnRawData(dictionaries, [.. graphs, SampleGraph("extra")])));
        Assert.Throws<InvalidDataException>(() => ZxcvbnData.Create(new ZxcvbnRawData(dictionaries, [graphs[1], graphs[0], graphs[2], graphs[3]])));
        Assert.Throws<InvalidDataException>(() => ZxcvbnData.Create(new ZxcvbnRawData(dictionaries, [graphs[0], graphs[1], SampleGraph("numpad"), graphs[3]])));
    }

    [Fact]
    internal void AdjacencyGraphsRejectNonAsciiAndDuplicateKeys()
    {
        Assert.Throws<ArgumentNullException>(() => new AdjacencyGraph(null!));
        Assert.Throws<InvalidDataException>(() => new AdjacencyGraph(new RawGraph("qwerty", 1, [new RawGraphKey('\u0080', [null])])));
        Assert.Throws<InvalidDataException>(() => new AdjacencyGraph(new RawGraph("qwerty", 1, [new RawGraphKey('a', ["b"]), new RawGraphKey('a', [null])])));
    }

    [Fact]
    internal void AdjacencyGraphsExposeNeighborsOnlyForKnownKeys()
    {
        var dvorak = new AdjacencyGraph(new RawGraph("dvorak", 2, [new RawGraphKey('a', ["b", null]), new RawGraphKey('b', ["a", "c"])]));
        Assert.True(dvorak.IsKeyboard);
        Assert.Equal(2, dvorak.SlotCount);
        Assert.Equal(2, dvorak.StartingPositions);
        Assert.Equal(1.5, dvorak.AverageDegree);
        Assert.Equal(["b", null], dvorak.GetNeighbors('a').ToArray());
        Assert.Empty(dvorak.GetNeighbors('z').ToArray());
        Assert.Empty(dvorak.GetNeighbors('é').ToArray());

        var keypad = new AdjacencyGraph(new RawGraph("keypad", 1, [new RawGraphKey('1', ["2"])]));
        Assert.False(keypad.IsKeyboard);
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
        [new RawDictionary("words", ["alpha", "beta"])],
        [SampleGraph("qwerty")]);

    private static RawGraph SampleGraph(string name) =>
        new(name, 2, [new RawGraphKey('a', ["b", null]), new RawGraphKey('b', [null, "a"])]);
}
