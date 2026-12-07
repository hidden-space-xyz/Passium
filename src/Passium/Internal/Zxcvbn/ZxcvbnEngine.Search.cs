namespace Passium.Internal.Zxcvbn;

internal sealed record ScoredSequence(double Guesses, IReadOnlyList<ZxcvbnMatch> Sequence);

internal sealed partial class ZxcvbnEngine
{
    private const double MinGuessesBeforeGrowingSequence = 10000;
    private const double BoundTolerance = 1e-9;

    internal ScoredSequence MostGuessableMatchSequence(ReadOnlySpan<char> password, List<ZxcvbnMatch> matches, AnalysisContext context, bool excludeAdditive)
    {
        int n = password.Length;
        if (n == 0)
        {
            return new ScoredSequence(1, []);
        }

        ZxcvbnMatch[] ordered = OrderByEnd(matches, n);
        var search = new SequenceSearch(password, excludeAdditive);
        int next = 0;
        for (int k = 0; k < n; k++)
        {
            search.Begin(k);
            while (next < ordered.Length && ordered[next].J == k)
            {
                ZxcvbnMatch match = ordered[next++];
                search.AddMatch(match, EstimateGuesses(match, password, context));
            }

            search.AddBruteforce(k);
            if (k + 1 < n)
            {
                search.BoundStart(k + 1);
            }
        }

        int length = search.BestLength(n - 1);
        var sequence = new List<ZxcvbnMatch>(length);
        int end = n - 1;
        int l = length;
        while (end >= 0)
        {
            ZxcvbnMatch match = search.GetMatch(end, l) ?? new ZxcvbnMatch(ZxcvbnPattern.Bruteforce, search.GetStart(end, l), end);
            _ = EstimateGuesses(match, password, context);
            sequence.Add(match);
            end = match.I - 1;
            l--;
        }

        sequence.Reverse();
        return new ScoredSequence(search.GetTotal(n - 1, length), sequence);
    }

    private static ZxcvbnMatch[] OrderByEnd(List<ZxcvbnMatch> matches, int n)
    {
        var items = matches.ToArray();
        long[] keys = new long[items.Length];
        for (int k = 0; k < items.Length; k++)
        {
            keys[k] = ((((long)items[k].J * (n + 1)) + items[k].I) * items.Length) + k;
        }

        Array.Sort(keys, items);
        return items;
    }

    private sealed class SequenceSearch
    {
        private readonly bool _excludeAdditive;
        private readonly double[] _factorials;
        private readonly double[] _additivePenalties;
        private readonly double[] _bruteforce;
        private readonly int[] _characterCounts;
        private readonly Row[] _rows;
        private readonly double[] _bestUpTo;
        private readonly double[] _startBounds;
        private readonly int[][] _startLengths;
        private int _end;

        public SequenceSearch(ReadOnlySpan<char> password, bool excludeAdditive)
        {
            int n = password.Length;
            _excludeAdditive = excludeAdditive;
            _factorials = new double[n + 2];
            _additivePenalties = new double[n + 2];
            _bruteforce = new double[n + 2];
            _factorials[0] = 1;
            _additivePenalties[0] = 1;
            _bruteforce[0] = BruteforceGuesses(0);
            for (int k = 1; k <= n + 1; k++)
            {
                _factorials[k] = ZxcvbnMath.Factorial(k);
                _additivePenalties[k] = Math.Pow(MinGuessesBeforeGrowingSequence, k - 1);
                _bruteforce[k] = BruteforceGuesses(k);
            }

            _characterCounts = new int[n + 1];
            for (int k = 0; k < n; k++)
            {
                bool pairedLow = k > 0 && JsText.IsPairAt(password, k - 1);
                _characterCounts[k + 1] = _characterCounts[k] + (pairedLow ? 0 : 1);
            }

            _rows = new Row[n];
            for (int k = 0; k < n; k++)
            {
                _rows[k] = new Row();
            }

            _bestUpTo = new double[n + 2];
            _startBounds = new double[n];
            _startLengths = new int[n][];
        }

        public void Begin(int end)
        {
            _end = end;
            _bestUpTo.AsSpan(0, end + 2).Fill(double.PositiveInfinity);
        }

