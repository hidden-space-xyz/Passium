using System.Globalization;

namespace Passium.Feedback;

/// <summary>
/// Localized texts for <see cref="FeedbackWarning"/> and <see cref="FeedbackSuggestion"/>. English texts match
/// zxcvbn 4.4.2. Spanish is also provided; any other culture falls back to English.
/// </summary>
public static class FeedbackText
{
    /// <summary>Gets the text for a warning.</summary>
    /// <param name="warning">The warning.</param>
    /// <param name="culture">The culture; <see langword="null"/> uses <see cref="CultureInfo.CurrentUICulture"/>.</param>
    /// <returns>The localized text, or an empty string for <see cref="FeedbackWarning.None"/>.</returns>
    public static string Get(FeedbackWarning warning, CultureInfo? culture = null) =>
        IsSpanish(culture) ? SpanishWarning(warning) : EnglishWarning(warning);

    /// <summary>Gets the text for a suggestion.</summary>
    /// <param name="suggestion">The suggestion.</param>
    /// <param name="culture">The culture; <see langword="null"/> uses <see cref="CultureInfo.CurrentUICulture"/>.</param>
    /// <returns>The localized text.</returns>
    public static string Get(FeedbackSuggestion suggestion, CultureInfo? culture = null) =>
        IsSpanish(culture) ? SpanishSuggestion(suggestion) : EnglishSuggestion(suggestion);

    private static bool IsSpanish(CultureInfo? culture) =>
        string.Equals((culture ?? CultureInfo.CurrentUICulture).TwoLetterISOLanguageName, "es", StringComparison.Ordinal);

    private static string EnglishWarning(FeedbackWarning warning) => warning switch
    {
        FeedbackWarning.None => string.Empty,
        FeedbackWarning.StraightRowsOfKeys => "Straight rows of keys are easy to guess",
        FeedbackWarning.ShortKeyboardPatterns => "Short keyboard patterns are easy to guess",
        FeedbackWarning.RepeatedCharacters => "Repeats like \"aaa\" are easy to guess",
        FeedbackWarning.RepeatedPatterns => "Repeats like \"abcabcabc\" are only slightly harder to guess than \"abc\"",
        FeedbackWarning.Sequences => "Sequences like abc or 6543 are easy to guess",
        FeedbackWarning.RecentYears => "Recent years are easy to guess",
        FeedbackWarning.Dates => "Dates are often easy to guess",
        FeedbackWarning.TopTenPassword => "This is a top-10 common password",
        FeedbackWarning.TopHundredPassword => "This is a top-100 common password",
        FeedbackWarning.VeryCommonPassword => "This is a very common password",
        FeedbackWarning.SimilarToCommonPassword => "This is similar to a commonly used password",
        FeedbackWarning.SingleWord => "A word by itself is easy to guess",
        FeedbackWarning.NamesByThemselves => "Names and surnames by themselves are easy to guess",
        FeedbackWarning.CommonNames => "Common names and surnames are easy to guess",
        FeedbackWarning.BreachedPassword => "This password has appeared in a data breach and must not be used",
        FeedbackWarning.PredictablePattern => "This password follows character patterns that are common in leaked passwords",
        _ => throw new ArgumentOutOfRangeException(nameof(warning)),
    };

    private static string SpanishWarning(FeedbackWarning warning) => warning switch
    {
        FeedbackWarning.None => string.Empty,
        FeedbackWarning.StraightRowsOfKeys => "Las filas seguidas de teclas son fáciles de adivinar",
        FeedbackWarning.ShortKeyboardPatterns => "Los patrones cortos de teclado son fáciles de adivinar",
        FeedbackWarning.RepeatedCharacters => "Las repeticiones como \"aaa\" son fáciles de adivinar",
        FeedbackWarning.RepeatedPatterns => "Las repeticiones como \"abcabcabc\" son apenas más difíciles de adivinar que \"abc\"",
        FeedbackWarning.Sequences => "Las secuencias como abc o 6543 son fáciles de adivinar",
        FeedbackWarning.RecentYears => "Los años recientes son fáciles de adivinar",
        FeedbackWarning.Dates => "Las fechas suelen ser fáciles de adivinar",
        FeedbackWarning.TopTenPassword => "Es una de las 10 contraseñas más comunes",
        FeedbackWarning.TopHundredPassword => "Es una de las 100 contraseñas más comunes",
        FeedbackWarning.VeryCommonPassword => "Es una contraseña muy común",
        FeedbackWarning.SimilarToCommonPassword => "Es parecida a una contraseña de uso común",
        FeedbackWarning.SingleWord => "Una palabra por sí sola es fácil de adivinar",
        FeedbackWarning.NamesByThemselves => "Los nombres y apellidos por sí solos son fáciles de adivinar",
        FeedbackWarning.CommonNames => "Los nombres y apellidos comunes son fáciles de adivinar",
        FeedbackWarning.BreachedPassword => "Esta contraseña ha aparecido en una filtración de datos y no debe utilizarse",
        FeedbackWarning.PredictablePattern => "Esta contraseña sigue patrones de caracteres habituales en contraseñas filtradas",
        _ => throw new ArgumentOutOfRangeException(nameof(warning)),
    };

