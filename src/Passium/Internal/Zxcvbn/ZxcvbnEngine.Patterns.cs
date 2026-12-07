namespace Passium.Internal.Zxcvbn;

internal sealed partial class ZxcvbnEngine
{
    private const int MaxSequenceDelta = 5;
    private const int DateMaxYear = 2050;
    private const int DateMinYear = 1000;

    private static readonly (int K, int L)[][] DateSplits =
    [
        [],
        [],
        [],
        [],
        [(1, 2), (2, 3)],
        [(1, 3), (2, 3)],
        [(1, 2), (2, 4), (4, 5)],
        [(1, 3), (2, 3), (4, 5), (4, 6)],
        [(2, 4), (4, 6)],
    ];

    private void SpatialMatch(ReadOnlySpan<char> password, List<ZxcvbnMatch> output)
    {
        IReadOnlyList<AdjacencyGraph> graphs = _data.Graphs;
        for (int g = 0; g < graphs.Count; g++)
        {
            SpatialMatchHelper(password, graphs[g], g, output);
        }
    }

    private static void SpatialMatchHelper(ReadOnlySpan<char> password, AdjacencyGraph graph, int graphIndex, List<ZxcvbnMatch> output)
    {
        int i = 0;
        while (i < password.Length - 1)
        {
            int j = i + 1;
            int lastDirection = -1;
            int turns = 0;
            int shiftedCount = graph.IsKeyboard && IsShiftedCharacter(password[i]) ? 1 : 0;
            while (true)
            {
                char previous = password[j - 1];
                bool found = false;
                int curDirection = -1;
                ReadOnlySpan<string?> adjacents = graph.GetNeighbors(previous);
                if (j < password.Length)
                {
                    char current = password[j];
                    foreach (string? adjacent in adjacents)
                    {
                        curDirection++;
                        if (string.IsNullOrEmpty(adjacent))
                        {
                            continue;
                        }

                        int index = adjacent.IndexOf(current, StringComparison.Ordinal);
                        if (index != -1)
                        {
                            found = true;
                            if (index == 1)
                            {
                                shiftedCount++;
                            }

                            if (lastDirection != curDirection)
                            {
                                turns++;
                                lastDirection = curDirection;
                            }

                            break;
                        }
                    }
                }

                if (found)
                {
                    j++;
                }
                else
                {
                    if (j - i > 2)
                    {
                        output.Add(new ZxcvbnMatch(ZxcvbnPattern.Spatial, i, j - 1)
                        {
                            GraphIndex = graphIndex,
                            Turns = turns,
                            ShiftedCount = shiftedCount,
                        });
                    }

                    i = j;
                    break;
                }
            }
        }
    }

    private static bool IsShiftedCharacter(char c) => c switch
    {
        '~' or '!' or '@' or '#' or '$' or '%' or '^' or '&' or '*' or '(' or ')' or '_' or '+' => true,
        'Q' or 'W' or 'E' or 'R' or 'T' or 'Y' or 'U' or 'I' or 'O' or 'P' or '{' or '}' or '|' => true,
        'A' or 'S' or 'D' or 'F' or 'G' or 'H' or 'J' or 'K' or 'L' or ':' or '"' => true,
        'Z' or 'X' or 'C' or 'V' or 'B' or 'N' or 'M' or '<' or '>' or '?' => true,
        _ => false,
    };

