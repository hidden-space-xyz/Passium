using System.Globalization;

namespace Passium.Feedback;

/// <summary>
/// Guidance for the user, as required by NIST SP 800-63B-4 after a password is rejected.
/// </summary>
public sealed class PasswordFeedback
{
    internal PasswordFeedback(FeedbackWarning warning, IReadOnlyList<FeedbackSuggestion> suggestions)
    {
        Warning = warning;
        Suggestions = suggestions;
    }

    /// <summary>Gets the main weakness found, or <see cref="FeedbackWarning.None"/>.</summary>
    public FeedbackWarning Warning { get; }

    /// <summary>Gets suggestions to strengthen the password.</summary>
    public IReadOnlyList<FeedbackSuggestion> Suggestions { get; }

    /// <summary>Gets the localized warning text, or an empty string when there is no warning.</summary>
    /// <param name="culture">The culture; <see langword="null"/> uses <see cref="CultureInfo.CurrentUICulture"/>.</param>
    /// <returns>The localized text.</returns>
    public string GetWarningText(CultureInfo? culture = null) => FeedbackText.Get(Warning, culture);

    /// <summary>Gets the localized suggestion texts.</summary>
    /// <param name="culture">The culture; <see langword="null"/> uses <see cref="CultureInfo.CurrentUICulture"/>.</param>
    /// <returns>The localized texts, in order.</returns>
    public IReadOnlyList<string> GetSuggestionTexts(CultureInfo? culture = null)
    {
        var texts = new string[Suggestions.Count];
        for (int k = 0; k < texts.Length; k++)
        {
            texts[k] = FeedbackText.Get(Suggestions[k], culture);
        }

        return texts;
    }
}
