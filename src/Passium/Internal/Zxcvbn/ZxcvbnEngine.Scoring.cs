namespace Passium.Internal.Zxcvbn;

internal sealed record ScoredSequence(double Guesses, IReadOnlyList<ZxcvbnMatch> Sequence);

internal sealed partial class ZxcvbnEngine
{
    private const double BruteforceCardinality = 10;
    private const double MinGuessesBeforeGrowingSequence = 10000;
    private const double MinSubmatchGuessesSingleChar = 10;
    private const double MinSubmatchGuessesMultiChar = 50;
    private const int MinYearSpace = 20;

    internal ScoredSequence MostGuessableMatchSequence(ReadOnlySpan<char> password, List<ZxcvbnMatch> matches, AnalysisContext context, bool excludeAdditive)
    {
        int n = password.Length;
        if (n == 0)
        {
            return new ScoredSequence(1, []);
        }

        var matchesByJ = new List<ZxcvbnMatch>[n];
        for (int k = 0; k < n; k++)
        {
            matchesByJ[k] = [];
        }

        foreach (ZxcvbnMatch match in matches)
        {
            matchesByJ[match.J].Add(match);
        }

        var optimal = new OptimalTable(n);
        for (int k = 0; k < n; k++)
        {
            foreach (ZxcvbnMatch match in matchesByJ[k])
            {
                if (match.I > 0)
                {
                    List<OptimalEntry> previous = optimal[match.I - 1];
                    for (int e = 0; e < previous.Count; e++)
                    {
                        Update(password, context, optimal, match, previous[e].L + 1, excludeAdditive);
                    }
                }
                else
                {
                    Update(password, context, optimal, match, 1, excludeAdditive);
                }
            }

            BruteforceUpdate(optimal, k, n, excludeAdditive);
        }

        List<ZxcvbnMatch> sequence = Unwind(optimal, n);
        double guesses = optimal.GetEntry(n - 1, sequence.Count).G;
        return new ScoredSequence(guesses, sequence);
    }

    private void Update(ReadOnlySpan<char> password, AnalysisContext context, OptimalTable optimal, ZxcvbnMatch match, int l, bool excludeAdditive)
    {
        int k = match.J;
        double pi = EstimateGuesses(match, password, context);
        if (l > 1)
        {
            pi *= optimal.GetEntry(match.I - 1, l - 1).Pi;
        }

        double g = ComputeG(l, pi, excludeAdditive);
        if (optimal.IsCompetitive(k, l, g))
        {
            optimal.Store(k, new OptimalEntry(l, g, pi, match));
        }
    }

    private static void BruteforceUpdate(OptimalTable optimal, int k, int n, bool excludeAdditive)
    {
        double whole = BruteforceGuessesWithMinimum(k + 1, n);
        double g = ComputeG(1, whole, excludeAdditive);
        if (optimal.IsCompetitive(k, 1, g))
        {
            optimal.Store(k, new OptimalEntry(1, g, whole, CreateBruteforce(0, k, whole)));
        }

        for (int i = 1; i <= k; i++)
        {
            double guesses = BruteforceGuessesWithMinimum(k - i + 1, n);
            List<OptimalEntry> previous = optimal[i - 1];
            for (int e = 0; e < previous.Count; e++)
            {
                OptimalEntry last = previous[e];
                if (last.Match.Pattern == ZxcvbnPattern.Bruteforce)
                {
                    continue;
                }

                int l = last.L + 1;
                double pi = guesses * last.Pi;
                double candidate = ComputeG(l, pi, excludeAdditive);
                if (optimal.IsCompetitive(k, l, candidate))
                {
                    optimal.Store(k, new OptimalEntry(l, candidate, pi, CreateBruteforce(i, k, guesses)));
                }
            }
        }
    }

    private static ZxcvbnMatch CreateBruteforce(int i, int j, double guesses)
    {
        var match = new ZxcvbnMatch(ZxcvbnPattern.Bruteforce, i, j);
        match.SetGuesses(guesses);
        return match;
    }

    private static double ComputeG(int l, double pi, bool excludeAdditive)
    {
        double g = ZxcvbnMath.Factorial(l) * pi;
        if (!excludeAdditive)
        {
            g += Math.Pow(MinGuessesBeforeGrowingSequence, l - 1);
        }

        return g;
    }

    private static List<ZxcvbnMatch> Unwind(OptimalTable optimal, int n)
    {
        var sequence = new List<ZxcvbnMatch>();
        int k = n - 1;
        int l = 0;
        double best = double.PositiveInfinity;
        foreach (OptimalEntry entry in optimal[k])
        {
            if (entry.G < best)
            {
                l = entry.L;
                best = entry.G;
            }
        }

        while (k >= 0)
        {
            ZxcvbnMatch match = optimal.GetEntry(k, l).Match;
            sequence.Add(match);
            k = match.I - 1;
            l--;
        }

        sequence.Reverse();
        return sequence;
    }

