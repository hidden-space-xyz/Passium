namespace Passium;

/// <summary>Kind of pattern detected by the zxcvbn estimator.</summary>
public enum PatternKind
{
    /// <summary>A word from a ranked dictionary, possibly reversed, capitalized or with l33t substitutions.</summary>
    Dictionary = 0,

    /// <summary>A walk over adjacent keys of a keyboard or keypad layout.</summary>
    Spatial = 1,

    /// <summary>A repeated character or group of characters.</summary>
    Repeat = 2,

    /// <summary>A sequence of characters with a constant code point step, such as "abc" or "9753".</summary>
    Sequence = 3,

    /// <summary>A recent year.</summary>
    RecentYear = 4,

    /// <summary>A date, with or without separators.</summary>
    Date = 5,

    /// <summary>Characters not covered by any other pattern.</summary>
    Bruteforce = 6,
}

/// <summary>
/// One element of the minimum-guess pattern sequence found by the zxcvbn estimator. Properties marked as sensitive
/// are only populated with <see cref="MatchDetailLevel.Full"/>. Even without them, positions and pattern kinds are derived
/// from the password and must not be logged.
/// </summary>
public sealed class PatternMatch
{
    internal PatternMatch()
    {
    }

    /// <summary>Gets the pattern kind.</summary>
    public PatternKind Kind { get; internal init; }

    /// <summary>Gets the index of the first UTF-16 code unit of the match in the analysed password.</summary>
    public int Start { get; internal init; }

    /// <summary>Gets the number of UTF-16 code units covered by the match.</summary>
    public int Length { get; internal init; }

    /// <summary>Gets the estimated number of guesses for this match. Sensitive, because for dictionary words it reveals the rank.</summary>
    public double? Guesses { get; internal init; }

    /// <summary>Gets the base-10 logarithm of <see cref="Guesses"/>. Sensitive.</summary>
    public double? GuessesLog10 { get; internal init; }

    /// <summary>Gets the dictionary name for dictionary matches.</summary>
    public string? DictionaryName { get; internal init; }

    /// <summary>Gets a value indicating whether a dictionary word was found reversed.</summary>
    public bool IsReversed { get; internal init; }

    /// <summary>Gets a value indicating whether a dictionary word was found with l33t substitutions.</summary>
    public bool IsL33t { get; internal init; }

    /// <summary>Gets the keyboard or keypad layout name for spatial matches.</summary>
    public string? Graph { get; internal init; }

    /// <summary>Gets the number of direction changes for spatial matches.</summary>
    public int Turns { get; internal init; }

    /// <summary>Gets the number of shifted keys for spatial matches.</summary>
    public int ShiftedCount { get; internal init; }

    /// <summary>Gets the number of repetitions for repeat matches.</summary>
    public int RepeatCount { get; internal init; }

    /// <summary>Gets the patterns found in the repeated unit for repeat matches.</summary>
    public IReadOnlyList<PatternMatch> BaseMatches { get; internal init; } = [];

    /// <summary>Gets the alphabet of sequence matches: lower, upper, digits or unicode.</summary>
    public string? SequenceName { get; internal init; }

    /// <summary>Gets a value indicating whether a sequence is ascending.</summary>
    public bool IsAscending { get; internal init; }

    /// <summary>Gets a value indicating whether a date uses separators.</summary>
    public bool HasSeparator { get; internal init; }

    /// <summary>Gets the matched part of the password. Sensitive.</summary>
    public string? Token { get; internal init; }

    /// <summary>Gets the dictionary word that was matched. Sensitive.</summary>
    public string? MatchedWord { get; internal init; }

    /// <summary>Gets the rank of the word in its dictionary. Sensitive, because it identifies the word.</summary>
    public int? Rank { get; internal init; }

    /// <summary>Gets the l33t substitutions as "substituted -&gt; letter" pairs. Sensitive.</summary>
    public IReadOnlyList<string> Substitutions { get; internal init; } = [];

    /// <summary>Gets the repeated unit for repeat matches. Sensitive.</summary>
    public string? BaseToken { get; internal init; }

    /// <summary>Gets the year of date and recent-year matches. Sensitive.</summary>
    public int? Year { get; internal init; }

    /// <summary>Gets the month of date matches. Sensitive.</summary>
    public int? Month { get; internal init; }

    /// <summary>Gets the day of date matches. Sensitive.</summary>
    public int? Day { get; internal init; }

    /// <summary>Gets the separator of date matches. Sensitive.</summary>
    public string? Separator { get; internal init; }

    /// <summary>Returns the pattern kind and position only, never password fragments or guess estimates.</summary>
    /// <returns>The pattern kind and position.</returns>
    public override string ToString() =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Kind} [{Start}, {Start + Length})");
}
