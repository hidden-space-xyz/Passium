namespace Passium.Internal.Zxcvbn;

internal readonly record struct DictionaryHit(int I, int J, int DictionaryIndex, int Rank);

internal sealed partial class ZxcvbnEngine
{
    private const int L33tPairCount = 23;

    private static readonly (char Letter, char[] Substitutions)[] L33tTable =
    [
        ('a', ['4', '@']),
        ('b', ['8']),
        ('c', ['(', '{', '[', '<']),
        ('e', ['3']),
        ('g', ['6', '9']),
        ('i', ['1', '!', '|']),
        ('l', ['1', '|', '7']),
        ('o', ['0']),
        ('s', ['$', '5']),
        ('t', ['+', '7']),
        ('x', ['%']),
        ('z', ['2']),
    ];

    private void DictionaryMatch(ReadOnlySpan<char> lower, RankedTrie? userInputs, List<ZxcvbnMatch> output)
    {
        var hits = new List<DictionaryHit>();
        CollectDictionaryHits(lower, userInputs, hits);
        foreach (DictionaryHit hit in hits)
        {
            output.Add(new ZxcvbnMatch(ZxcvbnPattern.Dictionary, hit.I, hit.J)
            {
                DictionaryIndex = hit.DictionaryIndex,
                Rank = hit.Rank,
            });
        }
    }

    private void CollectDictionaryHits(ReadOnlySpan<char> lower, RankedTrie? userInputs, List<DictionaryHit> hits)
    {
        for (int i = 0; i < lower.Length; i++)
        {
            WalkTrie(_data.Trie, lower, i, hits);
            if (_customTrie is not null)
            {
                WalkTrie(_customTrie, lower, i, hits);
            }

            if (userInputs is not null)
            {
                WalkTrie(userInputs, lower, i, hits);
            }
        }
    }

    private static void WalkTrie(RankedTrie trie, ReadOnlySpan<char> lower, int i, List<DictionaryHit> hits)
    {
        int node = 0;
        for (int j = i; j < lower.Length; j++)
        {
            node = trie.FindChild(node, lower[j]);
            if (node == RankedTrie.NotFound)
            {
                return;
            }

            foreach (TrieEntry entry in trie.GetEntries(node))
            {
                hits.Add(new DictionaryHit(i, j, entry.DictionaryIndex, entry.Rank));
            }
        }
    }

    private void ReverseDictionaryMatch(ReadOnlySpan<char> lower, Span<char> work, RankedTrie? userInputs, List<ZxcvbnMatch> output)
    {
        int n = lower.Length;
        for (int k = 0; k < n; k++)
        {
            work[k] = lower[n - 1 - k];
        }

        int start = output.Count;
        DictionaryMatch(work[..n], userInputs, output);
        for (int k = start; k < output.Count; k++)
        {
            ZxcvbnMatch match = output[k];
            int i = n - 1 - match.J;
            int j = n - 1 - match.I;
            match.I = i;
            match.J = j;
            match.Reversed = true;
        }
    }

    private void L33tMatch(ReadOnlySpan<char> password, Span<char> work, RankedTrie? userInputs, List<ZxcvbnMatch> output)
    {
        List<(char Letter, char[] Substitutions)> subtable = RelevantL33tSubtable(password);
        if (subtable.Count == 0)
        {
            return;
        }

        List<L33tSubstitution[]> substitutions = EnumerateL33tSubstitutions(subtable);
        var hits = new List<DictionaryHit>();
        var emitted = new HashSet<(int I, int J, int DictionaryIndex, uint Substitutions)>();
        int n = password.Length;
        Span<uint> pairBits = stackalloc uint[L33tPairCount];
        foreach (L33tSubstitution[] sub in substitutions)
        {
            if (sub.Length == 0)
            {
                break;
            }

            for (int p = 0; p < sub.Length; p++)
            {
                pairBits[p] = 1u << L33tPairIndex(sub[p]);
            }

            for (int k = 0; k < n; k++)
            {
                char c = password[k];
                char mapped = c;
                bool substituted = false;
                foreach (L33tSubstitution pair in sub)
                {
                    if (pair.Substituted == c)
                    {
                        mapped = pair.Letter;
                        substituted = true;
                        break;
                    }
                }

                work[k] = substituted ? mapped : char.ToLowerInvariant(c);
            }

            hits.Clear();
            CollectDictionaryHits(work[..n], userInputs, hits);
            foreach (DictionaryHit hit in hits)
            {
                if (hit.J == hit.I)
                {
                    continue;
                }

                ReadOnlySpan<char> token = password[hit.I..(hit.J + 1)];
                uint mask = 0;
                int usedCount = 0;
                for (int p = 0; p < sub.Length; p++)
                {
                    if (token.Contains(sub[p].Substituted))
                    {
                        mask |= pairBits[p];
                        usedCount++;
                    }
                }

                if (mask == 0 || !emitted.Add((hit.I, hit.J, hit.DictionaryIndex, mask)))
                {
                    continue;
                }

                var used = new L33tSubstitution[usedCount];
                int u = 0;
                for (int p = 0; p < sub.Length; p++)
                {
                    if ((mask & pairBits[p]) != 0)
                    {
                        used[u++] = sub[p];
                    }
                }

                output.Add(new ZxcvbnMatch(ZxcvbnPattern.Dictionary, hit.I, hit.J)
                {
                    DictionaryIndex = hit.DictionaryIndex,
                    Rank = hit.Rank,
                    L33t = true,
                    Substitutions = used,
                });
            }
        }
    }

