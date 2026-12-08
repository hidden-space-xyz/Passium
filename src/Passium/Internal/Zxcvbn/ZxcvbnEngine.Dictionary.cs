namespace Passium.Internal.Zxcvbn;

internal sealed partial class ZxcvbnEngine
{
    internal const int L33tNarrowBudget = 100_000;

    private const char Backslash = (char)0x5C;

    private static readonly (char Letter, string[] Substitutions)[] L33tTable =
    [
        ('a', ["4", "@"]),
        ('b', ["8"]),
        ('c', ["(", "{", "[", "<"]),
        ('d', ["6", "|)"]),
        ('e', ["3"]),
        ('f', ["#"]),
        ('g', ["6", "9", "&"]),
        ('h', ["#", "|-|"]),
        ('i', ["1", "!", "|"]),
        ('k', ["<", "|<"]),
        ('l', ["!", "1", "|", "7"]),
        ('m', ["^^", "nn", "2n", $"/{Backslash}{Backslash}/{Backslash}{Backslash}"]),
        ('n', ["//"]),
        ('o', ["0", "()"]),
        ('q', ["9"]),
        ('u', ["|_|"]),
        ('s', ["$", "5"]),
        ('t', ["+", "7"]),
        ('v', ["<", ">", "/"]),
        ('w', ["^/", "uu", "vv", "2u", "2v", $"{Backslash}{Backslash}/{Backslash}{Backslash}/"]),
        ('x', ["%", "><"]),
        ('z', ["2"]),
    ];

    private static readonly Dictionary<char, L33tEntry[]> L33tByFirstCharacter = BuildL33tSubstitutions();

    internal static IReadOnlyList<(char Letter, string[] Substitutions)> L33tSubstitutionTable => L33tTable;

    private void DictionaryMatch(ReadOnlySpan<char> lower, AnalysisContext context, List<ZxcvbnMatch> output) =>
        CollectDictionaryMatches(lower, context, reversed: false, output);

    private void ReverseDictionaryMatch(ReadOnlySpan<char> lower, AnalysisContext context, List<ZxcvbnMatch> output)
    {
        int n = lower.Length;
        using var buffer = new SensitiveBuffer<char>(n);
        Span<char> reversed = buffer.Span;
        int write = 0;
        int read = n;
        while (read > 0)
        {
            int length = read >= 2 && char.IsLowSurrogate(lower[read - 1]) && char.IsHighSurrogate(lower[read - 2]) ? 2 : 1;
            read -= length;
            lower.Slice(read, length).CopyTo(reversed[write..]);
            write += length;
        }

        CollectDictionaryMatches(reversed, context, reversed: true, output);
    }

    private void CollectDictionaryMatches(ReadOnlySpan<char> lower, AnalysisContext context, bool reversed, List<ZxcvbnMatch> output)
    {
        WordIndex words = _data.Words;
        WordIndex? userInputs = context.UserInputs?.Words;
        int n = lower.Length;
        for (int i = 0; i < n; i++)
        {
            WordRange range = words.All;
            WordRange userRange = userInputs?.All ?? default;
            for (int j = i; j < n; j++)
            {
                if (!range.IsEmpty)
                {
                    _ = words.Narrow(ref range, lower[j]);
                }

                if (!userRange.IsEmpty)
                {
                    _ = userInputs!.Narrow(ref userRange, lower[j]);
                }

                if (range.IsEmpty && userRange.IsEmpty)
                {
                    break;
                }

                int word = words.ExactWord(range);
                int userWord = userInputs?.ExactWord(userRange) ?? -1;
                if (word >= 0 || userWord >= 0)
                {
                    AddDictionaryHits(word, userWord, context, reversed ? n - 1 - j : i, reversed ? n - 1 - i : j, reversed, null, output);
                }
            }
        }
    }

