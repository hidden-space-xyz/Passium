using Passium.Internal.Zxcvbn;

namespace Passium.Tests;

/// <summary>
/// Unit tests for internal zxcvbn engine behaviour that the reference vectors do not pin down: JavaScript whitespace as a
/// date separator, JavaScript-compatible case mapping, the case and l33t estimates, combinatorics and the saturation of
/// very large estimates.
/// </summary>
public sealed class ZxcvbnEngineTests
{
    private const int ReferenceYear = 2026;

    private static readonly ZxcvbnEngine Engine = new(ZxcvbnData.Shared);

    [Fact]
    internal void EngineRejectsMissingData()
    {
        Assert.Throws<ArgumentNullException>(() => new ZxcvbnEngine(null!));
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
    internal void LowercasingFollowsJavaScriptWithoutChangingTheLength()
    {
        string source = string.Concat("A", (char)0x0130, (char)0x00C9, (char)0x03A3, char.ConvertFromUtf32(0x10400), (char)0xD800, "x", (char)0xDC00);
        char[] lower = new char[source.Length];
        JsText.ToLowerSameLength(source, lower);
        string expected = string.Concat("a", "i", (char)0x00E9, (char)0x03C3, char.ConvertFromUtf32(0x10428), (char)0xD800, "x", (char)0xDC00);
        Assert.Equal(expected, new string(lower));

        char[] full = new char[JsText.FullLowerLength(source)];
        Assert.Equal(source.Length + 1, JsText.ToLowerFull(source, full));
        Assert.Equal(string.Concat("ai", (char)0x0307), new string(full, 0, 3));
        char[] plain = new char[3];
        Assert.Equal(3, JsText.ToLowerFull("ABC", plain));
        Assert.Equal("abc", new string(plain));
    }

    [Fact]
    internal void CodePointsCountSurrogatePairsOnce()
    {
        string pair = char.ConvertFromUtf32(0x1F600);
        Assert.Equal(3, JsText.CountCodePoints("a" + pair + "b"));
        Assert.Equal(2, JsText.CountCodePoints(string.Concat((char)0xDC00, (char)0xD800)));
        Assert.Equal(0x1F600, JsText.CodePointAt(pair, 0));
        Assert.Equal(0xDE00, JsText.CodePointAt(pair, 1));
        Assert.Equal(2, JsText.CodePointLength(pair, 0));
        Assert.Equal(1, JsText.CodePointLength(pair, 1));
    }

    [Theory]
    [InlineData(0x0041, true)]
    [InlineData(0x00C9, true)]
    [InlineData(0x0130, true)]
    [InlineData(0x0061, false)]
    [InlineData(0x0031, false)]
    [InlineData(0x01C5, false)]
    [InlineData(0x1F88, false)]
    [InlineData(0x1F9A, false)]
    [InlineData(0x1FAF, false)]
    [InlineData(0x1FBC, false)]
    [InlineData(0x1FCC, false)]
    [InlineData(0x1FFC, false)]
    [InlineData(0xD800, false)]
    internal void SingleUppercaseGapsFollowJavaScriptCaseMapping(int code, bool expected)
    {
        Assert.Equal(expected, JsText.IsSingleUppercase(((char)code).ToString()));
    }

    [Fact]
    internal void SingleUppercaseGapsAreOneCharacterLong()
    {
        Assert.False(JsText.IsSingleUppercase(string.Empty));
        Assert.False(JsText.IsSingleUppercase("AB"));
    }

    [Theory]
    [InlineData("password", 1)]
    [InlineData("1234", 1)]
    [InlineData("Password", 2)]
    [InlineData("passworD", 2)]
    [InlineData("PASSWORD", 2)]
    [InlineData("P4SSW0RD", 2)]
    [InlineData("PaSsword", 36)]
    [InlineData("pAsSwOrD", 162)]
    internal void UppercaseVariationsFollowTheCapitalizationScheme(string word, double expected)
    {
        Assert.Equal(expected, ZxcvbnEngine.UppercaseVariations(word));
    }

    [Fact]
    internal void UppercaseVariationsCountLatin1LettersLikeTheReference()
    {
        Assert.Equal(2, ZxcvbnEngine.UppercaseVariations(string.Concat((char)0x00C9, "cole")));
        Assert.Equal(1, ZxcvbnEngine.UppercaseVariations(string.Concat("caf", (char)0x00E9, (char)0x00DF)));
        Assert.Equal(1, ZxcvbnEngine.UppercaseVariations(string.Concat((char)0x0100, "bc")));
        Assert.True(ZxcvbnEngine.IsCaseLetter((char)0x00D7));
        Assert.False(ZxcvbnEngine.IsCaseLetter((char)0x00F7));
        Assert.False(ZxcvbnEngine.IsCaseLetter((char)0x00FF));
        Assert.True(ZxcvbnEngine.IsCaseUpper((char)0x00DF));
        Assert.True(ZxcvbnEngine.IsCaseLower((char)0x00DF));
    }

    [Fact]
    internal void CapitalIWithDotIsExpandedForL33tEstimates()
    {
        ZxcvbnAnalysis analysis = Engine.Analyze(string.Concat((char)0x0130, "l0v", (char)0x0130, "ng"), ReferenceYear);
        Assert.True(analysis.Guesses > 0);
        Assert.NotEmpty(analysis.Sequence);
    }

    [Fact]
    internal void VeryLongUnmatchedInputsSaturateInsteadOfOverflowing()
    {
        string password = string.Concat(Enumerable.Range(0, 320).Select(k => (char)(0xA000 + (k * 7 % 1165))));
        ZxcvbnAnalysis analysis = Engine.Analyze(password, ReferenceYear);

        Assert.Equal(double.MaxValue, analysis.Guesses);
        Assert.True(double.IsFinite(analysis.GuessesLog10));
        Assert.Equal(PasswordStrength.VeryStrong, analysis.Score);
        ZxcvbnMatch match = Assert.Single(analysis.Sequence);
        Assert.Equal(ZxcvbnPattern.Bruteforce, match.Pattern);
        Assert.Equal(password.Length, match.Length);
    }

    [Fact]
    internal void EmptyPasswordsTakeOneGuess()
    {
        ZxcvbnAnalysis analysis = Engine.Analyze(string.Empty, ReferenceYear);
        Assert.Equal(1, analysis.Guesses);
        Assert.Equal(0, analysis.GuessesLog10);
        Assert.Empty(analysis.Sequence);
    }

    [Theory]
    [InlineData("desarrollador")]
    [InlineData("contrasena")]
    [InlineData("passwort")]
    [InlineData("motdepasse")]
    [InlineData("wachtwoord")]
    [InlineData("salasana")]
    internal void WordsOfEveryLanguageAreDictionaryMatches(string password)
    {
        ZxcvbnAnalysis analysis = Engine.Analyze(password, ReferenceYear);
        Assert.True(analysis.Score <= PasswordStrength.Weak, password);
        Assert.Contains(analysis.Sequence, m => m.Pattern == ZxcvbnPattern.Dictionary);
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
        Assert.Equal(0, ZxcvbnMath.Log10(0));
        Assert.Equal(51, ZxcvbnEngine.BruteforceGuesses(0));
        Assert.Equal(11, ZxcvbnEngine.BruteforceGuesses(1));
        Assert.Equal(double.MaxValue, ZxcvbnEngine.BruteforceGuesses(400));
    }

    private static List<ZxcvbnMatch> WholeDateMatches(string password) =>
        [.. Engine.Omnimatch(password, new ZxcvbnEngine.AnalysisContext(ReferenceYear))
            .Where(m => m.Pattern == ZxcvbnPattern.Date && m.I == 0 && m.J == password.Length - 1)];
}
