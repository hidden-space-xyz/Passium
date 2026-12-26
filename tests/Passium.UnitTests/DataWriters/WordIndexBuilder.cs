using Passium.Internal.Zxcvbn;

namespace Passium.UnitTests.DataWriters;

/// <summary>
/// Builds a <see cref="WordIndex"/> from ranked word lists, one per dictionary, as
/// <c>scripts/parity/build-data.mjs</c> does.
/// </summary>
internal static class WordIndexBuilder
{
    public static WordIndex Build(IReadOnlyList<IReadOnlyList<string>> lists)
    {
        var hitsByWord = new SortedDictionary<string, SortedDictionary<ushort, int>>(StringComparer.Ordinal);
        for (var d = 0; d < lists.Count; d++)
        {
            for (var r = 0; r < lists[d].Count; r++)
            {
                var word = lists[d][r];
                if (word.Length == 0)
                {
                    continue;
                }

                if (!hitsByWord.TryGetValue(word, out var hits))
                {
                    hits = [];
                    hitsByWord.Add(word, hits);
                }

                hits[(ushort)d] = r + 1;
            }
        }

        var bytes = new List<byte>();
        var wordStart = new List<int>();
        var hitStart = new List<int>();
        var hitDictionary = new List<ushort>();
        var hitRank = new List<int>();
        Span<byte> encoded = stackalloc byte[3];
        foreach (var (word, hits) in hitsByWord)
        {
            wordStart.Add(bytes.Count);
            hitStart.Add(hitRank.Count);
            foreach (var c in word)
            {
                bytes.AddRange(encoded[..WordIndex.Encode(c, encoded)]);
            }

            hitDictionary.AddRange(hits.Keys);
            hitRank.AddRange(hits.Values);
        }

        wordStart.Add(bytes.Count);
        hitStart.Add(hitRank.Count);
        return new WordIndex([.. bytes], [.. wordStart], [.. hitStart], [.. hitDictionary], [.. hitRank]);
    }
}
