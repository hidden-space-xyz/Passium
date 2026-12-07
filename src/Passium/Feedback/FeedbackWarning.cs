namespace Passium.Feedback;

/// <summary>
/// Explains the main weakness found in a password. Use <see cref="FeedbackText"/> to obtain a localized message.
/// </summary>
public enum FeedbackWarning
{
    /// <summary>No specific weakness to report.</summary>
    None = 0,

    /// <summary>The password contains a straight row of keyboard keys.</summary>
    StraightRowsOfKeys,

    /// <summary>The password contains a short keyboard pattern.</summary>
    ShortKeyboardPatterns,

    /// <summary>The password repeats a single character (for example "aaa").</summary>
    RepeatedCharacters,

    /// <summary>The password repeats a group of characters (for example "abcabcabc").</summary>
    RepeatedPatterns,

    /// <summary>The password contains a character sequence (for example "abc" or "6543").</summary>
    Sequences,

    /// <summary>The password contains a recent year.</summary>
    RecentYears,

    /// <summary>The password contains a date.</summary>
    Dates,

    /// <summary>The password is one of the ten most common passwords.</summary>
    TopTenPassword,

    /// <summary>The password is one of the hundred most common passwords.</summary>
    TopHundredPassword,

    /// <summary>The password is a very common password.</summary>
    VeryCommonPassword,

    /// <summary>The password is similar to a commonly used password.</summary>
    SimilarToCommonPassword,

    /// <summary>The password is a single dictionary word.</summary>
    SingleWord,

    /// <summary>The password is a name or surname by itself.</summary>
    NamesByThemselves,

    /// <summary>The password contains common names or surnames.</summary>
    CommonNames,

    /// <summary>The password appears in a corpus of breached passwords.</summary>
    BreachedPassword,

    /// <summary>The password follows character patterns that are frequent in leaked passwords.</summary>
    PredictablePattern,
}