    private void RepeatMatch(ReadOnlySpan<char> password, AnalysisContext context, List<ZxcvbnMatch> output)
    {
        int n = password.Length;
        int lastIndex = 0;
        while (lastIndex < n)
        {
            int start = -1;
            int run = 0;
            int lazyUnit = 0;
            for (int s = lastIndex; s < n; s++)
            {
                run = NonTerminatorRun(password, s);
                lazyUnit = SmallestRepeatedUnit(password, s, run);
                if (lazyUnit > 0)
                {
                    start = s;
                    break;
                }
            }

            if (start < 0)
            {
                break;
            }

            int greedyUnit = LargestRepeatedUnit(password, start, run);
            int greedyLength = greedyUnit * (1 + CountRepetitions(password, start, greedyUnit, run));
            int lazyLength = lazyUnit * (1 + CountRepetitions(password, start, lazyUnit, run));

            int length;
            int unit;
            if (greedyLength > lazyLength)
            {
                length = greedyLength;
                unit = SmallestPeriod(password.Slice(start, greedyLength));
            }
            else
            {
                length = lazyLength;
                unit = lazyUnit;
            }

            int i = start;
            int j = start + length - 1;
            ReadOnlySpan<char> baseToken = password.Slice(start, unit);
            List<ZxcvbnMatch> baseMatches = Omnimatch(baseToken, context);
            ScoredSequence baseAnalysis = MostGuessableMatchSequence(baseToken, baseMatches, context, excludeAdditive: false);
            output.Add(new ZxcvbnMatch(ZxcvbnPattern.Repeat, i, j)
            {
                BaseLength = unit,
                BaseGuesses = baseAnalysis.Guesses,
                BaseMatches = baseAnalysis.Sequence,
                RepeatCount = length / unit,
            });
            lastIndex = j + 1;
        }
    }

    private static bool IsJavaScriptLineTerminator(char c) => c is '\n' or '\r' or '\u2028' or '\u2029';

    private static int NonTerminatorRun(ReadOnlySpan<char> text, int start)
    {
        int k = start;
        while (k < text.Length && !IsJavaScriptLineTerminator(text[k]))
        {
            k++;
        }

        return k - start;
    }

    private static int SmallestRepeatedUnit(ReadOnlySpan<char> text, int start, int run)
    {
        for (int unit = 1; 2 * unit <= run; unit++)
        {
            if (text.Slice(start, unit).SequenceEqual(text.Slice(start + unit, unit)))
            {
                return unit;
            }
        }

        return 0;
    }

    private static int LargestRepeatedUnit(ReadOnlySpan<char> text, int start, int run)
    {
        for (int unit = run / 2; unit >= 1; unit--)
        {
            if (text.Slice(start, unit).SequenceEqual(text.Slice(start + unit, unit)))
            {
                return unit;
            }
        }

        return 0;
    }

    private static int CountRepetitions(ReadOnlySpan<char> text, int start, int unit, int run)
    {
        ReadOnlySpan<char> group = text.Slice(start, unit);
        int repetitions = 0;
        int position = start + unit;
        while (position + unit <= start + run && text.Slice(position, unit).SequenceEqual(group))
        {
            repetitions++;
            position += unit;
        }

        return repetitions;
    }

    private static int SmallestPeriod(ReadOnlySpan<char> text)
    {
        for (int unit = 1; 2 * unit <= text.Length; unit++)
        {
            if (text.Length % unit != 0)
            {
                continue;
            }

            ReadOnlySpan<char> group = text[..unit];
            bool periodic = true;
            for (int position = unit; position < text.Length; position += unit)
            {
                if (!text.Slice(position, unit).SequenceEqual(group))
                {
                    periodic = false;
                    break;
                }
            }

            if (periodic)
            {
                return unit;
            }
        }

        return text.Length;
    }

    private static void SequenceMatch(ReadOnlySpan<char> password, List<ZxcvbnMatch> output)
    {
        int n = password.Length;
        if (n <= 1)
        {
            return;
        }

        int i = 0;
        int? lastDelta = null;
        for (int k = 1; k < n; k++)
        {
            int delta = password[k] - password[k - 1];
            lastDelta ??= delta;
            if (delta == lastDelta)
            {
                continue;
            }

            int j = k - 1;
            AddSequence(password, i, j, lastDelta.Value, output);
            i = j;
            lastDelta = delta;
        }

        AddSequence(password, i, n - 1, lastDelta!.Value, output);
    }

