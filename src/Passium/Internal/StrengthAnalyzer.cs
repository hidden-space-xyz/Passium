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

    public static PasswordStrengthResult Measure(ReadOnlySpan<char> wellFormed, ReadOnlySpan<string> userInputs, int referenceYear)
    {
        using SensitiveBuffer<char> canonical = PasswordText.Normalize(wellFormed, NormalizationForm.FormC);
        using UserInputForms canonicalInputs = UserInputForms.Normalize(userInputs, NormalizationForm.FormC);
        GuessEstimate weakest = Estimate(canonical.Span, canonicalInputs, referenceYear);

        using SensitiveBuffer<char>? compatibility = canonical.Span.IsNormalized(NormalizationForm.FormKC)
            ? null
            : PasswordText.Normalize(canonical.Span, NormalizationForm.FormKC);
        using UserInputForms? compatibilityInputs = canonicalInputs.IsNormalized(NormalizationForm.FormKC)
            ? null
            : canonicalInputs.Normalize(NormalizationForm.FormKC);
        ReadOnlySpan<char> compatible = compatibility is null ? canonical.Span : compatibility.Span;
        UserInputForms compatibleInputs = compatibilityInputs ?? canonicalInputs;
        if (compatibility is not null || compatibilityInputs is not null)
        {
            weakest = Weaker(weakest, Estimate(compatible, compatibleInputs, referenceYear));
        }

        using SensitiveBuffer<char>? folded = LatinFolding.Fold(compatible);
        using UserInputForms? foldedInputs = compatibleInputs.Fold();
        if (folded is not null || foldedInputs is not null)
        {
            weakest = Weaker(weakest, Estimate(folded is null ? compatible : folded.Span, foldedInputs ?? compatibleInputs, referenceYear));
        }

        if (KeyboardLayouts.ContainsMappableCharacters(canonical.Span) || canonicalInputs.ContainsMappableCharacters())
        {
            using var mapped = new SensitiveBuffer<char>(canonical.Length);
            KeyboardLayouts.MapToQwerty(canonical.Span, mapped.Span);
            using UserInputForms mappedInputs = canonicalInputs.MapToQwerty();
            weakest = Weaker(weakest, Estimate(mapped.Span, mappedInputs, referenceYear));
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

    private static GuessEstimate Estimate(ReadOnlySpan<char> text, UserInputForms userInputs, int referenceYear)
    {
        ReadOnlySpan<char> analyzed = text[..PasswordText.AnalysisLength(text, PasswordToolkit.MaxLength)];
        using UserInputIndex? index = userInputs.Count == 0 ? null : userInputs.CreateIndex();
        ZxcvbnAnalysis analysis = Engine.Value.Analyze(analyzed, referenceYear, index);
        return new GuessEstimate(analysis.Guesses, Math.Log2(analysis.Guesses));
    }
}
