using Passium.Internal.Zxcvbn;

namespace Passium.Tests;

/// <summary>
/// Unit tests for internal zxcvbn engine behaviour that the reference vectors do not reach: user input tries,
/// JavaScript whitespace as a date separator, case helpers, trie edge cases, combinatorics and the saturation of
/// very large estimates.
/// </summary>
public sealed class ZxcvbnEngineTests
{
    private const int ReferenceYear = 2026;

    private static readonly ZxcvbnEngine Engine = new(ZxcvbnData.Shared, [], RecentYearPattern.Extended);

    [Fact]
    internal void EmptyUserInputsProduceNoTrie()
    {
        Assert.Null(Engine.BuildUserInputs([]));
        Assert.Null(Engine.BuildUserInputs(["", ""]));
        Assert.Throws<ArgumentNullException>(() => Engine.BuildUserInputs(null!));

        RankedTrie? trie = Engine.BuildUserInputs(["", "alice"]);
        Assert.NotNull(trie);
        Assert.True(trie.TryGetFirstEntry("alice", out TrieEntry entry));
        Assert.Equal(new TrieEntry(Engine.UserInputsDictionaryIndex, 2), entry);
        Assert.Equal(ZxcvbnEngine.UserInputsDictionaryName, Engine.GetDictionaryName(Engine.UserInputsDictionaryIndex));
        Assert.Equal("passwords", Engine.GetDictionaryName(0));
    }

    [Fact]
    internal void EngineRejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new ZxcvbnEngine(null!, [], RecentYearPattern.Legacy));
        Assert.Throws<ArgumentNullException>(() => new ZxcvbnEngine(ZxcvbnData.Shared, null!, RecentYearPattern.Legacy));
    }

    [Theory]
    [InlineData('\t')]
    [InlineData('\n')]
    [InlineData('\r')]
    [InlineData('\v')]
    [InlineData('\f')]
    [InlineData(' ')]
    [InlineData((char)0x00A0)]
    [InlineData((char)0x1680)]
    [InlineData((char)0x2000)]
    [InlineData((char)0x2005)]
    [InlineData((char)0x200A)]
    [InlineData((char)0x2028)]
    [InlineData((char)0x2029)]
    [InlineData((char)0x202F)]
    [InlineData((char)0x205F)]
    [InlineData((char)0x3000)]
    [InlineData((char)0xFEFF)]
    internal void JavaScriptWhitespaceSeparatesDates(char separator)
    {
        string password = "13" + separator + "03" + separator + "1997";
        ZxcvbnMatch date = Assert.Single(WholeDateMatches(password));
        Assert.Equal(separator, date.Separator);
        Assert.Equal((1997, 3, 13), (date.Year, date.Month, date.Day));
    }

    [Theory]
    [InlineData((char)0x0085)]
    [InlineData((char)0x180E)]
    [InlineData((char)0x200B)]
    [InlineData((char)0x2060)]
    [InlineData((char)0x3001)]
    [InlineData((char)0xFF0D)]
    [InlineData('+')]
    [InlineData('a')]
    internal void OtherCharactersDoNotSeparateDates(char separator)
    {
        string password = "13" + separator + "03" + separator + "1997";
        Assert.Empty(WholeDateMatches(password));
    }

    [Fact]
    internal void MixedSeparatorsDoNotFormADate()
    {
        Assert.Empty(WholeDateMatches("13-03" + (char)0x3000 + "1997"));
        Assert.Single(WholeDateMatches("13" + (char)0x3000 + "03" + (char)0x3000 + "1997"));
    }

    [Fact]
    internal void CaseHelpersRequireAtLeastOneCharacter()
    {
        Assert.False(ZxcvbnEngine.IsAllUpper(""));
        Assert.False(ZxcvbnEngine.IsAllLower(""));
        Assert.True(ZxcvbnEngine.IsAllUpper("ABC1"));
        Assert.True(ZxcvbnEngine.IsAllLower("abc1"));
        Assert.False(ZxcvbnEngine.IsAllUpper("AbC"));
        Assert.False(ZxcvbnEngine.IsAllLower("aBc"));
        Assert.False(ZxcvbnEngine.IsStartUpper("A"));
        Assert.True(ZxcvbnEngine.IsStartUpper("Abc"));
        Assert.False(ZxcvbnEngine.IsEndUpper("c"));
        Assert.True(ZxcvbnEngine.IsEndUpper("abC"));
    }

    [Fact]
    internal void VeryLongUnmatchedInputsSaturateInsteadOfOverflowing()
    {
        string password = string.Concat(Enumerable.Range(0, 320).Select(k => (char)(0x4E00 + (k * 7919 % 20000))));
        ZxcvbnAnalysis analysis = Engine.Analyze(password, null, ReferenceYear);

        Assert.Equal(double.MaxValue, analysis.Guesses);
        Assert.True(double.IsFinite(analysis.GuessesLog10));
        Assert.Equal(PasswordScore.VeryStrong, analysis.Score);
        ZxcvbnMatch match = Assert.Single(analysis.Sequence);
        Assert.Equal(ZxcvbnPattern.Bruteforce, match.Pattern);
        Assert.Equal(password.Length, match.Length);
    }

    [Fact]
    internal void TrieLookupsOfPrefixesAndEmptyWordsFindNothing()
    {
        RankedTrie trie = RankedTrie.Build([["alphabet", "ñandú"]], 0);
        Assert.False(trie.IsEmpty);
        Assert.False(trie.TryGetFirstEntry("", out _));
        Assert.False(trie.TryGetFirstEntry("alpha", out _));
        Assert.False(trie.TryGetFirstEntry("alphabets", out _));
        Assert.True(trie.TryGetFirstEntry("ñandú", out TrieEntry entry));
        Assert.Equal(new TrieEntry(0, 2), entry);
        Assert.Equal(RankedTrie.NotFound, trie.FindChild(0, 'ò'));
        Assert.Equal(8, trie.MaxWordLength);

        Assert.True(RankedTrie.Build([[""]], 0).IsEmpty);
        Assert.True(RankedTrie.Build([], 0).IsEmpty);
        Assert.Throws<ArgumentNullException>(() => RankedTrie.Build(null!, 0));
    }

    [Fact]
    internal void CombinatoricsHandleDegenerateArguments()
    {
        Assert.Equal(0, ZxcvbnMath.NCk(2, 3));
        Assert.Equal(1, ZxcvbnMath.NCk(5, 0));
        Assert.Equal(10, ZxcvbnMath.NCk(5, 2));
        Assert.Equal(1, ZxcvbnMath.Factorial(0));
        Assert.Equal(1, ZxcvbnMath.Factorial(1));
        Assert.Equal(120, ZxcvbnMath.Factorial(5));
        Assert.Equal(3, ZxcvbnMath.Log10(1000), 12);
    }

    private static List<ZxcvbnMatch> WholeDateMatches(string password) =>
        [.. Engine.Omnimatch(password, new ZxcvbnEngine.AnalysisContext(null, ReferenceYear))
            .Where(m => m.Pattern == ZxcvbnPattern.Date && m.I == 0 && m.J == password.Length - 1)];
}
