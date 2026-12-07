using Passium.Internal.Data;

namespace Passium.Internal.Zxcvbn;

internal sealed record RawDictionary(string Name, IReadOnlyList<string> Words);

internal sealed record RawGraphKey(char Key, IReadOnlyList<string?> Neighbors);

internal sealed record RawGraph(string Name, int SlotCount, IReadOnlyList<RawGraphKey> Keys);

internal sealed record ZxcvbnRawData(IReadOnlyList<RawDictionary> Dictionaries, IReadOnlyList<RawGraph> Graphs);

internal static class ZxcvbnDataFormat
{
    public const ushort Version = 1;

    private const byte NullNeighbor = 0xFF;
    private const int MinShortAsciiLength = 2;

    public static ReadOnlySpan<byte> Kind => "ZXCV"u8;

    public static byte[] Serialize(ZxcvbnRawData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var writer = new PayloadWriter();
        writer.WriteUInt16(Version);

        writer.WriteByte(checked((byte)data.Dictionaries.Count));
        foreach (RawDictionary dictionary in data.Dictionaries)
        {
            writer.WriteShortAscii(dictionary.Name);
            writer.WriteInt32(dictionary.Words.Count);
            foreach (string word in dictionary.Words)
            {
                writer.WriteShortAscii(word);
            }
        }

        writer.WriteByte(checked((byte)data.Graphs.Count));
        foreach (RawGraph graph in data.Graphs)
        {
            writer.WriteShortAscii(graph.Name);
            writer.WriteByte(checked((byte)graph.SlotCount));
            writer.WriteUInt16(checked((ushort)graph.Keys.Count));
            foreach (RawGraphKey key in graph.Keys)
            {
                if (key.Neighbors.Count != graph.SlotCount)
                {
                    throw new ArgumentException($"Graph '{graph.Name}' has a key with an unexpected number of neighbors.", nameof(data));
                }

                writer.WriteUInt16(key.Key);
                foreach (string? neighbor in key.Neighbors)
                {
                    if (neighbor is null)
                    {
                        writer.WriteByte(NullNeighbor);
                    }
                    else if (neighbor.Length >= NullNeighbor)
                    {
                        throw new ArgumentException($"Graph '{graph.Name}' has a neighbor that is too long.", nameof(data));
                    }
                    else
                    {
                        writer.WriteShortAscii(neighbor);
                    }
                }
            }
        }

        return writer.ToArray();
    }

    public static ZxcvbnRawData Deserialize(ReadOnlySpan<byte> payload)
    {
        var reader = new SpanReader(payload);
        if (reader.ReadUInt16() != Version)
        {
            throw new InvalidDataException("Unsupported zxcvbn data version.");
        }

        int dictionaryCount = reader.ReadByte();
        var dictionaries = new RawDictionary[dictionaryCount];
        for (int d = 0; d < dictionaryCount; d++)
        {
            string name = reader.ReadShortAscii();
            int wordCount = reader.ReadInt32();
            if (wordCount is < 0 or > 10_000_000)
            {
                throw new InvalidDataException("Invalid dictionary size.");
            }

            reader.EnsureAvailable((ulong)wordCount * MinShortAsciiLength);
            var words = new string[wordCount];
            for (int w = 0; w < wordCount; w++)
            {
                words[w] = reader.ReadShortAscii();
            }

            dictionaries[d] = new RawDictionary(name, words);
        }

        int graphCount = reader.ReadByte();
        var graphs = new RawGraph[graphCount];
        for (int g = 0; g < graphCount; g++)
        {
            string name = reader.ReadShortAscii();
            int slotCount = reader.ReadByte();
            int keyCount = reader.ReadUInt16();
            reader.EnsureAvailable((ulong)keyCount * (ulong)(sizeof(ushort) + slotCount));
            var keys = new RawGraphKey[keyCount];
            for (int k = 0; k < keyCount; k++)
            {
                char key = (char)reader.ReadUInt16();
                var neighbors = new string?[slotCount];
                for (int s = 0; s < slotCount; s++)
                {
                    byte length = reader.ReadByte();
                    if (length == 0)
                    {
                        throw new InvalidDataException("Empty zxcvbn graph neighbor.");
                    }

                    neighbors[s] = length == NullNeighbor ? null : reader.ReadAscii(length);
                }

                keys[k] = new RawGraphKey(key, neighbors);
            }

            graphs[g] = new RawGraph(name, slotCount, keys);
        }

        reader.EnsureEnd();
        return new ZxcvbnRawData(dictionaries, graphs);
    }
}
