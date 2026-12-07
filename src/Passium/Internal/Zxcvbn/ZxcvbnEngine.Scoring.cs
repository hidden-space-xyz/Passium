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
        double guesses = Math.Pow(BruteforceCardinality, characters);
        if (double.IsPositiveInfinity(guesses))
        {
            guesses = double.MaxValue;
        }

        double minimum = characters == 1 ? MinSubmatchGuessesSingleChar + 1 : MinSubmatchGuessesMultiChar + 1;
        return Math.Max(guesses, minimum);
    }

    private double EstimateGuesses(ZxcvbnMatch match, ReadOnlySpan<char> password, AnalysisContext context)
    {
        if (match.HasGuesses)
        {
            return match.Guesses;
        }

        ReadOnlySpan<char> token = password.Slice(match.I, match.Length);
        double minGuesses = 1;
        if (token.Length < password.Length)
        {
            minGuesses = token.Length <= 2 && JsText.CountCodePoints(token) == 1 ? MinSubmatchGuessesSingleChar : MinSubmatchGuessesMultiChar;
        }

        double guesses = match.Pattern switch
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
        int count = 0;
        int upper = 0;
        int lower = 0;
        bool changes = false;
        bool firstUpper = false;
        bool lastUpper = false;
        foreach (char c in word)
        {
            if (!IsCaseLetter(c))
            {
                continue;
            }

            bool isUpper = IsCaseUpper(c);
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

        bool startUpper = count >= 2 && upper == 1 && firstUpper;
        bool endUpper = count >= 2 && upper == 1 && lastUpper;
        bool allUpper = lower == 0;
        if (startUpper || endUpper || allUpper)
        {
            return 2;
        }

        double variations = 0;
        for (int i = 1; i <= Math.Min(upper, lower); i++)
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
        int length = JsText.ToLowerFull(token, buffer.Span);
        ReadOnlySpan<char> lower = buffer.Span[..length];
        double variations = 1;
        Span<char> letter = stackalloc char[1];
        foreach (L33tSubstitution substitution in match.Substitutions)
        {
            letter[0] = substitution.Letter;
            int subbed = CountOccurrences(lower, substitution.Substitution);
            int unsubbed = CountOccurrences(lower, letter);
            if (subbed == 0 || unsubbed == 0)
            {
                variations *= 2;
            }
            else
            {
                int p = Math.Min(unsubbed, subbed);
                double possibilities = 0;
                for (int i = 1; i <= p; i++)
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
        int count = 0;
        int position = text.IndexOf(value, StringComparison.Ordinal);
        while (position >= 0)
        {
            count++;
            int next = position + value.Length;
            int found = text[next..].IndexOf(value, StringComparison.Ordinal);
            position = found < 0 ? -1 : next + found;
        }

        return count;
    }

    private double SpatialGuesses(ZxcvbnMatch match, ReadOnlySpan<char> token)
    {
        AdjacencyGraph graph = _data.Graphs[match.GraphIndex];
        double s = graph.StartingPositions;
        double d = graph.AverageDegree;
        double guesses = 0;
        int length = token.Length;
        int t = match.Turns;
        for (int i = 2; i <= length; i++)
        {
            int possibleTurns = Math.Min(t, i - 1);
            for (int j = 1; j <= possibleTurns; j++)
            {
                guesses += ZxcvbnMath.NCk(i - 1, j - 1) * s * Math.Pow(d, j);
            }
        }

        if (match.ShiftedCount > 0)
        {
            int shifted = match.ShiftedCount;
            int unshifted = length - shifted;
            if (unshifted == 0)
            {
                guesses *= 2;
            }
            else
            {
                double shiftedVariations = 0;
                for (int i = 1; i <= Math.Min(shifted, unshifted); i++)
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
        char first = token[0];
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
        double guesses = yearSpace * 365;
        if (match.Separator != '\0')
        {
            guesses *= 4;
        }

        return guesses;
    }

    private static double WordSequenceGuesses(ZxcvbnMatch match, ReadOnlySpan<char> password)
    {
        int wordCount = match.Components.Count;
        double baseGuesses = ZxcvbnMath.Factorial(wordCount);
        double lengthPenalty = Math.Pow(2, wordCount - 2);
        return baseGuesses * lengthPenalty * SeparatorVariations(match.Gaps, password);
    }

    private static double SeparatorVariations(IReadOnlyList<WordSequenceGap> gaps, ReadOnlySpan<char> password)
    {
        var nonEmpty = new List<WordSequenceGap>(gaps.Count);
        foreach (WordSequenceGap gap in gaps)
        {
            if (gap.Length > 0)
            {
                nonEmpty.Add(gap);
            }
        }

        if (nonEmpty.Count == 0)
        {
            return 1;
        }

        double placements = nonEmpty.Count == gaps.Count ? 1 : Math.Pow(2, gaps.Count);
        ReadOnlySpan<char> first = Slice(password, nonEmpty[0]);
        bool sameGaps = true;
        bool sameCharacter = true;
        foreach (WordSequenceGap gap in nonEmpty)
        {
            ReadOnlySpan<char> text = Slice(password, gap);
            sameGaps &= text.SequenceEqual(first);
            foreach (char c in text)
            {
                sameCharacter &= c == first[0];
            }
        }

        if (sameGaps)
        {
            return placements * GapVariations(first);
        }

        if (sameCharacter)
        {
            double product = 1;
            foreach (WordSequenceGap gap in nonEmpty)
            {
                product *= gap.Length;
            }

            return placements * GapOptions(first) * product;
        }

        double variations = 1;
        foreach (WordSequenceGap gap in nonEmpty)
        {
            variations *= GapVariations(Slice(password, gap));
        }

        return placements * variations;
    }

    private static ReadOnlySpan<char> Slice(ReadOnlySpan<char> password, WordSequenceGap gap) => password.Slice(gap.Start, gap.Length);

    private static double GapOptions(ReadOnlySpan<char> gap) => IsWordSequenceSeparator(gap[0]) ? WordSequenceSeparatorOptions : WordSequenceLetterGapOptions;

    private static double GapVariations(ReadOnlySpan<char> gap)
    {
        bool single = true;
        foreach (char c in gap)
        {
            single &= c == gap[0];
        }

        return single ? GapOptions(gap) * gap.Length : Math.Pow(GapOptions(gap), gap.Length);
    }
}
