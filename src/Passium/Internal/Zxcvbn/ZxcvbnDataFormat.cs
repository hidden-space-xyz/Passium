using Passium.Internal.Data;

namespace Passium.Internal.Zxcvbn;

internal sealed record RawGraphKey(char Key, IReadOnlyList<string?> Neighbors);

internal sealed record RawGraph(string Name, int SlotCount, IReadOnlyList<RawGraphKey> Keys);

internal sealed record ZxcvbnRawData(IReadOnlyList<string> DictionaryNames, WordIndex Words, IReadOnlyList<RawGraph> Graphs);

internal static class ZxcvbnDataFormat
{
    public const ushort Version = 2;
    public const int MaxWordCount = 10_000_000;

    private const byte NullNeighbor = 0xFF;
    private const int MinEncodedWordSize = 11;

    public static ReadOnlySpan<byte> Kind => "ZXCV"u8;

    public static byte[] Serialize(ZxcvbnRawData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.DictionaryNames.Count > WordIndex.MaxDictionaries)
        {
            throw new ArgumentException("Too many dictionaries.", nameof(data));
        }

        var writer = new PayloadWriter();
        writer.WriteUInt16(Version);
        writer.WriteUInt16((ushort)data.DictionaryNames.Count);
        foreach (string name in data.DictionaryNames)
        {
            writer.WriteShortAscii(name);
        }