    private static double BruteforceGuessesWithMinimum(int length, int passwordLength)
    {
        double guesses = Math.Pow(BruteforceCardinality, length);
        if (double.IsPositiveInfinity(guesses))
        {
            guesses = double.MaxValue;
        }

        double minimum = length == 1 ? MinSubmatchGuessesSingleChar + 1 : MinSubmatchGuessesMultiChar + 1;
        guesses = Math.Max(guesses, minimum);
        if (length < passwordLength)
        {
            guesses = Math.Max(guesses, length == 1 ? MinSubmatchGuessesSingleChar : MinSubmatchGuessesMultiChar);
        }

        return guesses;
    }

    private double EstimateGuesses(ZxcvbnMatch match, ReadOnlySpan<char> password, AnalysisContext context)
    {
        if (match.HasGuesses)
        {
            return match.Guesses;
        }

        double minGuesses = 1;
        int length = match.Length;
        if (length < password.Length)
        {
            minGuesses = length == 1 ? MinSubmatchGuessesSingleChar : MinSubmatchGuessesMultiChar;
        }

        ReadOnlySpan<char> token = password.Slice(match.I, length);
        double guesses = match.Pattern switch
        {
            ZxcvbnPattern.Bruteforce => BruteforceGuessesWithMinimum(length, int.MaxValue),
            ZxcvbnPattern.Dictionary => DictionaryGuesses(match, token),
            ZxcvbnPattern.Spatial => SpatialGuesses(match),
            ZxcvbnPattern.Repeat => match.BaseGuesses * match.RepeatCount,
            ZxcvbnPattern.Sequence => SequenceGuesses(match, token),
            ZxcvbnPattern.Regex => Math.Max(Math.Abs(match.Year - context.ReferenceYear), MinYearSpace),
            ZxcvbnPattern.Date => DateGuesses(match, context.ReferenceYear),
            _ => throw new InvalidOperationException("Unknown match pattern."),
        };

        match.SetGuesses(Math.Max(guesses, minGuesses));
        return match.Guesses;
    }

    private static double DictionaryGuesses(ZxcvbnMatch match, ReadOnlySpan<char> token)
    {
        match.BaseGuesses = match.Rank;
        match.UppercaseVariations = UppercaseVariations(token);
        match.L33tVariations = L33tVariations(match, token);
        double reversedVariations = match.Reversed ? 2 : 1;
        return match.BaseGuesses * match.UppercaseVariations * match.L33tVariations * reversedVariations;
    }

    internal static bool IsStartUpper(ReadOnlySpan<char> word) =>
        word.Length >= 2 && char.IsAsciiLetterUpper(word[0]) && !ContainsAsciiUpper(word[1..]);

    internal static bool IsEndUpper(ReadOnlySpan<char> word) =>
        word.Length >= 2 && char.IsAsciiLetterUpper(word[^1]) && !ContainsAsciiUpper(word[..^1]);

    internal static bool IsAllUpper(ReadOnlySpan<char> word) => word.Length >= 1 && !ContainsAsciiLower(word);

    internal static bool IsAllLower(ReadOnlySpan<char> word) => word.Length >= 1 && !ContainsAsciiUpper(word);

    internal static bool ContainsAsciiUpper(ReadOnlySpan<char> word) => word.ContainsAnyInRange('A', 'Z');

    internal static bool ContainsAsciiLower(ReadOnlySpan<char> word) => word.ContainsAnyInRange('a', 'z');

    private static double UppercaseVariations(ReadOnlySpan<char> word)
    {
        if (IsAllLower(word) || !ChangesWhenLowercased(word))
        {
            return 1;
        }

        if (IsStartUpper(word) || IsEndUpper(word) || IsAllUpper(word))
        {
            return 2;
        }

        int upper = 0;
        int lower = 0;
        foreach (char c in word)
        {
            if (char.IsAsciiLetterUpper(c))
            {
                upper++;
            }
            else if (char.IsAsciiLetterLower(c))
            {
                lower++;
            }
        }

        double variations = 0;
        for (int i = 1; i <= Math.Min(upper, lower); i++)
        {
            variations += ZxcvbnMath.NCk(upper + lower, i);
        }

        return variations;
    }

    internal static bool ChangesWhenLowercased(ReadOnlySpan<char> word)
    {
        foreach (char c in word)
        {
            if (char.ToLowerInvariant(c) != c)
            {
                return true;
            }
        }

        return false;
    }

