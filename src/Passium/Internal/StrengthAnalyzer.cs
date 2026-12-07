using System.Text;
using Passium.Internal.Markov;
using Passium.Internal.Text;
using Passium.Internal.Zxcvbn;

namespace Passium.Internal;

internal readonly record struct GuessEstimate(double Guesses, double Log2Guesses);

internal static class StrengthAnalyzer
{
    private static readonly Lazy<ZxcvbnEngine> Engine = new(
        static () => new ZxcvbnEngine(ZxcvbnData.Shared, RecentYearPattern.Extended),
        LazyThreadSafetyMode.ExecutionAndPublication);

    public static PasswordStrengthResult Measure(ReadOnlySpan<char> wellFormed, AnalysisMethod method, int referenceYear)
    {
        using SensitiveBuffer<char> canonical = PasswordText.Normalize(wellFormed, NormalizationForm.FormC);
        GuessEstimate weakest = Estimate(canonical.Span, method, referenceYear);

        using SensitiveBuffer<char>? compatibility = canonical.Span.IsNormalized(NormalizationForm.FormKC)
            ? null
            : PasswordText.Normalize(canonical.Span, NormalizationForm.FormKC);
        if (compatibility is not null)
        {
            weakest = Weaker(weakest, Estimate(compatibility.Span, method, referenceYear));
        }

        using SensitiveBuffer<char>? folded = LatinFolding.Fold(compatibility is null ? canonical.Span : compatibility.Span);
        if (folded is not null)
        {
            weakest = Weaker(weakest, Estimate(folded.Span, method, referenceYear));
        }

        if (KeyboardLayouts.ContainsMappableCharacters(canonical.Span))
        {
            using var mapped = new SensitiveBuffer<char>(canonical.Length);
            KeyboardLayouts.MapToQwerty(canonical.Span, mapped.Span);
            weakest = Weaker(weakest, Estimate(mapped.Span, method, referenceYear));
        }

        return ToResult(weakest);
    }

    internal static GuessEstimate Weaker(GuessEstimate current, GuessEstimate candidate) =>
        double.IsNaN(candidate.Log2Guesses) || candidate.Log2Guesses < current.Log2Guesses ? candidate : current;

    internal static PasswordStrengthResult ToResult(GuessEstimate estimate)
    {
        if (double.IsNaN(estimate.Log2Guesses))
        {
            return default;
        }

        return new PasswordStrengthResult(
            ZxcvbnMath.GuessesToScore(estimate.Guesses),
            estimate.Log2Guesses > 0 ? estimate.Log2Guesses : 0);
    }

    internal static double FromLog2(double log2)
    {
        if (double.IsNaN(log2))
        {
            return 0;
        }

        double value = double.Exp2(log2);
        return double.IsPositiveInfinity(value) ? double.MaxValue : value;
    }

    private static GuessEstimate Estimate(ReadOnlySpan<char> text, AnalysisMethod method, int referenceYear) => method switch
    {
        AnalysisMethod.Zxcvbn => EstimateZxcvbn(text, referenceYear),
        AnalysisMethod.Markov => EstimateMarkov(text),
        _ => Weaker(EstimateZxcvbn(text, referenceYear), EstimateMarkov(text)),
    };

    private static GuessEstimate EstimateZxcvbn(ReadOnlySpan<char> text, int referenceYear)
    {
        ReadOnlySpan<char> analyzed = text[..PasswordText.AnalysisLength(text, PasswordToolkit.MaxLength)];
        ZxcvbnAnalysis analysis = Engine.Value.Analyze(analyzed, null, referenceYear);
        return new GuessEstimate(analysis.Guesses, Math.Log2(analysis.Guesses));
    }

    private static GuessEstimate EstimateMarkov(ReadOnlySpan<char> text)
    {
        ReadOnlySpan<char> analyzed = text[..PasswordText.AnalysisLength(text, PasswordToolkit.MaxLength)];
        MarkovModel model = MarkovModel.Shared;
        double log2 = model.EstimateGuessesLog2(model.ComputeBits(analyzed));
        return new GuessEstimate(FromLog2(log2), log2);
    }
}
