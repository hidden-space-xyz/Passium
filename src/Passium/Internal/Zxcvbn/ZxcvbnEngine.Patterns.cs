namespace Passium.Internal.Zxcvbn;

internal sealed partial class ZxcvbnEngine
{
    private const int MaxSequenceDelta = 5;
    private const int DateMaxYear = 2099;
    private const int DateMinYear = 1000;

    private static readonly (int K, int L)[][] DateSplits =
    [
        [],
        [],
        [],
        [],
        [(1, 2), (2, 3)],
        [(1, 3), (2, 3), (2, 4)],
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
            int shiftedCount = !graph.IsKeypad && IsShiftedCharacter(password[i]) ? 1 : 0;
            ReadOnlySpan<string?> previousAdjacents = graph.GetNeighbors(password[i]);
            while (true)
            {
                bool found = false;
                int curDirection = -1;
                if (j < password.Length)
                {
                    char current = password[j];
                    foreach (string? adjacent in previousAdjacents)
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
                    previousAdjacents = graph.GetNeighbors(password[j]);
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
        int[] offsets = CodePointOffsets(password);
        int count = offsets.Length - 1;
        int startPoint = 0;
        while (startPoint < count)
        {
            int point = startPoint;
            int runEnd = 0;
            int lazyUnit = 0;
            for (; point < count; point++)
            {
                runEnd = RunEnd(password, offsets, point);
                lazyUnit = SmallestRepeatedUnit(password, offsets, point, runEnd);
                if (lazyUnit > 0)
                {
                    break;
                }
            }

            if (lazyUnit == 0)
            {
                break;
            }

            int greedyUnit = LargestRepeatedUnit(password, offsets, point, runEnd);
            int greedyPoints = greedyUnit * (1 + CountRepetitions(password, offsets, point, greedyUnit, runEnd));
            int lazyPoints = lazyUnit * (1 + CountRepetitions(password, offsets, point, lazyUnit, runEnd));
            int i = offsets[point];
            int length;
            int baseUnit;
            if (offsets[point + greedyPoints] - i > offsets[point + lazyPoints] - i)
            {
                length = offsets[point + greedyPoints] - i;
                baseUnit = SmallestPeriod(password, offsets, point, greedyPoints);
            }
            else
            {
                length = offsets[point + lazyPoints] - i;
                baseUnit = lazyUnit;
            }

            int baseLength = offsets[point + baseUnit] - i;
            ReadOnlySpan<char> baseToken = password.Slice(i, baseLength);
            List<ZxcvbnMatch> baseMatches = Omnimatch(baseToken, context);
            ScoredSequence baseAnalysis = MostGuessableMatchSequence(baseToken, baseMatches, context, excludeAdditive: false);
            int j = i + length - 1;
            output.Add(new ZxcvbnMatch(ZxcvbnPattern.Repeat, i, j)
            {
                BaseLength = baseLength,
                BaseGuesses = baseAnalysis.Guesses,
                RepeatCount = length / baseLength,
            });
            startPoint = PointAt(offsets, j + 1);
        }
    }

    private static int[] CodePointOffsets(ReadOnlySpan<char> text)
    {
        var offsets = new List<int>(text.Length + 1);
        int k = 0;
        while (k < text.Length)
        {
            offsets.Add(k);
            k += JsText.CodePointLength(text, k);
        }

        offsets.Add(text.Length);
        return [.. offsets];
    }

    private static int PointAt(int[] offsets, int unit)
    {
        int point = Array.BinarySearch(offsets, unit);
        return point >= 0 ? point : ~point;
    }

    private static int RunEnd(ReadOnlySpan<char> text, int[] offsets, int point)
    {
        int end = point;
        while (end < offsets.Length - 1 && !JsText.IsJavaScriptLineTerminator(text[offsets[end]]))
        {
            end++;
        }

        return end;
    }

    private static bool SegmentsEqual(ReadOnlySpan<char> text, int[] offsets, int first, int second, int points)
    {
        ReadOnlySpan<char> a = text[offsets[first]..offsets[first + points]];
        ReadOnlySpan<char> b = text[offsets[second]..offsets[second + points]];
        return a.SequenceEqual(b);
    }

    private static int SmallestRepeatedUnit(ReadOnlySpan<char> text, int[] offsets, int point, int runEnd)
    {
        for (int unit = 1; point + (2 * unit) <= runEnd; unit++)
        {
            if (SegmentsEqual(text, offsets, point, point + unit, unit))
            {
                return unit;
            }
        }

        return 0;
    }

    private static int LargestRepeatedUnit(ReadOnlySpan<char> text, int[] offsets, int point, int runEnd)
    {
        for (int unit = (runEnd - point) / 2; unit >= 1; unit--)
        {
            if (SegmentsEqual(text, offsets, point, point + unit, unit))
            {
                return unit;
            }
        }

        return 0;
    }

    private static int CountRepetitions(ReadOnlySpan<char> text, int[] offsets, int point, int unit, int runEnd)
    {
        int repetitions = 0;
        int next = point + unit;
        while (next + unit <= runEnd && SegmentsEqual(text, offsets, point, next, unit))
        {
            repetitions++;
            next += unit;
        }

        return repetitions;
    }

    private static int SmallestPeriod(ReadOnlySpan<char> text, int[] offsets, int point, int points)
    {
        for (int unit = 1; 2 * unit <= points; unit++)
        {
            if (points % unit != 0)
            {
                continue;
            }

            bool periodic = true;
            for (int next = point + unit; next < point + points; next += unit)
            {
                if (!SegmentsEqual(text, offsets, point, next, unit))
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

        return points;
    }

    private static void SequenceMatch(ReadOnlySpan<char> password, List<ZxcvbnMatch> output)
    {
        int[] offsets = CodePointOffsets(password);
        int count = offsets.Length - 1;
        if (count <= 1)
        {
            return;
        }

        int i = 0;
        int? lastDelta = null;
        for (int k = 1; k < count; k++)
        {
            int delta = JsText.CodePointAt(password, offsets[k]) - JsText.CodePointAt(password, offsets[k - 1]);
            lastDelta ??= delta;
            if (delta == lastDelta)
            {
                continue;
            }

            int j = k - 1;
            AddSequence(password, offsets, i, j, lastDelta.Value, output);
            i = j;
            lastDelta = delta;
        }

        AddSequence(password, offsets, i, count - 1, lastDelta!.Value, output);
    }

    private static void AddSequence(ReadOnlySpan<char> password, int[] offsets, int i, int j, int delta, List<ZxcvbnMatch> output)
    {
        int absDelta = Math.Abs(delta);
        if ((j - i + 1 > 2 || absDelta == 1) && absDelta is > 0 and <= MaxSequenceDelta)
        {
            int first = offsets[i];
            int last = offsets[j + 1] - 1;
            ReadOnlySpan<char> token = password[first..(last + 1)];
            ZxcvbnSequenceName name;
            int space;
            if (All(token, IsSequenceLower))
            {
                name = ZxcvbnSequenceName.Lower;
                space = 26;
            }
            else if (All(token, IsSequenceUpper))
            {
                name = ZxcvbnSequenceName.Upper;
                space = 26;
            }
            else if (All(token, char.IsAsciiDigit))
            {
                name = ZxcvbnSequenceName.Digits;
                space = 10;
            }
            else
            {
                name = ZxcvbnSequenceName.Unicode;
                space = 26;
            }

            output.Add(new ZxcvbnMatch(ZxcvbnPattern.Sequence, first, last)
            {
                SequenceName = name,
                SequenceSpace = space,
                Ascending = delta > 0,
            });
        }
    }

    private static bool IsSequenceLower(char c) => c is (>= 'a' and <= 'z') or (>= (char)0xDF and <= (char)0xFF);

    private static bool IsSequenceUpper(char c) => c is (>= 'A' and <= 'Z') or (>= (char)0xBF and <= (char)0xDF);

    private static bool All(ReadOnlySpan<char> token, Func<char, bool> predicate)
    {
        foreach (char c in token)
        {
            if (!predicate(c))
            {
                return false;
            }
        }

        return token.Length > 0;
    }

    private static void RegexMatch(ReadOnlySpan<char> password, List<ZxcvbnMatch> output)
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

    private static bool IsRecentYear(ReadOnlySpan<char> s) =>
        char.IsAsciiDigit(s[2]) && char.IsAsciiDigit(s[3]) && ((s[0] == '1' && s[1] == '9') || (s[0] == '2' && s[1] == '0'));

    private static int ParseDigits(ReadOnlySpan<char> digits)
    {
        int value = 0;
        foreach (char c in digits)
        {
            value = (value * 10) + (c - '0');
        }

        return value;
    }

    private static void SeparatorMatch(ReadOnlySpan<char> password, List<ZxcvbnMatch> output)
    {
        ReadOnlySpan<char> candidates = " ,;:|/\\_.-";
        Span<int> counts = stackalloc int[candidates.Length];
        Span<int> firstSeen = stackalloc int[candidates.Length];
        firstSeen.Fill(int.MaxValue);
        for (int k = 0; k < password.Length; k++)
        {
            int index = candidates.IndexOf(password[k]);
            if (index >= 0)
            {
                counts[index]++;
                firstSeen[index] = Math.Min(firstSeen[index], k);
            }
        }

        int best = -1;
        for (int c = 0; c < candidates.Length; c++)
        {
            if (counts[c] >= 2 && (best < 0 || counts[c] > counts[best] || (counts[c] == counts[best] && firstSeen[c] < firstSeen[best])))
            {
                best = c;
            }
        }

        if (best < 0)
        {
            return;
        }

        char separator = candidates[best];
        for (int k = 1; k < password.Length; k++)
        {
            if (password[k] == separator
                && password[k - 1] != separator
                && password[k - 1] != '\n'
                && (k + 1 == password.Length || password[k + 1] != separator))
            {
                output.Add(new ZxcvbnMatch(ZxcvbnPattern.Separator, k, k) { Separator = separator });
            }
        }
    }

    private static bool IsJavaScriptWhitespace(char c) => c switch
    {
        '\t' or '\n' or '\v' or '\f' or '\r' or ' ' => true,
        (char)0x00A0 or (char)0x1680 or (char)0x2028 or (char)0x2029 or (char)0x202F or (char)0x205F or (char)0x3000 or (char)0xFEFF => true,
        >= (char)0x2000 and <= (char)0x200A => true,
        _ => false,
    };

    private static bool IsDateSeparator(char c) => c is '/' or '\\' or '_' or '.' or '-' || IsJavaScriptWhitespace(c);

    private static void DateMatch(ReadOnlySpan<char> password, int referenceYear, List<ZxcvbnMatch> output)
    {
        var matches = new List<ZxcvbnMatch>();
        int n = password.Length;
        Span<int> ints = stackalloc int[3];

        for (int i = 0; i <= Math.Abs(n - 4); i++)
        {
            for (int j = i + 3; j <= i + 7; j++)
            {
                if (j >= n)
                {
                    break;
                }

                ReadOnlySpan<char> token = password.Slice(i, j - i + 1);
                if (!All(token, char.IsAsciiDigit))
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

                if (hasCandidate)
                {
                    matches.Add(new ZxcvbnMatch(ZxcvbnPattern.Date, i, j)
                    {
                        Year = best.Year,
                        Month = best.Month,
                        Day = best.Day,
                    });
                }
            }
        }

        for (int i = 0; i <= Math.Abs(n - 6); i++)
        {
            for (int j = i + 5; j <= i + 9; j++)
            {
                if (j >= n)
                {
                    break;
                }

                ReadOnlySpan<char> token = password.Slice(i, j - i + 1);
                if (TryParseSeparatedDate(token, ints, out char separator) && MapIntsToDmy(ints) is { } dmy)
                {
                    matches.Add(new ZxcvbnMatch(ZxcvbnPattern.Date, i, j)
                    {
                        Separator = separator,
                        Year = dmy.Year,
                        Month = dmy.Month,
                        Day = dmy.Day,
                    });
                }
            }
        }

        ZxcvbnMatch[] sorted = [.. matches.OrderBy(m => m.I).ThenByDescending(m => m.J)];
        int maxJ = -1;
        foreach (ZxcvbnMatch match in sorted)
        {
            if (match.J > maxJ)
            {
                output.Add(match);
                maxJ = match.J;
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
        if (last.Length is < 1 or > 4 || !All(last, char.IsAsciiDigit))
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
                return (year > 50 ? year + 1900 : year + 2000, dm.Month, dm.Day);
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
}