    private void AddDictionaryHits(
        int word,
        int userWord,
        AnalysisContext context,
        int i,
        int j,
        bool reversed,
        IReadOnlyList<L33tSubstitution>? substitutions,
        List<ZxcvbnMatch> output)
    {
        if (word >= 0)
        {
            WordIndex words = _data.Words;
            int end = words.GetHitEnd(word);
            for (int hit = words.GetHitStart(word); hit < end; hit++)
            {
                AddHit(words.GetHitDictionary(hit), words.GetHitRank(hit));
            }
        }

        if (userWord >= 0)
        {
            WordIndex userInputs = context.UserInputs!.Words;
            AddHit(_data.UserInputsDictionary, userInputs.GetHitRank(userInputs.GetHitStart(userWord)));
        }

        void AddHit(int dictionary, int rank) =>
            output.Add(new ZxcvbnMatch(ZxcvbnPattern.Dictionary, i, j)
            {
                Word = word,
                UserInputWord = userWord,
                DictionaryIndex = dictionary,
                Rank = rank,
                Reversed = reversed,
                L33t = substitutions is not null,
                Substitutions = substitutions ?? [],
            });
    }

    private static int Identity(int word, int userWord) => word >= 0 ? word : -(userWord + 2);

    private void L33tMatch(ReadOnlySpan<char> password, ReadOnlySpan<char> lower, AnalysisContext context, List<ZxcvbnMatch> output)
    {
        var walk = new L33tWalk(this, password, lower, context, output);
        walk.Run();
    }

    private void WordSequenceMatch(ReadOnlySpan<char> password, List<ZxcvbnMatch> matches)
    {
        var candidates = new List<(ZxcvbnMatch Match, int Order)>();
        for (int k = 0; k < matches.Count; k++)
        {
            ZxcvbnMatch match = matches[k];
            if (match.Pattern == ZxcvbnPattern.Dictionary && _data.IsWordSequence(match.DictionaryIndex))
            {
                candidates.Add((match, k));
            }
        }

        if (candidates.Count == 0)
        {
            return;
        }

        candidates.Sort(static (a, b) =>
        {
            int c = a.Match.I.CompareTo(b.Match.I);
            if (c == 0)
            {
                c = a.Match.J.CompareTo(b.Match.J);
            }

            if (c == 0)
            {
                c = a.Match.Reversed.CompareTo(b.Match.Reversed);
            }

            if (c == 0)
            {
                c = a.Match.L33t.CompareTo(b.Match.L33t);
            }

            if (c == 0)
            {
                c = a.Match.Rank.CompareTo(b.Match.Rank);
            }

            return c != 0 ? c : a.Order.CompareTo(b.Order);
        });

        var words = new List<ZxcvbnMatch>();
        foreach ((ZxcvbnMatch match, _) in candidates)
        {
            if (words.Count == 0 || match.I > words[^1].J)
            {
                words.Add(match);
            }
        }

        var sequences = new List<ZxcvbnMatch>();
        for (int start = 0; start < words.Count; start++)
        {
            int last = start;
            for (int next = start + 1; next < words.Count; next++)
            {
                ReadOnlySpan<char> gap = password[(words[last].J + 1)..words[next].I];
                if (!IsSeparatorRun(gap) && !JsText.IsSingleUppercase(gap))
                {
                    break;
                }

                if (last > start && gap.Length > 1)
                {
                    sequences.Add(CreateWordSequence(words, start, last));
                }

                last = next;
            }

            if (last > start)
            {
                sequences.Add(CreateWordSequence(words, start, last));
            }
        }

        matches.AddRange(sequences);
    }

