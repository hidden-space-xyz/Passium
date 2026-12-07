using Passium.Feedback;

namespace Passium.Internal.Zxcvbn;

internal sealed record ZxcvbnFeedbackResult(FeedbackWarning Warning, IReadOnlyList<FeedbackSuggestion> Suggestions);

internal sealed record ZxcvbnAnalysis(
    double Guesses,
    double GuessesLog10,
    PasswordScore Score,
    IReadOnlyList<ZxcvbnMatch> Sequence,
    ZxcvbnFeedbackResult Feedback,
    bool IsWholeDictionaryWord,
    bool IsWholeUserInput);

internal static class ZxcvbnFeedback
{
    public static ZxcvbnFeedbackResult DefaultFeedback { get; } =
        new(FeedbackWarning.None, [FeedbackSuggestion.UseFewWords, FeedbackSuggestion.NoNeedForSymbols]);

    public static ZxcvbnFeedbackResult NoFeedback { get; } = new(FeedbackWarning.None, []);

    public static ZxcvbnFeedbackResult GetFeedback(ZxcvbnEngine engine, ReadOnlySpan<char> password, PasswordScore score, IReadOnlyList<ZxcvbnMatch> sequence)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(sequence);
        if (sequence.Count == 0)
        {
            return DefaultFeedback;
        }

        if (score > PasswordScore.Fair)
        {
            return NoFeedback;
        }

        ZxcvbnMatch longest = sequence[0];
        for (int k = 1; k < sequence.Count; k++)
        {
            if (sequence[k].Length > longest.Length)
            {
                longest = sequence[k];
            }
        }

        var suggestions = new List<FeedbackSuggestion> { FeedbackSuggestion.AddAnotherWord };
        FeedbackWarning warning = GetMatchFeedback(engine, password, longest, sequence.Count == 1, suggestions);
        return new ZxcvbnFeedbackResult(warning, suggestions);
    }

    private static FeedbackWarning GetMatchFeedback(ZxcvbnEngine engine, ReadOnlySpan<char> password, ZxcvbnMatch match, bool isSoleMatch, List<FeedbackSuggestion> suggestions)
    {
        switch (match.Pattern)
        {
            case ZxcvbnPattern.Dictionary:
                return GetDictionaryMatchFeedback(engine, password.Slice(match.I, match.Length), match, isSoleMatch, suggestions);

            case ZxcvbnPattern.Spatial:
                suggestions.Add(FeedbackSuggestion.UseLongerKeyboardPattern);
                return match.Turns == 1 ? FeedbackWarning.StraightRowsOfKeys : FeedbackWarning.ShortKeyboardPatterns;

            case ZxcvbnPattern.Repeat:
                suggestions.Add(FeedbackSuggestion.AvoidRepeats);
                return match.BaseLength == 1 ? FeedbackWarning.RepeatedCharacters : FeedbackWarning.RepeatedPatterns;

            case ZxcvbnPattern.Sequence:
                suggestions.Add(FeedbackSuggestion.AvoidSequences);
                return FeedbackWarning.Sequences;

            case ZxcvbnPattern.Regex:
                suggestions.Add(FeedbackSuggestion.AvoidRecentYears);
                suggestions.Add(FeedbackSuggestion.AvoidAssociatedYears);
                return FeedbackWarning.RecentYears;

            case ZxcvbnPattern.Date:
                suggestions.Add(FeedbackSuggestion.AvoidAssociatedDates);
                return FeedbackWarning.Dates;

            default:
                return FeedbackWarning.None;
        }
    }

    private static FeedbackWarning GetDictionaryMatchFeedback(ZxcvbnEngine engine, ReadOnlySpan<char> token, ZxcvbnMatch match, bool isSoleMatch, List<FeedbackSuggestion> suggestions)
    {
        string dictionaryName = engine.GetDictionaryName(match.DictionaryIndex);
        FeedbackWarning warning = FeedbackWarning.None;
        switch (dictionaryName)
        {
            case "passwords":
                if (isSoleMatch && !match.L33t && !match.Reversed)
                {
                    warning = match.Rank <= 10
                        ? FeedbackWarning.TopTenPassword
                        : match.Rank <= 100 ? FeedbackWarning.TopHundredPassword : FeedbackWarning.VeryCommonPassword;
                }
                else if (match.GuessesLog10 <= 4)
                {
                    warning = FeedbackWarning.SimilarToCommonPassword;
                }

                break;

            case "english_wikipedia":
                if (isSoleMatch)
                {
                    warning = FeedbackWarning.SingleWord;
                }

                break;

            case "surnames" or "male_names" or "female_names":
                warning = isSoleMatch ? FeedbackWarning.NamesByThemselves : FeedbackWarning.CommonNames;
                break;

            default:
                break;
        }

        if (ZxcvbnEngine.IsStartUpper(token))
        {
            suggestions.Add(FeedbackSuggestion.CapitalizationDoesNotHelp);
        }
        else if (ZxcvbnEngine.IsAllUpper(token) && ZxcvbnEngine.ChangesWhenLowercased(token))
        {
            suggestions.Add(FeedbackSuggestion.AllUppercaseIsEasy);
        }

        if (match.Reversed && match.Length >= 4)
        {
            suggestions.Add(FeedbackSuggestion.ReversedWordsAreEasy);
        }

        if (match.L33t)
        {
            suggestions.Add(FeedbackSuggestion.PredictableSubstitutions);
        }

        return warning;
    }
}