    private static double L33tVariations(ZxcvbnMatch match, ReadOnlySpan<char> token)
    {
        if (!match.L33t)
        {
            return 1;
        }

        double variations = 1;
        foreach (L33tSubstitution pair in match.Substitutions)
        {
            int substituted = 0;
            int unsubstituted = 0;
            foreach (char c in token)
            {
                char lower = char.ToLowerInvariant(c);
                if (lower == pair.Substituted)
                {
                    substituted++;
                }
                else if (lower == pair.Letter)
                {
                    unsubstituted++;
                }
            }

            if (substituted == 0 || unsubstituted == 0)
            {
                variations *= 2;
            }
            else
            {
                int p = Math.Min(unsubstituted, substituted);
                double possibilities = 0;
                for (int i = 1; i <= p; i++)
                {
                    possibilities += ZxcvbnMath.NCk(unsubstituted + substituted, i);
                }

                variations *= possibilities;
            }
        }

        return variations;
    }

    private double SpatialGuesses(ZxcvbnMatch match)
    {
        bool keyboard = _data.Graphs[match.GraphIndex].IsKeyboard;
        double s = keyboard ? _data.KeyboardStartingPositions : _data.KeypadStartingPositions;
        double d = keyboard ? _data.KeyboardAverageDegree : _data.KeypadAverageDegree;
        double guesses = 0;
        int length = match.Length;
        int t = match.Turns;
        for (int i = 2; i <= length; i++)
        {
            int possibleTurns = Math.Min(t, i - 1);
            for (int j = 1; j <= possibleTurns; j++)
            {
                guesses += ZxcvbnMath.NCk(i - 1, j - 1) * s * Math.Pow(d, j);
            }
        }

        if (match.ShiftedCount > 0)
        {
            int shifted = match.ShiftedCount;
            int unshifted = length - shifted;
            if (unshifted == 0)
            {
                guesses *= 2;
            }
            else
            {
                double shiftedVariations = 0;
                for (int i = 1; i <= Math.Min(shifted, unshifted); i++)
                {
                    shiftedVariations += ZxcvbnMath.NCk(shifted + unshifted, i);
                }

                guesses *= shiftedVariations;
            }
        }

        return guesses;
    }

    private static double SequenceGuesses(ZxcvbnMatch match, ReadOnlySpan<char> token)
    {
        char first = token[0];
        double baseGuesses;
        if (first is 'a' or 'A' or 'z' or 'Z' or '0' or '1' or '9')
        {
            baseGuesses = 4;
        }
        else if (char.IsAsciiDigit(first))
        {
            baseGuesses = 10;
        }
        else
        {
            baseGuesses = 26;
        }

        if (!match.Ascending)
        {
            baseGuesses *= 2;
        }

        return baseGuesses * token.Length;
    }

    private static double DateGuesses(ZxcvbnMatch match, int referenceYear)
    {
        double yearSpace = Math.Max(Math.Abs(match.Year - referenceYear), MinYearSpace);
        double guesses = yearSpace * 365;
        if (match.Separator != '\0')
        {
            guesses *= 4;
        }

        return guesses;
    }

    private readonly record struct OptimalEntry(int L, double G, double Pi, ZxcvbnMatch Match);

    private sealed class OptimalTable
    {
        private readonly List<OptimalEntry>[] _entries;

        public OptimalTable(int n)
        {
            _entries = new List<OptimalEntry>[n];
            for (int k = 0; k < n; k++)
            {
                _entries[k] = new List<OptimalEntry>(4);
            }
        }

        public List<OptimalEntry> this[int k] => _entries[k];

        public OptimalEntry GetEntry(int k, int l)
        {
            foreach (OptimalEntry entry in _entries[k])
            {
                if (entry.L == l)
                {
                    return entry;
                }
            }

            throw new InvalidOperationException("zxcvbn optimal sequence table is inconsistent.");
        }

        public bool IsCompetitive(int k, int l, double g)
        {
            foreach (OptimalEntry entry in _entries[k])
            {
                if (entry.L > l)
                {
                    continue;
                }

                if (entry.G <= g)
                {
                    return false;
                }
            }

            return true;
        }

        public void Store(int k, OptimalEntry entry)
        {
            List<OptimalEntry> list = _entries[k];
            for (int e = 0; e < list.Count; e++)
            {
                if (list[e].L == entry.L)
                {
                    list[e] = entry;
                    return;
                }

                if (list[e].L > entry.L)
                {
                    list.Insert(e, entry);
                    return;
                }
            }

            list.Add(entry);
        }
    }
}
