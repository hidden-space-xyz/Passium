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

    public ZxcvbnAnalysis Analyze(ReadOnlySpan<char> password, int referenceYear, UserInputIndex? userInputs = null)
    {
        var context = new AnalysisContext(referenceYear, userInputs);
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
            DictionaryMatch(lower.Span, context, matches);
            L33tMatch(password, lower.Span, context, matches);
            ReverseDictionaryMatch(lower.Span, context, matches);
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
        public AnalysisContext(int referenceYear, UserInputIndex? userInputs = null)
        {
            ReferenceYear = referenceYear;
            UserInputs = userInputs;
        }

        public int ReferenceYear { get; }

        public UserInputIndex? UserInputs { get; }
    }
}
