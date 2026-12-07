namespace Passium.Internal.Markov;

internal sealed class MarkovContextTable
{
    private readonly uint[] _keys;
    private readonly int[] _entryStart;
    private readonly byte[] _symbols;
    private static readonly float[] DequantizationTable = BuildDequantizationTable();

    private readonly ushort[] _counts;
    private readonly double[] _totals;

    public MarkovContextTable(uint[] keys, int[] entryStart, byte[] symbols, ushort[] counts)
    {
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(entryStart);
        ArgumentNullException.ThrowIfNull(symbols);
        ArgumentNullException.ThrowIfNull(counts);
        if (entryStart.Length != keys.Length + 1 || entryStart[0] != 0 || entryStart[^1] != symbols.Length || symbols.Length != counts.Length)
        {
            throw new InvalidDataException("Markov context table is inconsistent.");
        }

        _totals = new double[keys.Length];
        for (int c = 0; c < keys.Length; c++)
        {
            if (c > 0 && keys[c] <= keys[c - 1])
            {
                throw new InvalidDataException("Markov context keys must be strictly increasing.");
            }

            int start = entryStart[c];
            int end = entryStart[c + 1];
            if (end > symbols.Length)
            {
                throw new InvalidDataException("Markov context table is inconsistent.");
            }

            if (end <= start)
            {
                throw new InvalidDataException("Markov contexts must have at least one continuation.");
            }

            double total = 0;
            for (int e = start; e < end; e++)
            {
                if (symbols[e] >= MarkovSymbols.Count || (e > start && symbols[e] <= symbols[e - 1]) || counts[e] == 0)
                {
                    throw new InvalidDataException("Markov continuation entries are invalid.");
                }

                total += DequantizationTable[counts[e]];
            }

            _totals[c] = total;
        }

        _keys = keys;
        _entryStart = entryStart;
        _symbols = symbols;
        _counts = counts;
    }

    public const int CountQuantizationScale = 512;
    public const int CountQuantizationOffset = 32 * CountQuantizationScale;

    public static ushort QuantizeCount(double count)
    {
        if (!double.IsFinite(count) || count <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        double units = Math.Round(Math.Log2(count) * CountQuantizationScale, MidpointRounding.AwayFromZero) + CountQuantizationOffset;
        return (ushort)Math.Clamp(units, 1, ushort.MaxValue);
    }

    private static float[] BuildDequantizationTable()
    {
        var table = new float[ushort.MaxValue + 1];
        for (int q = 1; q < table.Length; q++)
        {
            table[q] = (float)double.Exp2((q - CountQuantizationOffset) / (double)CountQuantizationScale);
        }

        return table;
    }

    public int ContextCount => _keys.Length;

    public int EntryCount => _symbols.Length;

    public ReadOnlySpan<uint> Keys => _keys;

    public ReadOnlySpan<int> EntryStart => _entryStart;

    public ReadOnlySpan<byte> Symbols => _symbols;

    public ReadOnlySpan<ushort> Counts => _counts;

    public int Find(uint key) => Array.BinarySearch(_keys, key) is var index and >= 0 ? index : -1;

    public double Probability(int context, int symbol, double lowerOrderProbability)
    {
        int start = _entryStart[context];
        int end = _entryStart[context + 1];
        int types = end - start;
        double total = _totals[context];
        int index = Array.BinarySearch(_symbols, start, types, (byte)symbol);
        double count = index >= 0 ? DequantizationTable[_counts[index]] : 0;
        return (count + (types * lowerOrderProbability)) / (total + types);
    }

    public bool TrySampleObserved(int context, double uniform, out int symbol)
    {
        int start = _entryStart[context];
        int end = _entryStart[context + 1];
        int types = end - start;
        double total = _totals[context];
        double target = uniform * (total + types);
        if (target >= total)
        {
            symbol = -1;
            return false;
        }

        double cumulative = 0;
        for (int e = start; e < end; e++)
        {
            cumulative += DequantizationTable[_counts[e]];
            if (target < cumulative)
            {
                symbol = _symbols[e];
                return true;
            }
        }

        symbol = _symbols[end - 1];
        return true;
    }
}
