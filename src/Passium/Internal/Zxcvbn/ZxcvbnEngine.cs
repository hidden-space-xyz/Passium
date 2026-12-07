namespace Passium.Internal.Zxcvbn;

internal sealed record ZxcvbnAnalysis(
    double Guesses,
    double GuessesLog10,
    PasswordStrength Score,
    IReadOnlyList<ZxcvbnMatch> Sequence);

internal sealed partial class ZxcvbnEngine
{
    private readonly ZxcvbnData _data;

    public ZxcvbnEngine(ZxcvbnData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        _data = data;
    }

    public ZxcvbnAnalysis Analyze(ReadOnlySpan<char> password, int referenceYear)
    {
        var context = new AnalysisContext(referenceYear);
        List<ZxcvbnMatch> matches = Omnimatch(password, context);
        ScoredSequence scored = MostGuessableMatchSequence(password, matches, context, excludeAdditive: false);
        return new ZxcvbnAnalysis(scored.Guesses, ZxcvbnMath.Log10(scored.Guesses), ZxcvbnMath.GuessesToScore(scored.Guesses), scored.Sequence);
    }

    internal List<ZxcvbnMatch> Omnimatch(ReadOnlySpan<char> password, AnalysisContext context)
    {
        var matches = new List<ZxcvbnMatch>();
        using (var lower = new SensitiveBuffer<char>(password.Length))
        {
            JsText.ToLowerSameLength(password, lower.Span);
            DateMatch(password, context.ReferenceYear, matches);
            DictionaryMatch(lower.Span, matches);
            L33tMatch(password, lower.Span, matches);
            ReverseDictionaryMatch(lower.Span, matches);
        }

        RegexMatch(password, matches);
        RepeatMatch(password, context, matches);
        SequenceMatch(password, matches);
        SpatialMatch(password, matches);
        SeparatorMatch(password, matches);
        WordSequenceMatch(password, matches);
        return matches;
    }

    internal sealed class AnalysisContext
    {
        public AnalysisContext(int referenceYear)
        {
            ReferenceYear = referenceYear;
        }

        public int ReferenceYear { get; }
    }
}
