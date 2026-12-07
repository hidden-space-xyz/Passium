namespace Passium;

/// <summary>
/// Unicode normalization applied to passwords before they are evaluated or checked against a breach corpus.
/// </summary>
public enum PasswordNormalization
{
    /// <summary>Evaluate the password exactly as provided.</summary>
    None = 0,

    /// <summary>Canonical composition (NFC), as recommended by NIST SP 800-63B-4 before hashing.</summary>
    Nfc = 1,

    /// <summary>Compatibility composition (NFKC).</summary>
    Nfkc = 2,
}

/// <summary>
/// Controls how much information about matched patterns is exposed in results.
/// </summary>
public enum MatchDetailLevel
{
    /// <summary>No pattern sequence is returned. Recommended for production.</summary>
    None = 0,

    /// <summary>Pattern kinds, positions, guess estimates and non-revealing metadata are returned.</summary>
    Patterns = 1,

    /// <summary>
    /// Everything in <see cref="Patterns"/> plus password fragments, matched words, ranks and dates.
    /// The result then contains sensitive data derived from the password and must be protected accordingly.
    /// </summary>
    Full = 2,
}

/// <summary>
/// Configuration for <see cref="PasswordStrengthEvaluator"/>. The defaults favour security over convenience.
/// </summary>
public sealed class PassiumOptions
{
    /// <summary>Smallest accepted value for <see cref="MaxAnalyzedLength"/>.</summary>
    public const int MinAnalyzedLengthLimit = 16;

    /// <summary>Largest accepted value for <see cref="MaxAnalyzedLength"/>.</summary>
    public const int MaxAnalyzedLengthLimit = 256;

    /// <summary>Largest accepted value for <see cref="MaxInputLength"/>.</summary>
    public const int MaxInputLengthLimit = 65_536;

    /// <summary>Maximum number of context words used per evaluation; further words are ignored and each word is truncated to 256 characters.</summary>
    public const int MaxContextWords = 256;

    /// <summary>
    /// Gets the normalization applied before evaluation and breach checks. Defaults to <see cref="PasswordNormalization.Nfc"/>.
    /// Use the same normalization that is applied before the password is hashed for storage.
    /// </summary>
    public PasswordNormalization Normalization { get; init; } = PasswordNormalization.Nfc;

    /// <summary>
    /// Gets a value indicating whether the NFKC form is also evaluated when it differs from the normalized password,
    /// keeping the weaker of both results. The NFC form is always evaluated as well, and password length for policies is
    /// the shortest of the evaluated forms. Defaults to <see langword="true"/>, which defeats look-alike substitutions
    /// such as full-width characters.
    /// </summary>
    public bool EvaluateCompatibilityForm { get; init; } = true;

    /// <summary>
    /// Gets the number of UTF-16 code units analysed by the pattern and Markov estimators. Longer passwords are
    /// analysed on their prefix, which can only under-estimate strength. Defaults to 128.
    /// </summary>
    public int MaxAnalyzedLength { get; init; } = 128;

    /// <summary>
    /// Gets the maximum accepted input length in UTF-16 code units, bounding CPU and memory use. Defaults to 4096.
    /// </summary>
    public int MaxInputLength { get; init; } = 4096;

    /// <summary>
    /// Gets a value indicating whether passwords containing Cyrillic or Greek letters are also evaluated as the keys
    /// they occupy on a QWERTY keyboard (Russian JCUKEN, Ukrainian and Greek layouts), keeping the weaker result. This
    /// detects keyboard walks and common passwords typed with a non-Latin layout. Defaults to <see langword="true"/>.
    /// </summary>
    public bool EvaluateKeyboardLayoutForms { get; init; } = true;

    /// <summary>Gets how much pattern detail results expose. Defaults to <see cref="MatchDetailLevel.None"/>.</summary>
    public MatchDetailLevel MatchDetails { get; init; } = MatchDetailLevel.None;

    /// <summary>
    /// Gets a value indicating whether context words are split into their alphanumeric parts (for example an e-mail
    /// address into user name and domain labels) in addition to being matched whole. Defaults to <see langword="true"/>.
    /// </summary>
    public bool ExpandContextWords { get; init; } = true;

    /// <summary>Gets additional ranked dictionaries (blocklists) matched alongside the built-in ones.</summary>
    public IReadOnlyList<RankedWordList> AdditionalWordLists { get; init; } = [];

    /// <summary>
    /// Gets a value indicating whether years from 2020 to 2099 are treated as recent years. zxcvbn 4.4.2 only
    /// recognizes 1900 to 2019. Defaults to <see langword="true"/>.
    /// </summary>
    public bool RecognizeRecentYearsAfter2019 { get; init; } = true;

    /// <summary>Gets the time source used to determine the reference year. Defaults to <see cref="TimeProvider.System"/>.</summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;

    internal void Validate(string paramName)
    {
        if (!Enum.IsDefined(Normalization))
        {
            throw new ArgumentOutOfRangeException(paramName, "Normalization has an undefined value.");
        }

        if (!Enum.IsDefined(MatchDetails))
        {
            throw new ArgumentOutOfRangeException(paramName, "MatchDetails has an undefined value.");
        }

        if (MaxAnalyzedLength is < MinAnalyzedLengthLimit or > MaxAnalyzedLengthLimit)
        {
            throw new ArgumentOutOfRangeException(paramName, MaxAnalyzedLength, $"MaxAnalyzedLength: Must be between {MinAnalyzedLengthLimit} and {MaxAnalyzedLengthLimit}.");
        }

        if (MaxInputLength < MaxAnalyzedLength || MaxInputLength > MaxInputLengthLimit)
        {
            throw new ArgumentOutOfRangeException(paramName, MaxInputLength, $"MaxInputLength: Must be between MaxAnalyzedLength and {MaxInputLengthLimit}.");
        }

        if (AdditionalWordLists is null)
        {
            throw new ArgumentException("AdditionalWordLists must not be null.", paramName);
        }
        if (TimeProvider is null)
        {
            throw new ArgumentException("TimeProvider must not be null.", paramName);
        }
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (RankedWordList dictionary in AdditionalWordLists)
        {
            if (dictionary is null)
            {
                throw new ArgumentException("AdditionalWordLists must not contain null entries.", paramName);
            }
            if (!names.Add(dictionary.Name))
            {
                throw new ArgumentException($"AdditionalWordLists: Duplicate dictionary name '{dictionary.Name}'.", paramName);
            }
        }
    }
}