    private static int L33tPairIndex(L33tSubstitution pair)
    {
        int index = 0;
        foreach ((char letter, char[] l33tChars) in L33tTable)
        {
            foreach (char l33tChar in l33tChars)
            {
                if (letter == pair.Letter && l33tChar == pair.Substituted)
                {
                    return index;
                }

                index++;
            }
        }

        throw new InvalidOperationException("Unknown l33t substitution.");
    }

    private static List<(char Letter, char[] Substitutions)> RelevantL33tSubtable(ReadOnlySpan<char> password)
    {
        var subtable = new List<(char Letter, char[] Substitutions)>();
        foreach ((char letter, char[] subs) in L33tTable)
        {
            var relevant = new List<char>(subs.Length);
            foreach (char sub in subs)
            {
                if (password.Contains(sub))
                {
                    relevant.Add(sub);
                }
            }

            if (relevant.Count > 0)
            {
                subtable.Add((letter, [.. relevant]));
            }
        }

        return subtable;
    }

    private static List<L33tSubstitution[]> EnumerateL33tSubstitutions(List<(char Letter, char[] Substitutions)> subtable)
    {
        var subs = new List<List<L33tSubstitution>> { new() };
        foreach ((char letter, char[] l33tChars) in subtable)
        {
            var next = new List<List<L33tSubstitution>>();
            foreach (char l33tChar in l33tChars)
            {
                foreach (List<L33tSubstitution> sub in subs)
                {
                    int duplicate = sub.FindIndex(pair => pair.Substituted == l33tChar);
                    if (duplicate == -1)
                    {
                        var extension = new List<L33tSubstitution>(sub.Count + 1);
                        extension.AddRange(sub);
                        extension.Add(new L33tSubstitution(l33tChar, letter));
                        next.Add(extension);
                    }
                    else
                    {
                        var alternative = new List<L33tSubstitution>(sub);
                        alternative.RemoveAt(duplicate);
                        alternative.Add(new L33tSubstitution(l33tChar, letter));
                        next.Add(sub);
                        next.Add(alternative);
                    }
                }
            }

            subs = Deduplicate(next);
        }

        var result = new List<L33tSubstitution[]>(subs.Count);
        foreach (List<L33tSubstitution> sub in subs)
        {
            result.Add(ToJavaScriptPropertyOrder(sub));
        }

        return result;
    }

    private static List<List<L33tSubstitution>> Deduplicate(List<List<L33tSubstitution>> subs)
    {
        var seen = new HashSet<ulong>();
        var deduplicated = new List<List<L33tSubstitution>>(subs.Count);
        foreach (List<L33tSubstitution> sub in subs)
        {
            ulong key = 0;
            for (int k = 0; k < sub.Count; k++)
            {
                key |= (ulong)(L33tPairIndex(sub[k]) + 1) << (5 * k);
            }

            if (seen.Add(key))
            {
                deduplicated.Add(sub);
            }
        }

        return deduplicated;
    }

    private static L33tSubstitution[] ToJavaScriptPropertyOrder(List<L33tSubstitution> sub)
    {
        var ordered = new List<L33tSubstitution>(sub.Count);
        for (char digit = '0'; digit <= '9'; digit++)
        {
            foreach (L33tSubstitution pair in sub)
            {
                if (pair.Substituted == digit)
                {
                    ordered.Add(pair);
                }
            }
        }

        foreach (L33tSubstitution pair in sub)
        {
            if (!char.IsAsciiDigit(pair.Substituted))
            {
                ordered.Add(pair);
            }
        }

        return [.. ordered];
    }
}
