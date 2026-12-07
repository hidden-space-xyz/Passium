namespace Passium.Internal.Zxcvbn;

internal enum RecentYearPattern
{
    Legacy,
    Extended,
}

internal sealed partial class ZxcvbnEngine
{
    public const string UserInputsDictionaryName = "user_inputs";

    private readonly ZxcvbnData _data;
    private readonly RankedTrie? _customTrie;
    private readonly string[] _dictionaryNames;
    private readonly RecentYearPattern _recentYearPattern;

    public ZxcvbnEngine(ZxcvbnData data, IReadOnlyList<RankedWordList> customDictionaries, RecentYearPattern recentYearPattern)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(customDictionaries);
        _data = data;
        _recentYearPattern = recentYearPattern;

        var names = new List<string>(data.DictionaryNames);
        if (customDictionaries.Count > 0)
        {
            var lists = new IReadOnlyList<string>[customDictionaries.Count];
            for (int d = 0; d < customDictionaries.Count; d++)
            {
                names.Add(customDictionaries[d].Name);
                lists[d] = customDictionaries[d].Words;
            }

            _customTrie = RankedTrie.Build(lists, data.DictionaryNames.Count);
        }

        names.Add(UserInputsDictionaryName);
        _dictionaryNames = [.. names];
        UserInputsDictionaryIndex = _dictionaryNames.Length - 1;
    }

    public int UserInputsDictionaryIndex { get; }

    public ZxcvbnData Data => _data;

    public string GetDictionaryName(int dictionaryIndex) => _dictionaryNames[dictionaryIndex];

    public RankedTrie? BuildUserInputs(IReadOnlyList<string> lowercaseInputs)
    {
        ArgumentNullException.ThrowIfNull(lowercaseInputs);
        if (lowercaseInputs.Count == 0)
        {
            return null;
        }

        RankedTrie trie = RankedTrie.Build([lowercaseInputs], UserInputsDictionaryIndex);
        return trie.IsEmpty ? null : trie;
    }

    public ZxcvbnAnalysis Analyze(ReadOnlySpan<char> password, RankedTrie? userInputs, int referenceYear)
    {
        var context = new AnalysisContext(userInputs, referenceYear);
        List<ZxcvbnMatch> matches = Omnimatch(password, context);
        ScoredSequence scored = MostGuessableMatchSequence(password, matches, context, excludeAdditive: false);
        PasswordScore score = ZxcvbnMath.GuessesToScore(scored.Guesses);
        ZxcvbnFeedbackResult feedback = ZxcvbnFeedback.GetFeedback(this, password, score, scored.Sequence);

        bool wholeDictionary = false;
        bool wholeUserInput = false;
        foreach (ZxcvbnMatch match in matches)
        {
            if (match.Pattern == ZxcvbnPattern.Dictionary && match.I == 0 && match.J == password.Length - 1)
            {
                if (match.DictionaryIndex == UserInputsDictionaryIndex)
                {
                    wholeUserInput = true;
                }
                else
                {
                    wholeDictionary = true;
                }
            }
        }

        return new ZxcvbnAnalysis(scored.Guesses, ZxcvbnMath.Log10(scored.Guesses), score, scored.Sequence, feedback, wholeDictionary, wholeUserInput);
    }

    internal List<ZxcvbnMatch> Omnimatch(ReadOnlySpan<char> password, AnalysisContext context)
    {
        var matches = new List<ZxcvbnMatch>();
        int n = password.Length;
        using (var scratch = new SensitiveBuffer<char>(2 * n))
        {
            Span<char> lower = scratch.FullSpan[..n];
            Span<char> work = scratch.FullSpan.Slice(n, n);
            for (int k = 0; k < n; k++)
            {
                lower[k] = char.ToLowerInvariant(password[k]);
            }

            DictionaryMatch(lower, context.UserInputs, matches);
            ReverseDictionaryMatch(lower, work, context.UserInputs, matches);
            L33tMatch(password, work, context.UserInputs, matches);
        }

        SpatialMatch(password, matches);
        RepeatMatch(password, context, matches);
        SequenceMatch(password, matches);
        RegexMatch(password, matches);
        DateMatch(password, context.ReferenceYear, matches);
        SortStable(matches);
        return matches;
    }

    private static void SortStable(List<ZxcvbnMatch> matches)
    {
        for (int k = 0; k < matches.Count; k++)
        {
            matches[k].Order = k;
        }

        matches.Sort(static (a, b) =>
        {
            int c = a.I.CompareTo(b.I);
            if (c != 0)
            {
                return c;
            }

            c = a.J.CompareTo(b.J);
            return c != 0 ? c : a.Order.CompareTo(b.Order);
        });
    }

    internal sealed class AnalysisContext
    {
        public AnalysisContext(RankedTrie? userInputs, int referenceYear)
        {
            UserInputs = userInputs;
            ReferenceYear = referenceYear;
        }

        public RankedTrie? UserInputs { get; }

        public int ReferenceYear { get; }
    }
}