        WordIndex words = data.Words;
        writer.WriteInt32(words.Count);
        ReadOnlySpan<byte> previous = [];
        for (int w = 0; w < words.Count; w++)
        {
            ReadOnlySpan<byte> word = words.GetEncodedWord(w);
            int shared = previous.CommonPrefixLength(word);
            writer.WriteByte((byte)shared);
            writer.WriteByte((byte)(word.Length - shared));
            writer.WriteBytes(word[shared..]);
            int hitStart = words.GetHitStart(w);
            int hitEnd = words.GetHitEnd(w);
            writer.WriteUInt16(checked((ushort)(hitEnd - hitStart)));
            for (int h = hitStart; h < hitEnd; h++)
            {
                if (words.GetHitDictionary(h) >= data.DictionaryNames.Count)
                {
                    throw new ArgumentException("A word refers to a dictionary that does not exist.", nameof(data));
                }

                writer.WriteUInt16((ushort)words.GetHitDictionary(h));
                writer.WriteInt32(words.GetHitRank(h));
            }

            previous = word;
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
                    else if (neighbor.Length is 0 or >= NullNeighbor)
                    {
                        throw new ArgumentException($"Graph '{graph.Name}' has an empty or too long neighbor.", nameof(data));
                    }
                    else
                    {
                        writer.WriteByte((byte)neighbor.Length);
                        foreach (char c in neighbor)
                        {
                            writer.WriteUInt16(c);
                        }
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

        int dictionaryCount = reader.ReadUInt16();
        var names = new string[dictionaryCount];
        var uniqueNames = new HashSet<string>(StringComparer.Ordinal);
        for (int d = 0; d < dictionaryCount; d++)
        {
            names[d] = reader.ReadShortAscii();
            if (!uniqueNames.Add(names[d]))
            {
                throw new InvalidDataException("Duplicate zxcvbn dictionary name.");
            }
        }

        WordIndex words = ReadWords(ref reader, dictionaryCount);
        RawGraph[] graphs = ReadGraphs(ref reader);
        reader.EnsureEnd();
        return new ZxcvbnRawData(names, words, graphs);
    }

    private static WordIndex ReadWords(ref SpanReader reader, int dictionaryCount)
    {
        int wordCount = reader.ReadInt32();
        if (wordCount is < 0 or > MaxWordCount)
        {
            throw new InvalidDataException("Invalid zxcvbn word count.");
        }

        reader.EnsureAvailable((ulong)wordCount * MinEncodedWordSize);
        var bytes = new GrowableArray<byte>(wordCount * 8);
        int[] wordStart = new int[wordCount + 1];
        int[] hitStart = new int[wordCount + 1];
        var hitDictionary = new GrowableArray<ushort>(wordCount);
        var hitRank = new GrowableArray<int>(wordCount);
        int previousStart = 0;
        int previousLength = 0;
        for (int w = 0; w < wordCount; w++)
        {
            int shared = reader.ReadByte();
            int suffixLength = reader.ReadByte();
            if (shared > previousLength || suffixLength == 0 || shared + suffixLength > WordIndex.MaxEncodedWordLength)
            {
                throw new InvalidDataException("Invalid zxcvbn word prefix.");
            }

            ReadOnlySpan<byte> suffix = reader.ReadBytes(suffixLength);
            if (shared < previousLength && suffix[0] <= bytes[previousStart + shared])
            {
                throw new InvalidDataException("zxcvbn words are not sorted.");
            }

            int start = bytes.Count;
            bytes.AddRange(bytes.AsSpan(previousStart, shared));
            bytes.AddRange(suffix);
            ValidateEncoding(bytes.AsSpan(start, shared + suffixLength));
            wordStart[w] = start;
            hitStart[w] = hitRank.Count;
            ReadHits(ref reader, dictionaryCount, ref hitDictionary, ref hitRank);
            previousStart = start;
            previousLength = shared + suffixLength;
        }

        wordStart[wordCount] = bytes.Count;
        hitStart[wordCount] = hitRank.Count;
        return new WordIndex(bytes.ToArray(), wordStart, hitStart, hitDictionary.ToArray(), hitRank.ToArray());
    }

    private static void ReadHits(ref SpanReader reader, int dictionaryCount, ref GrowableArray<ushort> hitDictionary, ref GrowableArray<int> hitRank)
    {
        int hitCount = reader.ReadUInt16();
        if (hitCount == 0)
        {
            throw new InvalidDataException("A zxcvbn word belongs to no dictionary.");
        }

        reader.EnsureAvailable((ulong)hitCount * (sizeof(ushort) + sizeof(int)));
        int previousDictionary = -1;
        for (int h = 0; h < hitCount; h++)
        {
            int dictionary = reader.ReadUInt16();
            int rank = reader.ReadInt32();
            if (dictionary <= previousDictionary || dictionary >= dictionaryCount || rank <= 0)
            {
                throw new InvalidDataException("Invalid zxcvbn dictionary entry.");
            }

            hitDictionary.Add((ushort)dictionary);
            hitRank.Add(rank);
            previousDictionary = dictionary;
        }
    }

    private static void ValidateEncoding(ReadOnlySpan<byte> word)
    {
        int position = 0;
        while (position < word.Length)
        {
            if (!WordIndex.TryDecode(word, ref position, out _))
            {
                throw new InvalidDataException("Invalid zxcvbn word encoding.");
            }
        }
    }

    private static RawGraph[] ReadGraphs(ref SpanReader reader)
    {
        int graphCount = reader.ReadByte();
        var graphs = new RawGraph[graphCount];
        var graphNames = new HashSet<string>(StringComparer.Ordinal);
        for (int g = 0; g < graphCount; g++)
        {
            string name = reader.ReadShortAscii();
            if (!graphNames.Add(name))
            {
                throw new InvalidDataException("Duplicate zxcvbn graph name.");
            }

            int slotCount = reader.ReadByte();
            int keyCount = reader.ReadUInt16();
            reader.EnsureAvailable((ulong)keyCount * (ulong)(sizeof(ushort) + slotCount));
            var keys = new RawGraphKey[keyCount];
            var seenKeys = new HashSet<char>();
            for (int k = 0; k < keyCount; k++)
            {
                char key = (char)reader.ReadUInt16();
                if (!seenKeys.Add(key))
                {
                    throw new InvalidDataException("Duplicate zxcvbn graph key.");
                }

                var neighbors = new string?[slotCount];
                for (int s = 0; s < slotCount; s++)
                {
                    neighbors[s] = ReadNeighbor(ref reader);
                }

                keys[k] = new RawGraphKey(key, neighbors);
            }

            graphs[g] = new RawGraph(name, slotCount, keys);
        }

        return graphs;
    }

    private static string? ReadNeighbor(ref SpanReader reader)
    {
        byte length = reader.ReadByte();
        if (length == NullNeighbor)
        {
            return null;
        }

        if (length == 0)
        {
            throw new InvalidDataException("Empty zxcvbn graph neighbor.");
        }

        Span<char> chars = stackalloc char[length];
        for (int k = 0; k < length; k++)
        {
            chars[k] = (char)reader.ReadUInt16();
        }

        return new string(chars);
    }

    private struct GrowableArray<T>
    {
        private T[] _items;

        public GrowableArray(int capacity)
        {
            _items = new T[Math.Max(capacity, 4)];
            Count = 0;
        }

        public int Count { get; private set; }

        public readonly T this[int index] => _items[index];

        public void Add(T item)
        {
            Reserve(1);
            _items[Count++] = item;
        }

        public void AddRange(ReadOnlySpan<T> items)
        {
            Reserve(items.Length);
            items.CopyTo(_items.AsSpan(Count));
            Count += items.Length;
        }

        public readonly ReadOnlySpan<T> AsSpan(int start, int length) => _items.AsSpan(start, length);

        public readonly T[] ToArray() => _items.AsSpan(0, Count).ToArray();

        private void Reserve(int extra)
        {
            if (Count + extra > _items.Length)
            {
                Array.Resize(ref _items, Math.Max(_items.Length * 2, Count + extra));
            }
        }
    }
}
