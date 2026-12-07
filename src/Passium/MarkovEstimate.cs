namespace Passium;

/// <summary>Result of the character-level Markov model estimator.</summary>
public sealed class MarkovEstimate
{
    internal MarkovEstimate(double bits, double guessesLog10)
    {
        Bits = bits;
        GuessesLog10 = guessesLog10;
        Guesses = PasswordStrengthResult.FromLog10(guessesLog10);
        Score = Internal.Zxcvbn.ZxcvbnMath.GuessesToScore(Guesses);
    }

    /// <summary>Gets the information content of the password under the model, in bits (-log2 of its probability).</summary>
    public double Bits { get; }

    /// <summary>Gets the estimated number of guesses, calibrated with Monte Carlo sampling from the model.</summary>
    public double Guesses { get; }

    /// <summary>Gets the base-10 logarithm of <see cref="Guesses"/>.</summary>
    public double GuessesLog10 { get; }

    /// <summary>Gets the score derived from <see cref="Guesses"/> using the zxcvbn thresholds.</summary>
    public PasswordScore Score { get; }
}
