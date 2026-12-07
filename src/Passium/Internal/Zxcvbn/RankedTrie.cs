namespace Passium.Internal.Zxcvbn;

internal readonly record struct TrieEntry(int DictionaryIndex, int Rank);

internal sealed class RankedTrie
{
    public const int NotFound = -1;

    private const int AsciiFanout = 128;

    private readonly int[] _childStart;
    private readonly char[] _nodeChar;
    private readonly int[] _entryStart;
    private readonly TrieEntry[] _entries;
    private readonly int[] _rootAscii;

    private RankedTrie(int[] childStart, char[] nodeChar, int[] entryStart, TrieEntry[] entries, int maxWordLength)
    {
        _childStart = childStart;
        _nodeChar = nodeChar;
        _entryStart = entryStart;
        _entries = entries;
        MaxWordLength = maxWordLength;
        _rootAscii = new int[AsciiFanout];
        Array.Fill(_rootAscii, NotFound);
        for (int child = childStart[0]; child < childStart[1]; child++)
        {
            if (nodeChar[child] < AsciiFanout)
            {
                _rootAscii[nodeChar[child]] = child;
            }
        }
    }

    public int MaxWordLength { get; }

    public bool IsEmpty => _entries.Length == 0;

    public int FindChild(int node, char c)
    {
        if (node == 0 && c < AsciiFanout)
        {
            return _rootAscii[c];
        }

        int lo = _childStart[node];
        int hi = _childStart[node + 1] - 1;
        while (lo <= hi)
        {
            int mid = (lo + hi) >>> 1;
            char value = _nodeChar[mid];
            if (value == c)
            {
                return mid;
            }

            if (value < c)
            {
                lo = mid + 1;
            }
            else
            {
                hi = mid - 1;
            }
        }

        return NotFound;
    }

    public ReadOnlySpan<TrieEntry> GetEntries(int node) =>
        _entries.AsSpan(_entryStart[node], _entryStart[node + 1] - _entryStart[node]);

    public bool TryGetFirstEntry(ReadOnlySpan<char> lowercaseWord, out TrieEntry entry)
    {
        int node = 0;
        foreach (char c in lowercaseWord)
        {
            node = FindChild(node, c);
            if (node == NotFound)
            {
                entry = default;
                return false;
            }
        }

        ReadOnlySpan<TrieEntry> entries = GetEntries(node);
        if (lowercaseWord.IsEmpty || entries.IsEmpty)
        {
            entry = default;
            return false;
        }

        entry = entries[0];
        return true;
    }

    public static RankedTrie Build(IReadOnlyList<IReadOnlyList<string>> dictionaries, int firstDictionaryIndex)
    {
        ArgumentNullException.ThrowIfNull(dictionaries);
        var entriesByWord = new Dictionary<string, List<TrieEntry>>(StringComparer.Ordinal);
        for (int d = 0; d < dictionaries.Count; d++)
        {
            var ranks = new Dictionary<string, int>(StringComparer.Ordinal);
            IReadOnlyList<string> words = dictionaries[d];
            for (int w = 0; w < words.Count; w++)
            {
                string word = words[w];
                if (word.Length > 0)
                {
                    ranks[word] = w + 1;
                }
            }

            foreach (KeyValuePair<string, int> pair in ranks)
            {
                if (!entriesByWord.TryGetValue(pair.Key, out List<TrieEntry>? list))
                {
                    list = new List<TrieEntry>(1);
                    entriesByWord.Add(pair.Key, list);
                }

                list.Add(new TrieEntry(firstDictionaryIndex + d, pair.Value));
            }
        }

        string[] sorted = [.. entriesByWord.Keys];
        Array.Sort(sorted, StringComparer.Ordinal);

        var childStart = new List<int>(sorted.Length * 3);
        var nodeChar = new List<char>(sorted.Length * 3) { '\0' };
        var entryStart = new List<int>(sorted.Length * 3);
        var entries = new List<TrieEntry>(sorted.Length);
        var queue = new Queue<(int Lo, int Hi, int Depth)>();
        queue.Enqueue((0, sorted.Length, 0));
        int maxWordLength = 0;

        while (queue.Count > 0)
        {
            (int lo, int hi, int depth) = queue.Dequeue();
            childStart.Add(nodeChar.Count);
            entryStart.Add(entries.Count);

            int k = lo;
            if (k < hi && sorted[k].Length == depth)
            {
                if (depth > 0)
                {
                    entries.AddRange(entriesByWord[sorted[k]]);
                    maxWordLength = Math.Max(maxWordLength, depth);
                }

                k++;
            }

            while (k < hi)
            {
                char c = sorted[k][depth];
                int groupStart = k;
                while (k < hi && sorted[k][depth] == c)
                {
                    k++;
                }

                nodeChar.Add(c);
                queue.Enqueue((groupStart, k, depth + 1));
            }
        }

        childStart.Add(nodeChar.Count);
        entryStart.Add(entries.Count);

        return new RankedTrie([.. childStart], [.. nodeChar], [.. entryStart], [.. entries], maxWordLength);
    }
}
