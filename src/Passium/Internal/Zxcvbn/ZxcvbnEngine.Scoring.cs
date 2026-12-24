namespace Passium.Internal.Zxcvbn;

internal sealed partial class ZxcvbnEngine
{
    private const double BruteforceCardinality = 10;
    private const double MinSubmatchGuessesSingleChar = 10;
    private const double MinSubmatchGuessesMultiChar = 50;
    private const int MinYearSpace = 21;
    private const double SeparatorCharCount = 10;
    private const double DicewareGuesses = 7776.0 / 2;
    private const int WordSequenceSeparatorOptions = 4;
    private const int WordSequenceLetterGapOptions = 26;

    internal static double BruteforceGuesses(int characters)
    {
        var guesses = Math.Pow(BruteforceCardinality, characters);
        if (double.IsPositiveInfinity(guesses))
        {
            guesses = double.MaxValue;
        }

        var minimum = characters == 1 ? MinSubmatchGuessesSingleChar + 1 : MinSubmatchGuessesMultiChar + 1;
        return Math.Max(guesses, minimum);
    }

    private double EstimateGuesses(ZxcvbnMatch match, ReadOnlySpan<char> password, AnalysisContext context)
    {
        if (match.HasGuesses)
        {
            return match.Guesses;
        }

        var token = password.Slice(match.I, match.Length);
        double minGuesses = 1;
        if (token.Length < password.Length)
        {
            minGuesses = token.Length <= 2 && JsText.CountCodePoints(token) == 1 ? MinSubmatchGuessesSingleChar : MinSubmatchGuessesMultiChar;
        }

        var guesses = match.Pattern switch
        {
            ZxcvbnPattern.Bruteforce => BruteforceGuesses(JsText.CountCodePoints(token)),
            ZxcvbnPattern.Dictionary => DictionaryGuesses(match, token),
            ZxcvbnPattern.Spatial => SpatialGuesses(match, token),
            ZxcvbnPattern.Repeat => match.BaseGuesses * match.RepeatCount,
            ZxcvbnPattern.Sequence => SequenceGuesses(match, token),
            ZxcvbnPattern.Regex => Math.Max(Math.Abs(match.Year - context.ReferenceYear), MinYearSpace),
            ZxcvbnPattern.Date => DateGuesses(match, context.ReferenceYear),
            ZxcvbnPattern.Separator => SeparatorCharCount,
            ZxcvbnPattern.WordSequence => WordSequenceGuesses(match, password),
            _ => throw new InvalidOperationException("Unknown match pattern."),
        };

        match.SetGuesses(Math.Max(guesses, minGuesses));
        return match.Guesses;
    }

    private double DictionaryGuesses(ZxcvbnMatch match, ReadOnlySpan<char> token)
    {
        match.BaseGuesses = match.Rank;
        match.UppercaseVariations = UppercaseVariations(token);
        match.L33tVariations = L33tVariations(match, token);
        if (_data.IsDiceware(match.DictionaryIndex))
        {
            return DicewareGuesses;
        }

        double reversedVariations = match.Reversed ? 2 : 1;
        return match.BaseGuesses * match.UppercaseVariations * match.L33tVariations * reversedVariations;
    }

