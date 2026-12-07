namespace Passium;

/// <summary>
/// Result of <see cref="PasswordToolkit.MeasureStrength(ReadOnlySpan{char}, AnalysisMethod)"/>. The default value
/// is <see cref="PasswordStrength.VeryWeak"/> with 0 bits, so an uninitialized result never reads as strong.
/// </summary>
public readonly record struct PasswordStrengthResult
{
    internal PasswordStrengthResult(PasswordStrength strength, double entropyBits)
    {
        Strength = strength;
        EntropyBits = entropyBits;
    }

    /// <summary>Gets the strength grade.</summary>
    public PasswordStrength Strength { get; }

    /// <summary>
    /// Gets the estimated entropy in bits: the base-2 logarithm of the number of guesses the selected estimator
    /// expects an attacker to need. It is derived from the password, so do not log it.
    /// </summary>
    public double EntropyBits { get; }

    /// <summary>Returns the strength grade only, so that logging the result does not disclose the entropy estimate.</summary>
    /// <returns>The strength grade.</returns>
    public override string ToString() => Strength.ToString();
}