    private static void AddSequence(ReadOnlySpan<char> password, int i, int j, int delta, List<ZxcvbnMatch> output)
    {
        int absDelta = Math.Abs(delta);
        if ((j - i > 1 || absDelta == 1) && absDelta is > 0 and <= MaxSequenceDelta)
        {
            ReadOnlySpan<char> token = password.Slice(i, j - i + 1);
            ZxcvbnSequenceName name;
            int space;
            if (AllInRange(token, 'a', 'z'))
            {
                name = ZxcvbnSequenceName.Lower;
                space = 26;
            }
            else if (AllInRange(token, 'A', 'Z'))
            {
                name = ZxcvbnSequenceName.Upper;
                space = 26;
            }
            else if (AllInRange(token, '0', '9'))
            {
                name = ZxcvbnSequenceName.Digits;
                space = 10;
            }
            else
            {
                name = ZxcvbnSequenceName.Unicode;
                space = 26;
            }

            output.Add(new ZxcvbnMatch(ZxcvbnPattern.Sequence, i, j)
            {
                SequenceName = name,
                SequenceSpace = space,
                Ascending = delta > 0,
            });
        }
    }

    private static bool AllInRange(ReadOnlySpan<char> token, char first, char last)
    {
        foreach (char c in token)
        {
            if (c < first || c > last)
            {
                return false;
            }
        }

        return token.Length > 0;
    }

    private void RegexMatch(ReadOnlySpan<char> password, List<ZxcvbnMatch> output)
    {
        int k = 0;
        while (k + 4 <= password.Length)
        {
            if (IsRecentYear(password.Slice(k, 4)))
            {
                output.Add(new ZxcvbnMatch(ZxcvbnPattern.Regex, k, k + 3)
                {
                    Year = ParseDigits(password.Slice(k, 4)),
                });
                k += 4;
            }
            else
            {
                k++;
            }
        }
    }

    private bool IsRecentYear(ReadOnlySpan<char> s)
    {
        if (!char.IsAsciiDigit(s[0]) || !char.IsAsciiDigit(s[1]) || !char.IsAsciiDigit(s[2]) || !char.IsAsciiDigit(s[3]))
        {
            return false;
        }

        if (s[0] == '1' && s[1] == '9')
        {
            return true;
        }

        if (s[0] != '2' || s[1] != '0')
        {
            return false;
        }

        return _recentYearPattern == RecentYearPattern.Extended || s[2] is '0' or '1';
    }

    private static int ParseDigits(ReadOnlySpan<char> digits)
    {
        int value = 0;
        foreach (char c in digits)
        {
            value = (value * 10) + (c - '0');
        }

        return value;
    }

    private static bool IsJavaScriptWhitespace(char c) => c switch
    {
        '\t' or '\n' or '\v' or '\f' or '\r' or ' ' or '\u00a0' or '\u1680' => true,
        >= '\u2000' and <= '\u200a' => true,
        '\u2028' or '\u2029' or '\u202f' or '\u205f' or '\u3000' or '\ufeff' => true,
        _ => false,
    };

    private static bool IsDateSeparator(char c) => c is '/' or '\\' or '_' or '.' or '-' || IsJavaScriptWhitespace(c);

    private static void DateMatch(ReadOnlySpan<char> password, int referenceYear, List<ZxcvbnMatch> output)
    {
        var matches = new List<ZxcvbnMatch>();
        int n = password.Length;
        Span<int> ints = stackalloc int[3];

        for (int i = 0; i <= n - 4; i++)
        {
            for (int j = i + 3; j <= i + 7; j++)
            {
                if (j >= n)
                {
                    break;
                }

                ReadOnlySpan<char> token = password.Slice(i, j - i + 1);
                if (!AllInRange(token, '0', '9'))
                {
                    continue;
                }

                bool hasCandidate = false;
                (int Year, int Month, int Day) best = default;
                int bestDistance = 0;
                foreach ((int k, int l) in DateSplits[token.Length])
                {
                    ints[0] = ParseDigits(token[..k]);
                    ints[1] = ParseDigits(token[k..l]);
                    ints[2] = ParseDigits(token[l..]);
                    if (MapIntsToDmy(ints) is { } dmy)
                    {
                        int distance = Math.Abs(dmy.Year - referenceYear);
                        if (!hasCandidate || distance < bestDistance)
                        {
                            best = dmy;
                            bestDistance = distance;
                            hasCandidate = true;
                        }
                    }
                }

                if (!hasCandidate)
                {
                    continue;
                }

                matches.Add(new ZxcvbnMatch(ZxcvbnPattern.Date, i, j)
                {
                    Separator = '\0',
                    Year = best.Year,
                    Month = best.Month,
                    Day = best.Day,
                });
            }
        }

        for (int i = 0; i <= n - 6; i++)
        {
            for (int j = i + 5; j <= i + 9; j++)
            {
                if (j >= n)
                {
                    break;
                }

                ReadOnlySpan<char> token = password.Slice(i, j - i + 1);
                if (!TryParseSeparatedDate(token, ints, out char separator))
                {
                    continue;
                }

                if (MapIntsToDmy(ints) is not { } dmy)
                {
                    continue;
                }

                matches.Add(new ZxcvbnMatch(ZxcvbnPattern.Date, i, j)
                {
                    Separator = separator,
                    Year = dmy.Year,
                    Month = dmy.Month,
                    Day = dmy.Day,
                });
            }
        }

        foreach (ZxcvbnMatch match in matches)
        {
            bool isSubmatch = false;
            foreach (ZxcvbnMatch other in matches)
            {
                if (ReferenceEquals(match, other))
                {
                    continue;
                }

                if (other.I <= match.I && other.J >= match.J)
                {
                    isSubmatch = true;
                    break;
                }
            }

            if (!isSubmatch)
            {
                output.Add(match);
            }
        }
    }

