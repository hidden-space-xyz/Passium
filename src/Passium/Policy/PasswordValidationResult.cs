namespace Passium.Policy;

/// <summary>Outcome of validating a password against a <see cref="PasswordPolicy"/>.</summary>
public sealed class PasswordValidationResult
{
    internal PasswordValidationResult(IReadOnlyList<PasswordPolicyViolation> violations, PasswordStrengthResult? strength)
    {
        Violations = violations;
        Strength = strength;
    }

    /// <summary>Gets a value indicating whether the password satisfies the policy.</summary>
    public bool IsValid => Violations.Count == 0;

    /// <summary>Gets every rule the password breaks, so all reasons can be reported to the user.</summary>
    public IReadOnlyList<PasswordPolicyViolation> Violations { get; }

    /// <summary>
    /// Gets the strength evaluation, or <see langword="null"/> when the input was rejected before analysis
    /// (too long for <see cref="PassiumOptions.MaxInputLength"/> or not well-formed UTF-16).
    /// </summary>
    public PasswordStrengthResult? Strength { get; }
}