        public void AddMatch(ZxcvbnMatch match, double guesses)
        {
            if (match.I > 0)
            {
                Row previous = _rows[match.I - 1];
                for (int l = 1; l < previous.Count; l++)
                {
                    if (previous.Defined[l])
                    {
                        Update(match, match.I, guesses, l + 1);
                    }
                }
            }
            else
            {
                Update(match, 0, guesses, 1);
            }
        }

        public void AddBruteforce(int end)
        {
            Update(null, 0, _bruteforce[CountCharacters(0, end)], 1);
            double skipFrom = Math.Log10(_bestUpTo[2]) - _characterCounts[end + 1] + BoundTolerance;
            for (int i = 1; i <= end; i++)
            {
                if (_startBounds[i] >= skipFrom)
                {
                    continue;
                }

                double guesses = _bruteforce[CountCharacters(i, end)];
                foreach (int l in _startLengths[i])
                {
                    Update(null, i, guesses, l + 1);
                }
            }
        }

        public void BoundStart(int i)
        {
            Row previous = _rows[i - 1];
            var lengths = new List<int>();
            double bound = double.PositiveInfinity;
            for (int l = 1; l < previous.Count; l++)
            {
                if (previous.Defined[l] && previous.Matches[l] is not null)
                {
                    lengths.Add(l);
                    bound = Math.Min(bound, Math.Log10(_factorials[l + 1] * previous.Pi[l]));
                }
            }

            _startBounds[i] = bound - _characterCounts[i];
            _startLengths[i] = [.. lengths];
        }

        public int BestLength(int end)
        {
            Row row = _rows[end];
            int best = 0;
            double fewest = double.PositiveInfinity;
            for (int l = 1; l < row.Count; l++)
            {
                if (row.Defined[l] && row.Total[l] < fewest)
                {
                    best = l;
                    fewest = row.Total[l];
                }
            }

            return best;
        }

        public ZxcvbnMatch? GetMatch(int end, int l) => _rows[end].Matches[l];

        public int GetStart(int end, int l) => _rows[end].Starts[l];

        public double GetTotal(int end, int l) => _rows[end].Total[l];

        private int CountCharacters(int i, int j)
        {
            int count = _characterCounts[j + 1] - _characterCounts[i];
            return _characterCounts[i + 1] == _characterCounts[i] ? count + 1 : count;
        }

        private void Update(ZxcvbnMatch? match, int i, double guesses, int l)
        {
            double pi = guesses;
            if (l > 1)
            {
                pi *= _rows[i - 1].Pi[l - 1];
            }

            double total = _factorials[l] * pi;
            if (!_excludeAdditive)
            {
                total += _additivePenalties[l];
            }

            Row row = _rows[_end];
            if (double.IsPositiveInfinity(total))
            {
                int longest = Math.Min(l, row.Count - 1);
                for (int length = 1; length <= longest; length++)
                {
                    if (row.Defined[length])
                    {
                        return;
                    }
                }
            }
            else if (_bestUpTo[l] <= total)
            {
                return;
            }

            for (int length = l; length <= _end + 1 && _bestUpTo[length] > total; length++)
            {
                _bestUpTo[length] = total;
            }

            row.Set(l, match, i, pi, total);
        }
    }

    private sealed class Row
    {
        public ZxcvbnMatch?[] Matches { get; private set; } = new ZxcvbnMatch?[4];

        public int[] Starts { get; private set; } = new int[4];

        public double[] Pi { get; private set; } = new double[4];

        public double[] Total { get; private set; } = new double[4];

        public bool[] Defined { get; private set; } = new bool[4];

        public int Count { get; private set; }

        public void Set(int l, ZxcvbnMatch? match, int start, double pi, double total)
        {
            if (l >= Defined.Length)
            {
                int capacity = Math.Max(Defined.Length * 2, l + 1);
                Matches = Grow(Matches, capacity);
                Starts = Grow(Starts, capacity);
                Pi = Grow(Pi, capacity);
                Total = Grow(Total, capacity);
                Defined = Grow(Defined, capacity);
            }

            Matches[l] = match;
            Starts[l] = start;
            Pi[l] = pi;
            Total[l] = total;
            Defined[l] = true;
            Count = Math.Max(Count, l + 1);
        }

        private static T[] Grow<T>(T[] items, int capacity)
        {
            var grown = new T[capacity];
            items.CopyTo(grown, 0);
            return grown;
        }
    }
}