    private static bool TryParseSeparatedDate(ReadOnlySpan<char> token, Span<int> ints, out char separator)
    {
        separator = '\0';
        int first = CountLeadingDigits(token);
        if (first is < 1 or > 4 || first >= token.Length || !IsDateSeparator(token[first]))
        {
            return false;
        }

        separator = token[first];
        ReadOnlySpan<char> rest = token[(first + 1)..];
        int second = CountLeadingDigits(rest);
        if (second is < 1 or > 2 || second >= rest.Length || rest[second] != separator)
        {
            return false;
        }

        ReadOnlySpan<char> last = rest[(second + 1)..];
        if (last.Length is < 1 or > 4 || !AllInRange(last, '0', '9'))
        {
            return false;
        }

        ints[0] = ParseDigits(token[..first]);
        ints[1] = ParseDigits(rest[..second]);
        ints[2] = ParseDigits(last);
        return true;
    }

    private static int CountLeadingDigits(ReadOnlySpan<char> s)
    {
        int k = 0;
        while (k < s.Length && char.IsAsciiDigit(s[k]))
        {
            k++;
        }

        return k;
    }

    private static (int Year, int Month, int Day)? MapIntsToDmy(ReadOnlySpan<int> ints)
    {
        if (ints[1] > 31 || ints[1] <= 0)
        {
            return null;
        }

        int over12 = 0;
        int over31 = 0;
        int under1 = 0;
        foreach (int value in ints)
        {
            if ((value > 99 && value < DateMinYear) || value > DateMaxYear)
            {
                return null;
            }

            if (value > 31)
            {
                over31++;
            }

            if (value > 12)
            {
                over12++;
            }

            if (value <= 0)
            {
                under1++;
            }
        }

        if (over31 >= 2 || over12 == 3 || under1 >= 2)
        {
            return null;
        }

        Span<(int Year, int A, int B)> splits = [(ints[2], ints[0], ints[1]), (ints[0], ints[1], ints[2])];
        foreach ((int year, int a, int b) in splits)
        {
            if (year is >= DateMinYear and <= DateMaxYear)
            {
                return MapIntsToDm(a, b) is { } dm ? (year, dm.Month, dm.Day) : null;
            }
        }

        foreach ((int year, int a, int b) in splits)
        {
            if (MapIntsToDm(a, b) is { } dm)
            {
                return (TwoToFourDigitYear(year), dm.Month, dm.Day);
            }
        }

        return null;
    }

    private static (int Day, int Month)? MapIntsToDm(int a, int b)
    {
        if (a is >= 1 and <= 31 && b is >= 1 and <= 12)
        {
            return (a, b);
        }

        if (b is >= 1 and <= 31 && a is >= 1 and <= 12)
        {
            return (b, a);
        }

        return null;
    }

    private static int TwoToFourDigitYear(int year)
    {
        if (year > 99)
        {
            return year;
        }

        return year > 50 ? year + 1900 : year + 2000;
    }
}
