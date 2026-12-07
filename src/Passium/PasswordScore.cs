namespace Passium;

/// <summary>
/// Strength score on the zxcvbn scale, derived from the estimated number of guesses an attacker needs.
/// </summary>
public enum PasswordScore
{
    /// <summary>Too guessable: risky password (fewer than about 10^3 guesses).</summary>
    VeryWeak = 0,

    /// <summary>Very guessable: protection from throttled online attacks only (fewer than about 10^6 guesses).</summary>
    Weak = 1,

    /// <summary>Somewhat guessable: protection from unthrottled online attacks (fewer than about 10^8 guesses).</summary>
    Fair = 2,

    /// <summary>Safely unguessable: moderate protection from offline slow-hash attacks (fewer than about 10^10 guesses).</summary>
    Strong = 3,

    /// <summary>Very unguessable: strong protection from offline slow-hash attacks (at least about 10^10 guesses).</summary>
    VeryStrong = 4,
}