    private static string EnglishSuggestion(FeedbackSuggestion suggestion) => suggestion switch
    {
        FeedbackSuggestion.UseFewWords => "Use a few words, avoid common phrases",
        FeedbackSuggestion.NoNeedForSymbols => "No need for symbols, digits, or uppercase letters",
        FeedbackSuggestion.AddAnotherWord => "Add another word or two. Uncommon words are better.",
        FeedbackSuggestion.UseLongerKeyboardPattern => "Use a longer keyboard pattern with more turns",
        FeedbackSuggestion.AvoidRepeats => "Avoid repeated words and characters",
        FeedbackSuggestion.AvoidSequences => "Avoid sequences",
        FeedbackSuggestion.AvoidRecentYears => "Avoid recent years",
        FeedbackSuggestion.AvoidAssociatedYears => "Avoid years that are associated with you",
        FeedbackSuggestion.AvoidAssociatedDates => "Avoid dates and years that are associated with you",
        FeedbackSuggestion.CapitalizationDoesNotHelp => "Capitalization doesn't help very much",
        FeedbackSuggestion.AllUppercaseIsEasy => "All-uppercase is almost as easy to guess as all-lowercase",
        FeedbackSuggestion.ReversedWordsAreEasy => "Reversed words aren't much harder to guess",
        FeedbackSuggestion.PredictableSubstitutions => "Predictable substitutions like '@' instead of 'a' don't help very much",
        FeedbackSuggestion.UseUniquePassword => "Choose a password you have never used anywhere else",
        FeedbackSuggestion.AvoidCommonPatterns => "Avoid character patterns that are common in passwords; a few random words work better",
        _ => throw new ArgumentOutOfRangeException(nameof(suggestion)),
    };

    private static string SpanishSuggestion(FeedbackSuggestion suggestion) => suggestion switch
    {
        FeedbackSuggestion.UseFewWords => "Utilice varias palabras y evite frases comunes",
        FeedbackSuggestion.NoNeedForSymbols => "No hacen falta símbolos, dígitos ni mayúsculas",
        FeedbackSuggestion.AddAnotherWord => "Añada una o dos palabras más. Mejor si son poco comunes.",
        FeedbackSuggestion.UseLongerKeyboardPattern => "Utilice un patrón de teclado más largo y con más giros",
        FeedbackSuggestion.AvoidRepeats => "Evite palabras y caracteres repetidos",
        FeedbackSuggestion.AvoidSequences => "Evite las secuencias",
        FeedbackSuggestion.AvoidRecentYears => "Evite los años recientes",
        FeedbackSuggestion.AvoidAssociatedYears => "Evite años relacionados con usted",
        FeedbackSuggestion.AvoidAssociatedDates => "Evite fechas y años relacionados con usted",
        FeedbackSuggestion.CapitalizationDoesNotHelp => "Las mayúsculas no ayudan mucho",
        FeedbackSuggestion.AllUppercaseIsEasy => "Todo en mayúsculas es casi tan fácil de adivinar como todo en minúsculas",
        FeedbackSuggestion.ReversedWordsAreEasy => "Las palabras escritas al revés no son mucho más difíciles de adivinar",
        FeedbackSuggestion.PredictableSubstitutions => "Las sustituciones previsibles como '@' en lugar de 'a' no ayudan mucho",
        FeedbackSuggestion.UseUniquePassword => "Elija una contraseña que no haya utilizado nunca en ningún otro sitio",
        FeedbackSuggestion.AvoidCommonPatterns => "Evite patrones de caracteres habituales en contraseñas; varias palabras aleatorias funcionan mejor",
        _ => throw new ArgumentOutOfRangeException(nameof(suggestion)),
    };
}
