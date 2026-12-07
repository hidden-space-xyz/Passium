namespace Passium.Feedback;

/// <summary>
/// An actionable suggestion to strengthen a password. Use <see cref="FeedbackText"/> to obtain a localized message.
/// </summary>
public enum FeedbackSuggestion
{
    /// <summary>Use a few words and avoid common phrases.</summary>
    UseFewWords = 0,

    /// <summary>Symbols, digits or uppercase letters are not required.</summary>
    NoNeedForSymbols,

    /// <summary>Add another word or two; uncommon words are better.</summary>
    AddAnotherWord,

    /// <summary>Use a longer keyboard pattern with more turns.</summary>
    UseLongerKeyboardPattern,

    /// <summary>Avoid repeated words and characters.</summary>
    AvoidRepeats,

    /// <summary>Avoid sequences.</summary>
    AvoidSequences,

    /// <summary>Avoid recent years.</summary>
    AvoidRecentYears,

    /// <summary>Avoid years that are associated with the user.</summary>
    AvoidAssociatedYears,

    /// <summary>Avoid dates and years that are associated with the user.</summary>
    AvoidAssociatedDates,

    /// <summary>Capitalization does not help very much.</summary>
    CapitalizationDoesNotHelp,

    /// <summary>All-uppercase is almost as easy to guess as all-lowercase.</summary>
    AllUppercaseIsEasy,

    /// <summary>Reversed words are not much harder to guess.</summary>
    ReversedWordsAreEasy,

    /// <summary>Predictable substitutions such as '@' instead of 'a' do not help very much.</summary>
    PredictableSubstitutions,

    /// <summary>Choose a password that has never been used anywhere else.</summary>
    UseUniquePassword,

    /// <summary>Avoid character patterns that are common in passwords.</summary>
    AvoidCommonPatterns,
}
