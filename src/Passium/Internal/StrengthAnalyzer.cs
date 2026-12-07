using System.Text;
using Passium.Internal.Text;
using Passium.Internal.Zxcvbn;

namespace Passium.Internal;

internal readonly record struct GuessEstimate(double Guesses, double Log2Guesses);

internal static class StrengthAnalyzer
{
    private static readonly Lazy<ZxcvbnEngine> Engine = new(
        static () => new ZxcvbnEngine(ZxcvbnData.Shared),
        LazyThreadSafetyMode.ExecutionAndPublication);

    public static PasswordStrengthResult Measure(ReadOnlySpan<char> wellFormed, int referenceYear)
    {
        using SensitiveBuffer<char> canonical = PasswordText.Normalize(wellFormed, NormalizationForm.FormC);
        GuessEstimate weakest = Estimate(canonical.Span, referenceYear);

        using SensitiveBuffer<char>? compatibility = canonical.Span.IsNormalized(NormalizationForm.FormKC)
            ? null
            : PasswordText.Normalize(canonical.Span, NormalizationForm.FormKC);
        if (compatibility is not null)
        {
            weakest = Weaker(weakest, Estimate(compatibility.Span, referenceYear));
        }

        using SensitiveBuffer<char>? folded = LatinFolding.Fold(compatibility is null ? canonical.Span : compatibility.Span);
        if (folded is not null)
        {
            weakest = Weaker(weakest, Estimate(folded.Span, referenceYear));
        }

        if (KeyboardLayouts.ContainsMappableCharacters(canonical.Span))
        {
            using var mapped = new SensitiveBuffer<char>(canonical.Length);
            KeyboardLayouts.MapToQwerty(canonical.Span, mapped.Span);
            weakest = Weaker(weakest, Estimate(mapped.Span, referenceYear));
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

    private static GuessEstimate Estimate(ReadOnlySpan<char> text, int referenceYear)
    {
        ReadOnlySpan<char> analyzed = text[..PasswordText.AnalysisLength(text, PasswordToolkit.MaxLength)];
        ZxcvbnAnalysis analysis = Engine.Value.Analyze(analyzed, referenceYear);
        return new GuessEstimate(analysis.Guesses, Math.Log2(analysis.Guesses));
    }
}
