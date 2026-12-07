using System.Text;

namespace Passium.Internal.Markov;

internal sealed class MarkovScorer
{
    private readonly ushort[] _costs;
    private readonly double[] _contextLog2Norm;
    private readonly double _costScale;
    private readonly float[] _log2Guesses;
    private readonly int _gridResolution;

    public MarkovScorer(MarkovModelData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        _costs = data.Costs;
        _costScale = data.CostScale;
        _log2Guesses = data.Log2Guesses;
        _gridResolution = data.GridResolution;
        Order4 = data.Order4;
        Order5 = data.Order5;
        OtherBits = Math.Log2(data.OtherAlphabetSize);
        _contextLog2Norm = new double[MarkovSymbols.Count * MarkovSymbols.Count];
        for (int context = 0; context < _contextLog2Norm.Length; context++)
        {
            double sum = 0;
            int start = context * MarkovSymbols.Count;
            for (int w = 0; w < MarkovSymbols.Count; w++)
            {
                sum += double.Exp2(-_costs[start + w] / _costScale);
            }

            _contextLog2Norm[context] = Math.Log2(sum);
        }
    }

    public double OtherBits { get; }

    public MarkovContextTable Order4 { get; }

    public MarkovContextTable Order5 { get; }

    public double DenseProbability(int h2, int h1, int w) =>
        double.Exp2((-_costs[MarkovSymbols.DenseIndex(h2, h1, w)] / _costScale) - _contextLog2Norm[(h2 * MarkovSymbols.Count) + h1]);

    public double SymbolProbability(int context4, int context5, int h2, int h1, int w)
    {
        double p = DenseProbability(h2, h1, w);
        if (context4 >= 0)
        {
            p = Order4.Probability(context4, w, p);
        }

        if (context5 >= 0)
        {
            p = Order5.Probability(context5, w, p);
        }

        return p;
    }

    public double ComputeBits(ReadOnlySpan<char> text)
    {
        double bits = 0;
        int h4 = MarkovSymbols.Boundary;
        int h3 = MarkovSymbols.Boundary;
        int h2 = MarkovSymbols.Boundary;
        int h1 = MarkovSymbols.Boundary;
        foreach (Rune rune in text.EnumerateRunes())
        {
            int w = MarkovSymbols.FromRune(rune);
            bits += SymbolBits(h4, h3, h2, h1, w);
            h4 = h3;
            h3 = h2;
            h2 = h1;
            h1 = w;
        }

        return bits + SymbolBits(h4, h3, h2, h1, MarkovSymbols.Boundary);
    }

    public double SymbolBits(int h4, int h3, int h2, int h1, int w)
    {
        int context4 = Order4.Find(MarkovSymbols.Key3(h3, h2, h1));
        int context5 = Order5.Find(MarkovSymbols.Key4(h4, h3, h2, h1));
        double bits = -Math.Log2(SymbolProbability(context4, context5, h2, h1, w));
        return w == MarkovSymbols.Other ? bits + OtherBits : bits;
    }

    public double Log2GuessesFromBits(double bits)
    {
        if (double.IsNaN(bits) || bits <= 0)
        {
            return 0;
        }

        double position = bits * _gridResolution;
        int last = _log2Guesses.Length - 1;
        if (position >= last)
        {
            return _log2Guesses[last] + (bits - ((double)last / _gridResolution));
        }

        return _log2Guesses[(int)Math.Floor(position)];
    }
}
