using Passium.Internal;
using Passium.Internal.Text;

namespace Passium;

/// <summary>
/// Measures password strength, checks passwords against the Have I Been Pwned breach corpus and generates random
/// passwords. Every member is thread-safe.
/// </summary>
/// <remarks>
/// Passwords are taken as <see cref="ReadOnlySpan{T}"/>, so a <see cref="string"/>, a <c>char[]</c> that you clear
/// after use or <see cref="SecurePassword.AsSpan"/> can be passed without another copy. Internal copies of the
/// password (normalized forms, UTF-8 bytes, hashes) live in pinned buffers that are zeroed after use. Passwords never
/// appear in exceptions, results or <see cref="object.ToString()"/> output, and nothing is logged.
/// </remarks>
public static class PasswordToolkit
{
    /// <summary>
    /// Maximum length of a password that can be measured, checked or generated, in UTF-16 code units
    /// (<see cref="string.Length"/>).
    /// </summary>
    public const int MaxLength = 256;

    /// <summary>
    /// Maximum number of user inputs <see cref="MeasureStrength(ReadOnlySpan{char}, ReadOnlySpan{string})"/> accepts, each at
    /// most <see cref="MaxLength"/> characters. It bounds the work of one measurement.
    /// </summary>
    public const int MaxUserInputs = 16;

    /// <summary>Minimum length of a generated password: the shortest password NIST SP 800-63B-4 permits.</summary>
    public const int MinGeneratedLength = 8;

    /// <summary>
    /// Measures the strength of a password offline with the zxcvbn-ts 4.3.0 estimator and every language package:
    /// dictionary words and names of 23 languages, keyboard walks, repeats, sequences, dates, separators, word sequences
    /// and l33t. Context-specific words, such as the
    /// user's name, username or email address and the name of the service, can be passed as user inputs: a password
    /// built from them is rated as easy to guess. The password and the user inputs are normalized to NFC, and their NFKC
    /// form, that form without Latin diacritics and the QWERTY transliteration of Cyrillic and Greek letters are measured
    /// too, keeping the weakest result.
    /// </summary>
    /// <param name="password">The password, at most <see cref="MaxLength"/> characters.</param>
    /// <param name="userInputs">
    /// Up to <see cref="MaxUserInputs"/> context-specific words, each at most <see cref="MaxLength"/> characters, the
    /// most likely first. They are compared without regard to case and never stored.
    /// </param>
    /// <returns>The strength grade and the estimated entropy in bits.</returns>
    /// <exception cref="ArgumentException">
    /// The password or a user input is longer than <see cref="MaxLength"/> or is not well-formed UTF-16, a user input is
    /// <see langword="null"/>, or there are more than <see cref="MaxUserInputs"/> user inputs.
    /// </exception>
    /// <exception cref="InvalidDataException">The embedded dictionaries failed their integrity check.</exception>
    public static PasswordStrengthResult MeasureStrength(ReadOnlySpan<char> password, params ReadOnlySpan<string> userInputs) =>
        MeasureStrength(password, userInputs, TimeProvider.System.GetUtcNow().Year);

    /// <summary>
    /// Checks whether a password appears in the Have I Been Pwned Pwned Passwords corpus using the k-anonymity range
    /// API: only the first 5 hexadecimal characters of its SHA-1 hash leave the process, over HTTPS with TLS 1.2 or
    /// 1.3, certificate revocation checks and padded responses. When NFC normalization changes the password, both
    /// forms are checked. Check passwords once, when they are submitted, never on every keystroke.
    /// </summary>
    /// <param name="password">The password, at most <see cref="MaxLength"/> characters.</param>
    /// <param name="cancellationToken">A token to cancel the check.</param>
    /// <returns>
    /// <see cref="BreachStatus.Breached"/>, <see cref="BreachStatus.NotBreached"/> or, when the service did not answer
    /// correctly within 5 seconds per lookup, <see cref="BreachStatus.Unavailable"/>.
    /// </returns>
    /// <exception cref="ArgumentException">The password is longer than <see cref="MaxLength"/> or is not well-formed UTF-16.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public static Task<BreachStatus> CheckBreachAsync(ReadOnlySpan<char> password, CancellationToken cancellationToken = default)
    {
        EnsureValid(password);
        return PwnedPasswordsClient.Shared.CheckAsync(password, cancellationToken);
    }

    /// <summary>
    /// Generates a random password with the operating system's cryptographically secure random number generator
    /// (<see cref="System.Security.Cryptography.RandomNumberGenerator"/>). Every character is drawn uniformly from
    /// the selected sets by rejection sampling, without modulo bias, and every selected set appears at least once.
    /// </summary>
    /// <param name="length">The number of characters, from <see cref="MinGeneratedLength"/> to <see cref="MaxLength"/>.</param>
    /// <param name="characterSets">The character sets allowed in the password.</param>
    /// <returns>The password. Dispose it as soon as it is no longer needed.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="length"/> is outside the allowed range, or <paramref name="characterSets"/> is
    /// <see cref="CharacterSets.None"/> or contains undefined flags.
    /// </exception>
    public static SecurePassword Generate(int length, CharacterSets characterSets = CharacterSets.All)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(length, MinGeneratedLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, MaxLength);
        if (characterSets == CharacterSets.None || (characterSets & ~CharacterSets.All) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(characterSets), characterSets, "Select at least one defined character set.");
        }

        return PasswordGenerator.Generate(length, characterSets);
    }

    internal static PasswordStrengthResult MeasureStrength(ReadOnlySpan<char> password, int referenceYear) =>
        MeasureStrength(password, [], referenceYear);

    internal static PasswordStrengthResult MeasureStrength(ReadOnlySpan<char> password, ReadOnlySpan<string> userInputs, int referenceYear)
    {
        EnsureValid(password);
        EnsureValidUserInputs(userInputs);
        return StrengthAnalyzer.Measure(password, userInputs, referenceYear);
    }

    private static void EnsureValid(ReadOnlySpan<char> password)
    {
        if (password.Length > MaxLength)
        {
            throw new ArgumentException($"The password exceeds the maximum length of {MaxLength} characters.", nameof(password));
        }

        if (!PasswordText.IsWellFormedUtf16(password))
        {
            throw new ArgumentException("The password is not well-formed UTF-16.", nameof(password));
        }
    }

    private static void EnsureValidUserInputs(ReadOnlySpan<string> userInputs)
    {
        if (userInputs.Length > MaxUserInputs)
        {
            throw new ArgumentException($"At most {MaxUserInputs} user inputs are accepted.", nameof(userInputs));
        }

        foreach (string input in userInputs)
        {
            if (input is null)
            {
                throw new ArgumentException("A user input is null.", nameof(userInputs));
            }

            if (input.Length > MaxLength)
            {
                throw new ArgumentException($"A user input exceeds the maximum length of {MaxLength} characters.", nameof(userInputs));
            }

            if (!PasswordText.IsWellFormedUtf16(input))
            {
                throw new ArgumentException("A user input is not well-formed UTF-16.", nameof(userInputs));
            }
        }
    }
}
