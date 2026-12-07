namespace Passium.Policy;

/// <summary>
/// Password acceptance rules aligned with NIST SP 800-63B-4 section 3.1.1.2 and OWASP ASVS 5.0 section 6.2.
/// Composition rules (required character classes) are intentionally not supported because both standards forbid them.
/// </summary>
public sealed class PasswordPolicy
{
    /// <summary>The smallest minimum length NIST SP 800-63B-4 allows (multi-factor use only).</summary>
    public const int AbsoluteMinimumLength = 8;

    /// <summary>The smallest maximum length that must be permitted (NIST SP 800-63B-4, OWASP ASVS 6.2.9).</summary>
    public const int MinimumPermittedMaximumLength = 64;

    /// <summary>
    /// Gets the minimum length in Unicode code points. Defaults to 15, the NIST SP 800-63B-4 requirement for passwords
    /// used as a single authentication factor. Must be at least 8.
    /// </summary>
    public int MinimumLength { get; init; } = 15;

    /// <summary>Gets the maximum length in Unicode code points. Defaults to 128. Must be at least 64.</summary>
    public int MaximumLength { get; init; } = 128;

    /// <summary>Gets the minimum combined score. Defaults to <see cref="PasswordScore.VeryStrong"/>.</summary>
    public PasswordScore MinimumScore { get; init; } = PasswordScore.VeryStrong;

    /// <summary>
    /// Gets a value indicating whether a breach check must have been performed. When <see langword="true"/>,
    /// synchronous validation or an evaluator without an <see cref="Breach.IBreachedPasswordChecker"/> always fails with
    /// <see cref="PasswordPolicyViolation.BreachCheckNotPerformed"/>. Defaults to <see langword="false"/>.
    /// </summary>
    public bool RequireBreachCheck { get; init; }

    /// <summary>
    /// Gets a value indicating whether a password is accepted when the breach check could not be completed.
    /// Defaults to <see langword="false"/> (fail closed).
    /// </summary>
    public bool AllowBreachCheckFailure { get; init; }

    /// <summary>
    /// Gets a value indicating whether passwords containing control characters (U+0000-U+001F, U+007F-U+009F) are
    /// rejected. They are frequently mishandled by downstream systems. Defaults to <see langword="true"/>.
    /// </summary>
    public bool RejectControlCharacters { get; init; } = true;

    /// <summary>Gets the default high-assurance policy: 15 to 128 code points and a minimum score of 4.</summary>
    public static PasswordPolicy Default { get; } = new();

    /// <summary>Gets a policy for passwords used as the only authentication factor (NIST SP 800-63B-4): minimum 15, score 3.</summary>
    public static PasswordPolicy NistSingleFactor { get; } = new() { MinimumLength = 15, MinimumScore = PasswordScore.Strong };

    /// <summary>Gets a policy for passwords used only together with another factor (NIST SP 800-63B-4): minimum 8, score 3.</summary>
    public static PasswordPolicy NistMultiFactor { get; } = new() { MinimumLength = 8, MinimumScore = PasswordScore.Strong };

    internal void Validate(int maxInputLength, string paramName)
    {
        if (MinimumLength < AbsoluteMinimumLength)
        {
            throw new ArgumentOutOfRangeException(paramName, MinimumLength, $"MinimumLength: NIST SP 800-63B-4 requires at least {AbsoluteMinimumLength} characters.");
        }

        if (MaximumLength < MinimumPermittedMaximumLength || MaximumLength < MinimumLength)
        {
            throw new ArgumentOutOfRangeException(paramName, MaximumLength, $"MaximumLength: Passwords of at least {MinimumPermittedMaximumLength} characters must be permitted.");
        }

        if (MaximumLength > maxInputLength)
        {
            throw new ArgumentOutOfRangeException(paramName, MaximumLength, $"MaximumLength: Must not exceed {nameof(PassiumOptions)}.{nameof(PassiumOptions.MaxInputLength)}.");
        }

        if (!Enum.IsDefined(MinimumScore))
        {
            throw new ArgumentOutOfRangeException(paramName, "MinimumScore has an undefined value.");
        }
    }
}
