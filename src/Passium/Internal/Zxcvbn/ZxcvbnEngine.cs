namespace Passium.Internal.Zxcvbn;

internal enum RecentYearPattern
{
    Legacy,
    Extended,
}

internal sealed record ZxcvbnAnalysis(
    double Guesses,
    double GuessesLog10,
    PasswordStrength Score,
    IReadOnlyList<ZxcvbnMatch> Sequence);

internal sealed partial class ZxcvbnEngine
{
    private readonly ZxcvbnData _data;
    private readonly RecentYearPattern _recentYearPattern;

    public ZxcvbnEngine(ZxcvbnData data, RecentYearPattern recentYearPattern)
    {
        ArgumentNullException.ThrowIfNull(data);
        _data = data;
        _recentYearPattern = recentYearPattern;
    }

    public ZxcvbnAnalysis Analyze(ReadOnlySpan<char> password, RankedTrie? userInputs, int referenceYear)
    {
        var context = new AnalysisContext(userInputs, referenceYear);
        List<ZxcvbnMatch> matches = Omnimatch(password, context);
        ScoredSequence scored = MostGuessableMatchSequence(password, matches, context, excludeAdditive: false);
        return new ZxcvbnAnalysis(scored.Guesses, ZxcvbnMath.Log10(scored.Guesses), ZxcvbnMath.GuessesToScore(scored.Guesses), scored.Sequence);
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