    private static bool IsSeparatorRun(ReadOnlySpan<char> text)
    {
        foreach (char c in text)
        {
            if (!IsWordSequenceSeparator(c))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsWordSequenceSeparator(char c) => c is ' ' or '-' or '_' or '.';

    private static ZxcvbnMatch CreateWordSequence(List<ZxcvbnMatch> words, int start, int last)
    {
        int count = last - start + 1;
        var components = new ZxcvbnMatch[count];
        var gaps = new WordSequenceGap[count - 1];
        bool ascending = true;
        var counts = new Dictionary<int, int>();
        int mostCommon = words[start].DictionaryIndex;
        int maxCount = 0;
        for (int k = 0; k < count; k++)
        {
            ZxcvbnMatch word = words[start + k];
            components[k] = word;
            if (k > 0)
            {
                ZxcvbnMatch previous = words[start + k - 1];
                gaps[k - 1] = new WordSequenceGap(previous.J + 1, word.I - previous.J - 1);
                ascending &= word.Rank >= previous.Rank;
            }

            int seen = counts.GetValueOrDefault(word.DictionaryIndex) + 1;
            counts[word.DictionaryIndex] = seen;
            if (seen > maxCount)
            {
                maxCount = seen;
                mostCommon = word.DictionaryIndex;
            }
        }

        return new ZxcvbnMatch(ZxcvbnPattern.WordSequence, words[start].I, words[last].J)
        {
            Components = components,
            Gaps = gaps,
            Ascending = ascending,
            DictionaryIndex = mostCommon,
        };
    }

    private static Dictionary<char, L33tEntry[]> BuildL33tSubstitutions()
    {
        var order = new List<string>();
        var letters = new Dictionary<string, List<char>>(StringComparer.Ordinal);
        foreach ((char letter, string[] substitutions) in L33tTable)
        {
            foreach (string substitution in substitutions)
            {
                if (!letters.TryGetValue(substitution, out List<char>? list))
                {
                    list = [];
                    letters.Add(substitution, list);
                    order.Add(substitution);
                }

                if (!list.Contains(letter))
                {
                    list.Add(letter);
                }
            }
        }

        var grouped = new Dictionary<char, List<L33tEntry>>();
        foreach (string substitution in order)
        {
            if (!grouped.TryGetValue(substitution[0], out List<L33tEntry>? entries))
            {
                entries = [];
                grouped.Add(substitution[0], entries);
            }

            entries.Add(new L33tEntry(substitution, [.. letters[substitution]]));
        }

        var result = new Dictionary<char, L33tEntry[]>(grouped.Count);
        foreach ((char first, List<L33tEntry> entries) in grouped)
        {
            result.Add(first, [.. entries.OrderByDescending(e => e.Substitution.Length)]);
        }

        return result;
    }

    private sealed record L33tEntry(string Substitution, char[] Letters);

    private ref struct L33tWalk
    {
        private readonly ZxcvbnEngine _engine;
        private readonly AnalysisContext _context;
        private readonly WordIndex _words;
        private readonly WordIndex? _userInputs;
        private readonly ReadOnlySpan<char> _password;
        private readonly ReadOnlySpan<char> _lower;
        private readonly List<ZxcvbnMatch> _output;
        private readonly List<L33tEntry>[] _substitutionsAt;
        private readonly WordRange[] _ranges;
        private readonly WordRange[] _userRanges;
        private readonly List<(int Position, char Letter, string Substitution)> _changes;
        private readonly HashSet<(int I, int J, int Identity)> _seenWords;
        private readonly int _lastSubstitution;
        private long _narrowCount;
        private long _narrowLimit;
        private long _largestShare;
        private int _start;
        private bool _stopped;

        public L33tWalk(
            ZxcvbnEngine engine,
            ReadOnlySpan<char> password,
            ReadOnlySpan<char> lower,
            AnalysisContext context,
            List<ZxcvbnMatch> output)
        {
            _engine = engine;
            _context = context;
            _words = engine._data.Words;
            _userInputs = context.UserInputs?.Words;
            _password = password;
            _lower = lower;
            _output = output;
            _substitutionsAt = new List<L33tEntry>[password.Length];
            _ranges = new WordRange[password.Length + 2];
            _userRanges = new WordRange[password.Length + 2];
            _changes = [];
            _seenWords = [];
            _lastSubstitution = -1;
            for (int position = 0; position < password.Length; position++)
            {
                _substitutionsAt[position] = SubstitutionsAt(password, lower, position);
                if (_substitutionsAt[position].Count > 0)
                {
                    _lastSubstitution = position;
                }
            }
        }

        public void Run()
        {
            List<int> stopped = WalkEveryStart();
            while (stopped.Count > 0 && _narrowCount < L33tNarrowBudget)
            {
                _largestShare *= 2;
                var stillStopped = new List<int>();
                foreach (int start in stopped)
                {
                    WalkStart(start, _largestShare, stillStopped);
                }

                stopped = stillStopped;
            }
        }

        private static List<L33tEntry> SubstitutionsAt(ReadOnlySpan<char> password, ReadOnlySpan<char> lower, int position)
        {
            var matching = new List<L33tEntry>();
            char lowerCharacter = lower[position];
            char character = password[position];
            if (L33tByFirstCharacter.TryGetValue(lowerCharacter, out L33tEntry[]? lowerEntries))
            {
                foreach (L33tEntry entry in lowerEntries)
                {
                    string substitution = entry.Substitution;
                    if (lower[position..].StartsWith(substitution, StringComparison.Ordinal)
                        || password[position..].StartsWith(substitution, StringComparison.Ordinal))
                    {
                        matching.Add(entry);
                    }
                }
            }

            if (character != lowerCharacter && L33tByFirstCharacter.TryGetValue(character, out L33tEntry[]? entries))
            {
                foreach (L33tEntry entry in entries)
                {
                    string substitution = entry.Substitution;
                    if (password[position..].StartsWith(substitution, StringComparison.Ordinal))
                    {
                        matching.Add(entry);
                    }
                }
            }

            return matching;
        }

        private List<int> WalkEveryStart()
        {
            var stopped = new List<int>();
            for (int start = 0; start <= _lastSubstitution; start++)
            {
                long startsLeft = _lastSubstitution - start + 1;
                long budgetLeft = Math.Max(0, L33tNarrowBudget - _narrowCount);
                long share = (budgetLeft + startsLeft - 1) / startsLeft;
                _largestShare = Math.Max(_largestShare, share);
                WalkStart(start, share, stopped);
            }

            return stopped;
        }

        private void WalkStart(int start, long share, List<int> stopped)
        {
            _start = start;
            _ranges[0] = _words.All;
            _userRanges[0] = _userInputs?.All ?? default;
            _narrowLimit = Math.Min(_narrowCount + share, L33tNarrowBudget);
            _stopped = false;
            Walk(start, 0);
            if (_stopped)
            {
                stopped.Add(start);
            }
        }

        private bool HasBudget()
        {
            if (_narrowCount >= _narrowLimit)
            {
                _stopped = true;
                return false;
            }

            return true;
        }

        private bool Narrow(int depth, char c)
        {
            _ranges[depth + 1] = _ranges[depth];
            _userRanges[depth + 1] = _userRanges[depth];
            if (!_ranges[depth + 1].IsEmpty)
            {
                _narrowCount++;
                _ = _words.Narrow(ref _ranges[depth + 1], c);
            }

            if (!_userRanges[depth + 1].IsEmpty)
            {
                _narrowCount++;
                _ = _userInputs!.Narrow(ref _userRanges[depth + 1], c);
            }

            return !_ranges[depth + 1].IsEmpty || !_userRanges[depth + 1].IsEmpty;
        }

        private void Walk(int position, int depth)
        {
            if (depth > 0 && _changes.Count > 0)
            {
                Emit(position, depth);
            }

            if (position == _password.Length || (_changes.Count == 0 && position > _lastSubstitution))
            {
                return;
            }

            foreach (L33tEntry entry in _substitutionsAt[position])
            {
                foreach (char letter in entry.Letters)
                {
                    WalkSubstitution(position, depth, letter, entry.Substitution);
                }
            }

            if (HasBudget() && Narrow(depth, _lower[position]))
            {
                Walk(position + 1, depth + 1);
            }
        }

        private void WalkSubstitution(int position, int depth, char letter, string substitution)
        {
            if (HasBudget() && Narrow(depth, letter))
            {
                _changes.Add((position, letter, substitution));
                Walk(position + substitution.Length, depth + 1);
                _changes.RemoveAt(_changes.Count - 1);
            }
        }

        private void Emit(int position, int depth)
        {
            int word = _words.ExactWord(_ranges[depth]);
            int userWord = _userInputs?.ExactWord(_userRanges[depth]) ?? -1;
            if (word < 0 && userWord < 0)
            {
                return;
            }

            int i = _start;
            int j = position - 1;
            if (!_seenWords.Add((i, j, Identity(word, userWord))))
            {
                return;
            }

            ReadOnlySpan<char> token = _password[i..(j + 1)];
            bool sameAsToken = word >= 0 ? _words.EqualsWord(word, _lower[i..(j + 1)]) : _userInputs!.EqualsWord(userWord, _lower[i..(j + 1)]);
            if (sameAsToken || JsText.CountCodePoints(token) <= 1)
            {
                return;
            }

            var substitutions = new List<L33tSubstitution>();
            foreach ((_, char letter, string substitution) in _changes)
            {
                var candidate = new L33tSubstitution(letter, substitution);
                if (!substitutions.Contains(candidate))
                {
                    substitutions.Add(candidate);
                }
            }

            _engine.AddDictionaryHits(word, userWord, _context, i, j, reversed: false, substitutions, _output);
        }
    }
}
