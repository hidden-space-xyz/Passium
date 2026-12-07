using Passium.Feedback;

namespace Passium;

/// <summary>Result of the zxcvbn 4.4.2 pattern-matching estimator.</summary>
public sealed class ZxcvbnEstimate
{
    internal ZxcvbnEstimate(double guesses, double guessesLog10, PasswordScore score, IReadOnlyList<PatternMatch> sequence, PasswordFeedback feedback)
    {
        Guesses = guesses;
        GuessesLog10 = guessesLog10;
        Score = score;
        Sequence = sequence;
        Feedback = feedback;
    }

    /// <summary>Gets the estimated number of guesses.</summary>
    public double Guesses { get; }

    /// <summary>Gets the base-10 logarithm of <see cref="Guesses"/>.</summary>
    public double GuessesLog10 { get; }

    /// <summary>Gets the zxcvbn score.</summary>
    public PasswordScore Score { get; }

    /// <summary>Gets the minimum-guess pattern sequence, subject to <see cref="PassiumOptions.MatchDetails"/>.</summary>
    public IReadOnlyList<PatternMatch> Sequence { get; }

    /// <summary>Gets the feedback exactly as zxcvbn 4.4.2 would produce it.</summary>
    public PasswordFeedback Feedback { get; }
}
