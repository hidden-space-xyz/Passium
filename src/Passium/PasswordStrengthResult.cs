using Passium.Breach;
using Passium.Feedback;

namespace Passium;

/// <summary>
/// Combined strength evaluation. The final estimate is the minimum of the zxcvbn and Markov estimates, so the
/// password is rated as weak as the most effective of the two modelled attackers finds it.
/// </summary>
public sealed class PasswordStrengthResult
{
    internal PasswordStrengthResult(
        PasswordScore score,
        double guesses,
        double guessesLog10,
        StrengthEstimator limitingEstimator,
        ZxcvbnEstimate zxcvbn,
        MarkovEstimate markov,
        BreachCheckResult breach,
        PasswordFeedback feedback,
        int length,
        int analyzedLength,
        bool isTruncated,
        bool alternateFormWasWeaker)
    {
        Score = score;
        GuessesLog10 = guessesLog10;
        Guesses = guesses;
        LimitingEstimator = limitingEstimator;
        Zxcvbn = zxcvbn;
        Markov = markov;
        Breach = breach;
        Feedback = feedback;
        Length = length;
        AnalyzedLength = analyzedLength;
        IsTruncated = isTruncated;
        AlternateFormWasWeaker = alternateFormWasWeaker;
        CrackTimes = new CrackTimeEstimates(Guesses);
    }

    /// <summary>
    /// Gets the final score. It is <see cref="PasswordScore.VeryWeak"/> whenever the password was found in a breach
    /// corpus, regardless of the model estimates.
    /// </summary>
    public PasswordScore Score { get; }

    /// <summary>Gets the combined guess estimate (minimum of both estimators), capped at <see cref="double.MaxValue"/>.</summary>
    public double Guesses { get; }

    /// <summary>Gets the base-10 logarithm of the combined guess estimate.</summary>
    public double GuessesLog10 { get; }

    /// <summary>Gets the estimator that determined the final score.</summary>
    public StrengthEstimator LimitingEstimator { get; }

    /// <summary>Gets the zxcvbn estimate.</summary>
    public ZxcvbnEstimate Zxcvbn { get; }

    /// <summary>Gets the Markov model estimate.</summary>
    public MarkovEstimate Markov { get; }

    /// <summary>Gets the breach check result (<see cref="BreachCheckStatus.NotChecked"/> for offline evaluations).</summary>
    public BreachCheckResult Breach { get; }

    /// <summary>Gets the guidance for the user. Empty when the score is above <see cref="PasswordScore.Fair"/>.</summary>
    public PasswordFeedback Feedback { get; }

    /// <summary>Gets the estimated time to crack under the zxcvbn attack scenarios.</summary>
    public CrackTimeEstimates CrackTimes { get; }

    /// <summary>Gets the length of the normalized password in Unicode code points.</summary>
    public int Length { get; }

    /// <summary>Gets the number of UTF-16 code units that were analysed.</summary>
    public int AnalyzedLength { get; }

    /// <summary>Gets a value indicating whether only a prefix of the password was analysed.</summary>
    public bool IsTruncated { get; }

    /// <summary>
    /// Gets a value indicating whether an alternative form of the password (NFC, NFKC or a keyboard-layout
    /// transliteration to QWERTY) was weaker than the configured normalized form and determined the result.
    /// </summary>
    public bool AlternateFormWasWeaker { get; }

    internal bool IsWholeDictionaryWord { get; init; }

    internal bool IsWholeContextWord { get; init; }

    internal int ShortestFormLength { get; init; }

    /// <summary>Returns the score and limiting estimator only, so that logging the result does not disclose guess estimates.</summary>
    /// <returns>The score and limiting estimator.</returns>
    public override string ToString() =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Score {(int)Score} ({Score}), limited by {LimitingEstimator}");

    internal static double FromLog10(double log10)
    {
        if (double.IsNaN(log10))
        {
            return 0;
        }

        double value = Math.Pow(10, log10);
        return double.IsPositiveInfinity(value) ? double.MaxValue : value;
    }
}
