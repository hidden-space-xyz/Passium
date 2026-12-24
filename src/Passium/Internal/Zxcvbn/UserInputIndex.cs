using System.Security.Cryptography;

namespace Passium.Internal.Zxcvbn;

internal sealed class UserInputIndex : IDisposable
{
    private readonly byte[] _bytes;
    private bool _disposed;

    private UserInputIndex(WordIndex words, byte[] bytes)
    {
        Words = words;
        _bytes = bytes;
    }

    public WordIndex Words { get; }

    public static UserInputIndex Create(ReadOnlySpan<char> inputs, ReadOnlySpan<int> lengths)
    {
        using var lower = new SensitiveBuffer<char>(inputs.Length);
        using var scratch = new SensitiveBuffer<byte>(inputs.Length * 3);
        var entries = new List<(int Start, int Length, int Rank)>(lengths.Length);
        Span<byte> unit = stackalloc byte[3];
        var read = 0;
        var written = 0;
        for (var k = 0; k < lengths.Length; k++)
        {
            var input = inputs.Slice(read, lengths[k]);
            var lowered = lower.Span.Slice(read, input.Length);
            JsText.ToLowerSameLength(input, lowered);
            read += input.Length;
            if (lowered.IsEmpty)
            {
                continue;
            }

            var start = written;
            foreach (var c in lowered)
            {
                var length = WordIndex.Encode(c, unit);
                unit[..length].CopyTo(scratch.Span[written..]);
                written += length;
            }

            unit.Clear();
            entries.Add((start, written - start, k + 1));
        }

        entries.Sort((a, b) =>
        {
            var c = scratch.Span.Slice(a.Start, a.Length).SequenceCompareTo(scratch.Span.Slice(b.Start, b.Length));
            return c != 0 ? c : a.Rank.CompareTo(b.Rank);
        });

        var unique = new List<(int Start, int Length, int Rank)>(entries.Count);
        foreach (var (start, length, rank) in entries)
        {
            if (unique.Count > 0 && scratch.Span.Slice(unique[^1].Start, unique[^1].Length).SequenceEqual(scratch.Span.Slice(start, length)))
            {
                unique[^1] = (start, length, rank);
            }
            else
            {
                unique.Add((start, length, rank));
            }
        }

        var total = 0;
        foreach (var (_, length, _) in unique)
        {
            total += length;
        }

        var bytes = GC.AllocateArray<byte>(Math.Max(total, 1), pinned: true);
        var wordStart = new int[unique.Count + 1];
        var hitStart = new int[unique.Count + 1];
        var hitRank = new int[unique.Count];
        var offset = 0;
        for (var w = 0; w < unique.Count; w++)
        {
            wordStart[w] = offset;
            hitStart[w] = w;
            hitRank[w] = unique[w].Rank;
            scratch.Span.Slice(unique[w].Start, unique[w].Length).CopyTo(bytes.AsSpan(offset));
            offset += unique[w].Length;
        }

        wordStart[unique.Count] = offset;
        hitStart[unique.Count] = unique.Count;
        var words = new WordIndex(bytes, wordStart, hitStart, new ushort[unique.Count], hitRank);
        return new UserInputIndex(words, bytes);
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            CryptographicOperations.ZeroMemory(_bytes);
            _disposed = true;
        }
    }
}
