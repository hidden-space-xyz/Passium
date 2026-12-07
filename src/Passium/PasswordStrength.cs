namespace Passium;

/// <summary>
/// Password strength grade on the zxcvbn scale, derived from the estimated number of guesses an attacker needs.
/// </summary>
public enum PasswordStrength
{
    /// <summary>Too guessable: risky password (fewer than about 10^3 guesses, under 10 bits).</summary>
    VeryWeak = 0,

    /// <summary>Very guessable: protection from throttled online attacks only (fewer than about 10^6 guesses, under 20 bits).</summary>
    Weak = 1,

    /// <summary>Somewhat guessable: protection from unthrottled online attacks (fewer than about 10^8 guesses, under 26.6 bits).</summary>
    Fair = 2,

    /// <summary>Safely unguessable: moderate protection from offline slow-hash attacks (fewer than about 10^10 guesses, under 33.2 bits).</summary>
    Strong = 3,

    /// <summary>Very unguessable: strong protection from offline slow-hash attacks (at least about 10^10 guesses).</summary>
    VeryStrong = 4,
}
