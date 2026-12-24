namespace Passium.Internal.Zxcvbn;

internal struct WordRange
{
    public int Lo;
    public int Hi;
    public int ByteDepth;

    public readonly bool IsEmpty => Lo >= Hi;
}

internal sealed class WordIndex
{
    public const int MaxEncodedWordLength = byte.MaxValue;
    public const int MaxDictionaries = ushort.MaxValue;

    private const int FirstByteTableLength = 257;

    private readonly byte[] _bytes;
    private readonly int[] _wordStart;
    private readonly int[] _hitStart;
    private readonly ushort[] _hitDictionary;
    private readonly int[] _hitRank;
    private readonly int[] _firstByteStart;

    internal WordIndex(byte[] bytes, int[] wordStart, int[] hitStart, ushort[] hitDictionary, int[] hitRank)
    {
        _bytes = bytes;
        _wordStart = wordStart;
        _hitStart = hitStart;
        _hitDictionary = hitDictionary;
        _hitRank = hitRank;
        _firstByteStart = new int[FirstByteTableLength];
        var word = 0;
        for (var value = 0; value < FirstByteTableLength; value++)
        {
            while (word < Count && _bytes[_wordStart[word]] < value)
            {
                word++;
            }

            _firstByteStart[value] = word;
        }
    }

    public int Count => _wordStart.Length - 1;

    public int HitCount => _hitRank.Length;

    public WordRange All => new() { Lo = 0, Hi = Count, ByteDepth = 0 };

    public static int Encode(char c, Span<byte> destination)
    {
        if (c < 0x80)
        {
            destination[0] = (byte)c;
            return 1;
        }

        if (c < 0x2000)
        {
            destination[0] = (byte)(0x80 | (c >> 7));
            destination[1] = (byte)(c & 0x7F);
            return 2;
        }

        destination[0] = (byte)(0xC0 | (c >> 14));
        destination[1] = (byte)((c >> 7) & 0x7F);
        destination[2] = (byte)(c & 0x7F);
        return 3;
    }

    public static bool TryDecode(ReadOnlySpan<byte> bytes, ref int position, out char c)
    {
        c = '\0';
        var lead = bytes[position];
        if (lead < 0x80)
        {
            c = (char)lead;
            position++;
            return true;
        }

        if (lead < 0xC0)
        {
            if (position + 1 >= bytes.Length || bytes[position + 1] >= 0x80)
            {
                return false;
            }

            var value = ((lead & 0x3F) << 7) | bytes[position + 1];
            if (value < 0x80)
            {
                return false;
            }

            c = (char)value;
            position += 2;
            return true;
        }

        if (lead > 0xC3 || position + 2 >= bytes.Length || bytes[position + 1] >= 0x80 || bytes[position + 2] >= 0x80)
        {
            return false;
        }

        var unit = ((lead & 0x03) << 14) | (bytes[position + 1] << 7) | bytes[position + 2];
        if (unit < 0x2000)
        {
            return false;
        }

        c = (char)unit;
        position += 3;
        return true;
    }

