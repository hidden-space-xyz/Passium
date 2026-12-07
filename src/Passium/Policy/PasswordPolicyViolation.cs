namespace Passium.Policy;

/// <summary>Reason why a password was rejected by a <see cref="PasswordPolicy"/>.</summary>
public enum PasswordPolicyViolation
{
    /// <summary>The password has fewer code points than <see cref="PasswordPolicy.MinimumLength"/>.</summary>
    TooShort = 0,

    /// <summary>The password has more code points than <see cref="PasswordPolicy.MaximumLength"/> or exceeds the input limit.</summary>
    TooLong = 1,

    /// <summary>The password is not well-formed UTF-16 or contains control characters.</summary>
    InvalidCharacters = 2,

    /// <summary>The whole password is a common password or dictionary word, or a trivial variant of one (blocklist).</summary>
    CommonPassword = 3,

    /// <summary>The whole password is a context-specific word (for example the user name or service name) or a trivial variant of one.</summary>
    ContextSpecificWord = 4,

    /// <summary>The password appears in a breach corpus.</summary>
    Breached = 5,

    /// <summary>The breach check could not be completed and failures are not allowed.</summary>
    BreachCheckUnavailable = 6,

    /// <summary>A breach check is required but was not performed.</summary>
    BreachCheckNotPerformed = 7,

    /// <summary>The combined score is below <see cref="PasswordPolicy.MinimumScore"/>.</summary>
    InsufficientStrength = 8,
}
