using Passium.Internal.Zxcvbn;

namespace Passium.UnitTests.DataWriters;

/// <summary>
/// Serializes zxcvbn data in the format that <see cref="ZxcvbnDataFormat"/> reads and that
/// <c>scripts/parity/build-data.mjs</c> writes.
/// </summary>
internal static class ZxcvbnDataWriter
{
    public static byte[] Serialize(ZxcvbnRawData data)
    {
        var writer = new PayloadWriter();
        writer.WriteUInt16(ZxcvbnDataFormat.Version);
        writer.WriteUInt16(checked((ushort)data.DictionaryNames.Count));
        foreach (var name in data.DictionaryNames)
        {
            writer.WriteShortAscii(name);
        }

        WriteWords(writer, data.Words);
        writer.WriteByte(checked((byte)data.Graphs.Count));
        foreach (var graph in data.Graphs)
        {
            WriteGraph(writer, graph);
        }

        return writer.ToArray();
    }

    private static void WriteWords(PayloadWriter writer, WordIndex words)
    {
        writer.WriteInt32(words.Count);
        ReadOnlySpan<byte> previous = [];
        for (var w = 0; w < words.Count; w++)
        {
            var word = words.GetEncodedWord(w);
            var shared = previous.CommonPrefixLength(word);
            writer.WriteByte((byte)shared);
            writer.WriteByte((byte)(word.Length - shared));
            writer.WriteBytes(word[shared..]);
            writer.WriteUInt16(checked((ushort)(words.GetHitEnd(w) - words.GetHitStart(w))));
            for (var h = words.GetHitStart(w); h < words.GetHitEnd(w); h++)
            {
                writer.WriteUInt16((ushort)words.GetHitDictionary(h));
                writer.WriteInt32(words.GetHitRank(h));
            }

            previous = word;
        }
    }

    private static void WriteGraph(PayloadWriter writer, RawGraph graph)
    {
        writer.WriteShortAscii(graph.Name);
        writer.WriteByte(checked((byte)graph.SlotCount));
        writer.WriteUInt16(checked((ushort)graph.Keys.Count));
        foreach (var key in graph.Keys)
        {
            writer.WriteUInt16(key.Key);
            foreach (var neighbor in key.Neighbors)
            {
                writer.WriteByte(neighbor is null ? byte.MaxValue : checked((byte)neighbor.Length));
                foreach (var c in neighbor ?? string.Empty)
                {
                    writer.WriteUInt16(c);
                }
            }
        }
    }
}