    public static WordIndex Build(IReadOnlyList<IReadOnlyList<string>> lists)
    {
        ArgumentNullException.ThrowIfNull(lists);
        if (lists.Count > MaxDictionaries)
        {
            throw new ArgumentException("Too many dictionaries.", nameof(lists));
        }

        var hitsByWord = new Dictionary<string, List<(ushort Dictionary, int Rank)>>(StringComparer.Ordinal);
        for (var d = 0; d < lists.Count; d++)
        {
            var words = lists[d];
            for (var r = 0; r < words.Count; r++)
            {
                var word = words[r];
                if (word.Length == 0)
                {
                    continue;
                }

                if (!hitsByWord.TryGetValue(word, out var hits))
                {
                    hits = new List<(ushort Dictionary, int Rank)>(1);
                    hitsByWord.Add(word, hits);
                }

                if (hits.Count > 0 && hits[^1].Dictionary == d)
                {
                    hits[^1] = ((ushort)d, r + 1);
                }
                else
                {
                    hits.Add(((ushort)d, r + 1));
                }
            }
        }

        string[] sorted = [.. hitsByWord.Keys];
        Array.Sort(sorted, StringComparer.Ordinal);
        var bytes = new List<byte>(sorted.Length * 8);
        var wordStart = new int[sorted.Length + 1];
        var hitStart = new int[sorted.Length + 1];
        var hitDictionary = new List<ushort>(sorted.Length);
        var hitRank = new List<int>(sorted.Length);
        Span<byte> encoded = stackalloc byte[3];
        for (var w = 0; w < sorted.Length; w++)
        {
            wordStart[w] = bytes.Count;
            hitStart[w] = hitRank.Count;
            foreach (var c in sorted[w])
            {
                bytes.AddRange(encoded[..Encode(c, encoded)]);
            }

            if (bytes.Count - wordStart[w] > MaxEncodedWordLength)
            {
                throw new ArgumentException("A dictionary word is too long.", nameof(lists));
            }

            foreach (var (dictionary, rank) in hitsByWord[sorted[w]])
            {
                hitDictionary.Add(dictionary);
                hitRank.Add(rank);
            }
        }

        wordStart[sorted.Length] = bytes.Count;
        hitStart[sorted.Length] = hitRank.Count;
        return new WordIndex([.. bytes], wordStart, hitStart, [.. hitDictionary], [.. hitRank]);
    }

    public ReadOnlySpan<byte> GetEncodedWord(int word) => _bytes.AsSpan(_wordStart[word], _wordStart[word + 1] - _wordStart[word]);

    public int GetHitStart(int word) => _hitStart[word];

    public int GetHitEnd(int word) => _hitStart[word + 1];

    public int GetHitDictionary(int hit) => _hitDictionary[hit];

    public int GetHitRank(int hit) => _hitRank[hit];

    public string GetWord(int word)
    {
        var encoded = GetEncodedWord(word);
        Span<char> chars = stackalloc char[encoded.Length];
        var length = 0;
        var position = 0;
        while (position < encoded.Length)
        {
            _ = TryDecode(encoded, ref position, out chars[length]);
            length++;
        }

        return new string(chars[..length]);
    }

    public bool EqualsWord(int word, ReadOnlySpan<char> text)
    {
        var encoded = GetEncodedWord(word);
        Span<byte> unit = stackalloc byte[3];
        var position = 0;
        foreach (var c in text)
        {
            var length = Encode(c, unit);
            if (position + length > encoded.Length || !encoded.Slice(position, length).SequenceEqual(unit[..length]))
            {
                return false;
            }

            position += length;
        }

        return position == encoded.Length;
    }

    public int Find(ReadOnlySpan<char> word)
    {
        var range = All;
        foreach (var c in word)
        {
            if (!Narrow(ref range, c))
            {
                return -1;
            }
        }

        return ExactWord(range);
    }

    public bool Narrow(ref WordRange range, char c)
    {
        Span<byte> encoded = stackalloc byte[3];
        var length = Encode(c, encoded);
        for (var k = 0; k < length && range.Lo < range.Hi; k++)
        {
            var depth = range.ByteDepth + k;
            int value = encoded[k];
            if (depth == 0 && range.Lo == 0 && range.Hi == Count)
            {
                range.Lo = _firstByteStart[value];
                range.Hi = _firstByteStart[value + 1];
            }
            else
            {
                var first = FindFirst(range.Lo, range.Hi, depth, value);
                range.Hi = FindFirst(first, range.Hi, depth, value + 1);
                range.Lo = first;
            }
        }

        range.ByteDepth += length;
        return range.Lo < range.Hi;
    }

    public int ExactWord(in WordRange range) =>
        range.Lo < range.Hi && _wordStart[range.Lo + 1] - _wordStart[range.Lo] == range.ByteDepth ? range.Lo : -1;

    private int FindFirst(int start, int end, int depth, int value)
    {
        var low = start;
        var high = end;
        while (low < high)
        {
            var middle = (low + high) >>> 1;
            var offset = _wordStart[middle] + depth;
            var current = offset < _wordStart[middle + 1] ? _bytes[offset] : -1;
            if (current < value)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }
}
