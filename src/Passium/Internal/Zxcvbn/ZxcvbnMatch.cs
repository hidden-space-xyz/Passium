namespace Passium.Internal.Zxcvbn;

internal enum ZxcvbnPattern : byte
{
    Dictionary,
    Spatial,
    Repeat,
    Sequence,
    Regex,
    Date,
    Bruteforce,
}

internal enum ZxcvbnSequenceName : byte
{
    Lower,
    Upper,
    Digits,
    Unicode,
}

internal readonly record struct L33tSubstitution(char Substituted, char Letter);

internal sealed class ZxcvbnMatch
{
    public ZxcvbnMatch(ZxcvbnPattern pattern, int i, int j)
    {
        Pattern = pattern;
        I = i;
        J = j;
    }

    public ZxcvbnPattern Pattern { get; }

    public int I { get; set; }

    public int J { get; set; }

    public int Length => J - I + 1;

    public int Order { get; set; }

    public bool HasGuesses { get; private set; }

    public double Guesses { get; private set; }

    public double GuessesLog10 { get; private set; }

    public int DictionaryIndex { get; init; }

    public int Rank { get; init; }

    public bool Reversed { get; set; }

    public bool L33t { get; set; }

    public IReadOnlyList<L33tSubstitution> Substitutions { get; set; } = [];

    public double BaseGuesses { get; set; }

    public double UppercaseVariations { get; set; }

    public double L33tVariations { get; set; }

    public int GraphIndex { get; init; }

    public int Turns { get; init; }

    public int ShiftedCount { get; init; }

    public int BaseLength { get; init; }

    public int RepeatCount { get; init; }

    public IReadOnlyList<ZxcvbnMatch> BaseMatches { get; init; } = [];

    public ZxcvbnSequenceName SequenceName { get; init; }

    public int SequenceSpace { get; init; }

    public bool Ascending { get; init; }

    public char Separator { get; init; }

    public int Year { get; init; }

    public int Month { get; init; }

    public int Day { get; init; }

    public void SetGuesses(double guesses)
    {
        Guesses = guesses;
        GuessesLog10 = ZxcvbnMath.Log10(guesses);
        HasGuesses = true;
    }
}