    internal static bool IsCaseLetter(char c) =>
        c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= (char)0xBF and <= (char)0xF6) or (>= (char)0xF8 and <= (char)0xFE);

    internal static bool IsCaseUpper(char c) => c is (>= 'A' and <= 'Z') or (>= (char)0xBF and <= (char)0xDF);

    internal static bool IsCaseLower(char c) => c is (>= 'a' and <= 'z') or (>= (char)0xDF and <= (char)0xFF);

    internal static double UppercaseVariations(ReadOnlySpan<char> word)
    {
        var count = 0;
        var upper = 0;
        var lower = 0;
        var changes = false;
        var firstUpper = false;
        var lastUpper = false;
        foreach (var c in word)
        {
            if (!IsCaseLetter(c))
            {
                continue;
            }

            var isUpper = IsCaseUpper(c);
            if (count == 0)
            {
                firstUpper = isUpper;
            }

            lastUpper = isUpper;
            count++;
            upper += isUpper ? 1 : 0;
            lower += IsCaseLower(c) ? 1 : 0;
            changes |= char.ToLowerInvariant(c) != c;
        }

        if (!changes)
        {
            return 1;
        }

        var startUpper = count >= 2 && upper == 1 && firstUpper;
        var endUpper = count >= 2 && upper == 1 && lastUpper;
        var allUpper = lower == 0;
        if (startUpper || endUpper || allUpper)
        {
            return 2;
        }

        double variations = 0;
        for (var i = 1; i <= Math.Min(upper, lower); i++)
        {
            variations += ZxcvbnMath.NCk(upper + lower, i);
        }

        return variations;
    }

    private static double L33tVariations(ZxcvbnMatch match, ReadOnlySpan<char> token)
    {
        if (!match.L33t)
        {
            return 1;
        }

        using var buffer = new SensitiveBuffer<char>(JsText.FullLowerLength(token));
        var length = JsText.ToLowerFull(token, buffer.Span);
        ReadOnlySpan<char> lower = buffer.Span[..length];
        double variations = 1;
        Span<char> letter = stackalloc char[1];
        foreach (var substitution in match.Substitutions)
        {
            letter[0] = substitution.Letter;
            var subbed = CountOccurrences(lower, substitution.Substitution);
            var unsubbed = CountOccurrences(lower, letter);
            if (subbed == 0 || unsubbed == 0)
            {
                variations *= 2;
            }
            else
            {
                var p = Math.Min(unsubbed, subbed);
                double possibilities = 0;
                for (var i = 1; i <= p; i++)
                {
                    possibilities += ZxcvbnMath.NCk(unsubbed + subbed, i);
                }

                variations *= possibilities;
            }
        }

        return variations;
    }

    private static int CountOccurrences(ReadOnlySpan<char> text, ReadOnlySpan<char> value)
    {
        var count = 0;
        var position = text.IndexOf(value, StringComparison.Ordinal);
        while (position >= 0)
        {
            count++;
            var next = position + value.Length;
            var found = text[next..].IndexOf(value, StringComparison.Ordinal);
            position = found < 0 ? -1 : next + found;
        }

        return count;
    }

    private double SpatialGuesses(ZxcvbnMatch match, ReadOnlySpan<char> token)
    {
        var graph = _data.Graphs[match.GraphIndex];
        double s = graph.StartingPositions;
        var d = graph.AverageDegree;
        double guesses = 0;
        var length = token.Length;
        var t = match.Turns;
        for (var i = 2; i <= length; i++)
        {
            var possibleTurns = Math.Min(t, i - 1);
            for (var j = 1; j <= possibleTurns; j++)
            {
                guesses += ZxcvbnMath.NCk(i - 1, j - 1) * s * Math.Pow(d, j);
            }
        }

        if (match.ShiftedCount > 0)
        {
            var shifted = match.ShiftedCount;
            var unshifted = length - shifted;
            if (unshifted == 0)
            {
                guesses *= 2;
            }
            else
            {
                double shiftedVariations = 0;
                for (var i = 1; i <= Math.Min(shifted, unshifted); i++)
                {
                    shiftedVariations += ZxcvbnMath.NCk(shifted + unshifted, i);
                }

                guesses *= shiftedVariations;
            }
        }

        return Math.Round(guesses, MidpointRounding.AwayFromZero);
    }

    private static double SequenceGuesses(ZxcvbnMatch match, ReadOnlySpan<char> token)
    {
        var first = token[0];
        double baseGuesses;
        if (first is 'a' or 'A' or 'z' or 'Z' or '0' or '1' or '9')
        {
            baseGuesses = 4;
        }
        else if (char.IsAsciiDigit(first))
        {
            baseGuesses = 10;
        }
        else
        {
            baseGuesses = 26;
        }

        if (!match.Ascending)
        {
            baseGuesses *= 2;
        }

        return baseGuesses * JsText.CountCodePoints(token);
    }

    private static double DateGuesses(ZxcvbnMatch match, int referenceYear)
    {
        double yearSpace = Math.Max(Math.Abs(match.Year - referenceYear), MinYearSpace);
        var guesses = yearSpace * 365;
        if (match.Separator != '\0')
        {
            guesses *= 4;
        }

        return guesses;
    }

    private static double WordSequenceGuesses(ZxcvbnMatch match, ReadOnlySpan<char> password)
    {
        var wordCount = match.Components.Count;
        var baseGuesses = ZxcvbnMath.Factorial(wordCount);
        var lengthPenalty = Math.Pow(2, wordCount - 2);
        return baseGuesses * lengthPenalty * SeparatorVariations(match.Gaps, password);
    }

    private static double SeparatorVariations(IReadOnlyList<WordSequenceGap> gaps, ReadOnlySpan<char> password)
    {
        List<WordSequenceGap> nonEmpty = [.. gaps.Where(gap => gap.Length > 0)];
        if (nonEmpty.Count == 0)
        {
            return 1;
        }

        var placements = nonEmpty.Count == gaps.Count ? 1 : Math.Pow(2, gaps.Count);
        var first = Slice(password, nonEmpty[0]);
        var sameGaps = true;
        var sameCharacter = true;
        foreach (var gap in nonEmpty)
        {
            sameGaps &= Slice(password, gap).SequenceEqual(first);
            sameCharacter &= !Slice(password, gap).ContainsAnyExcept(first[0]);
        }

        if (sameGaps)
        {
            return placements * GapVariations(first);
        }

        if (sameCharacter)
        {
            double product = 1;
            foreach (var gap in nonEmpty)
            {
                product *= gap.Length;
            }

            return placements * GapOptions(first) * product;
        }

        double variations = 1;
        foreach (var gap in nonEmpty)
        {
            variations *= GapVariations(Slice(password, gap));
        }

        return placements * variations;
    }

    private static ReadOnlySpan<char> Slice(ReadOnlySpan<char> password, WordSequenceGap gap) => password.Slice(gap.Start, gap.Length);

    private static double GapOptions(ReadOnlySpan<char> gap) => IsWordSequenceSeparator(gap[0]) ? WordSequenceSeparatorOptions : WordSequenceLetterGapOptions;

    private static double GapVariations(ReadOnlySpan<char> gap)
    {
        var single = true;
        foreach (var c in gap)
        {
            single &= c == gap[0];
        }

        return single ? GapOptions(gap) * gap.Length : Math.Pow(GapOptions(gap), gap.Length);
    }
}
