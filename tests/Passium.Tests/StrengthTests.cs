using Passium.Internal;
using Passium.Internal.Text;
using Passium.Internal.Zxcvbn;

namespace Passium.Tests;

/// <summary>
/// Unit tests for <see cref="PasswordToolkit.MeasureStrength(ReadOnlySpan{char}, ReadOnlySpan{string})"/>: grades and entropy, Unicode and
/// keyboard-layout forms, input limits and result secrecy.
/// </summary>
public sealed class StrengthTests
{
    private const int ReferenceYear = 2026;

    [Theory]
    [InlineData("")]
    [InlineData("password")]
    [InlineData("123456")]
    [InlineData("qwerty")]
    [InlineData("iloveyou")]
    [InlineData("P@ssw0rd")]
    [InlineData("abcdefghijklmnopqrstuvwxyz")]
    [InlineData("aaaaaaaaaaaaaaaaaaaa")]
    [InlineData("1qaz2wsx3edc")]
    internal void CommonPatternsAreWeak(string password)
    {
        PasswordStrengthResult result = Measure(password);

        Assert.True(result.Strength <= PasswordStrength.Weak, $"{password}: {result}");
        Assert.True(result.EntropyBits < 20, $"{password}: {result.EntropyBits}");
    }

    [Theory]
    [InlineData("Wq8#vL2!pZ7@kR4$xN1&")]
    [InlineData("glacier-tumbleweed-oxidize-pancreas-violin")]
    [InlineData("Gx7$Mq2!Zr9@Lk4#")]
    internal void HighEntropyPasswordsAreVeryStrong(string password)
    {
        PasswordStrengthResult result = Measure(password);

        Assert.Equal(PasswordStrength.VeryStrong, result.Strength);
        Assert.True(result.EntropyBits > Math.Log2(1e10), $"{result.EntropyBits}");
    }

    [Fact]
    internal void EstimateMatchesTheZxcvbnEngine()
    {
        const string Password = "Tr0ub4dor&3";
        ZxcvbnAnalysis zxcvbn = new ZxcvbnEngine(ZxcvbnData.Shared).Analyze(Password, ReferenceYear);

        Assert.Equal(Math.Log2(zxcvbn.Guesses), Measure(Password).EntropyBits, 12);
        Assert.Equal(zxcvbn.Score, Measure(Password).Strength);
    }

    [Theory]
    [InlineData("desarrollador")]
    [InlineData("Entwickler")]
    [InlineData("développeur")]
    [InlineData("sviluppatore")]
    [InlineData("desenvolvedor")]
    [InlineData("ontwikkelaar")]
    [InlineData("programista")]
    [InlineData("kehittäjä")]
    [InlineData("udvikler")]
    [InlineData("vývojář")]
    internal void SingleWordsOfSupportedLanguagesAreWeak(string password)
    {
        Assert.Equal(PasswordStrength.Weak, Measure(password).Strength);
    }

    [Fact]
    internal void StrengthAndEntropyAgree()
    {
        string[] passwords = ["", "a", "password", "Tr0ub4dor&3", "kq7rT2mp", "Gx7$Mq2!Zr9@Lk4#", new string('x', PasswordToolkit.MaxLength)];
        foreach (string password in passwords)
        {
            PasswordStrengthResult result = Measure(password);
            Assert.Equal(ZxcvbnMath.GuessesToScore(double.Exp2(result.EntropyBits)), result.Strength);
            Assert.True(result.EntropyBits >= 0);
        }
    }

    [Fact]
    internal void EmptyPasswordsHaveNoEntropy()
    {
        PasswordStrengthResult result = Measure(string.Empty);

        Assert.Equal(PasswordStrength.VeryWeak, result.Strength);
        Assert.Equal(0, result.EntropyBits);
    }

    [Fact]
    internal void CyrillicAndGreekKeyboardWalksAreDetected()
    {
        Assert.True(Measure("йцукенгшщзхъфыв").Strength <= PasswordStrength.Fair);
        Assert.True(Measure("ςερτυθιοπ").Strength <= PasswordStrength.Weak);
        Assert.True(Measure("пароль").Strength <= PasswordStrength.Weak);
    }

    [Fact]
    internal void CompatibilityFormDefeatsFullWidthLookalikes()
    {
        string fullWidth = string.Concat("password".Select(c => (char)(c - 'a' + 0xFF41)));

        Assert.Equal(PasswordStrength.VeryWeak, Measure(fullWidth).Strength);
    }

    [Theory]
    [InlineData("contraseña", "contrasena")]
    [InlineData("corazón", "corazon")]
    [InlineData("josé1985", "jose1985")]
    [InlineData("mamá1234", "mama1234")]
    [InlineData("Straße", "Strasse")]
    [InlineData("ｃｏｎｔｒａｓｅñａ", "contrasena")]
    internal void LatinDiacriticsDoNotHideDictionaryWords(string accented, string plain)
    {
        Assert.True(Measure(accented).EntropyBits <= Measure(plain).EntropyBits);
    }

    [Fact]
    internal void CommonPasswordsWithDiacriticsAreNotOverrated()
    {
        Assert.True(Measure("contraseña").Strength <= PasswordStrength.Weak);
        Assert.True(Measure("contraseña2024").Strength <= PasswordStrength.Fair);
        Assert.True(Measure("corazón").Strength <= PasswordStrength.Weak);
        Assert.Equal(PasswordStrength.VeryStrong, Measure("Gx7$Mq2!Zr9@Lk4#é").Strength);
    }

    [Fact]
    internal void CanonicallyEquivalentPasswordsAreMeasuredIdentically()
    {
        string composed = "Caf" + (char)0x00E9 + "-sol-2019";
        string decomposed = "Cafe" + (char)0x0301 + "-sol-2019";

        Assert.Equal(Measure(composed), Measure(decomposed));
    }

    [Fact]
    internal void RecentYearsAfter2019AreWeak()
    {
        Assert.Equal(PasswordStrength.VeryWeak, Measure("2025").Strength);
    }

    [Fact]
    internal void ReferenceYearAffectsDateEstimates()
    {
        double past = PasswordToolkit.MeasureStrength("1991", 1990).EntropyBits;
        double future = PasswordToolkit.MeasureStrength("1991", 2090).EntropyBits;

        Assert.True(past < future);
    }

    [Fact]
    internal void PasswordsUpToTheLimitAreAccepted()
    {
        string password = string.Concat(Enumerable.Range(0, PasswordToolkit.MaxLength).Select(k => (char)('!' + (((k * 7919) + (k * k * 31)) % 94))));
        string surrogateAtTheEnd = new string('a', PasswordToolkit.MaxLength - 2) + char.ConvertFromUtf32(0x1F511);

        Assert.Equal(PasswordToolkit.MaxLength, password.Length);
        Assert.Equal(PasswordStrength.VeryStrong, PasswordToolkit.MeasureStrength(password).Strength);
        Assert.True(PasswordToolkit.MeasureStrength(surrogateAtTheEnd).EntropyBits > 0);
    }

    [Fact]
    internal void TheWholePasswordIsMeasured()
    {
        string password = string.Concat(Enumerable.Repeat("Zq9!vR2#", PasswordToolkit.MaxLength / 8));
        string prefix = password[..128];

        Assert.True(Measure(password).EntropyBits > Measure(prefix).EntropyBits);
    }

    [Fact]
    internal void FormsExpandedBeyondTheLimitAreMeasuredOnTheirFirstMaxLengthCharacters()
    {
        string ligatures = new((char)0xFDFA, PasswordToolkit.MaxLength);

        Assert.True(Measure(ligatures).EntropyBits > 0);
    }

    [Fact]
    internal void TruncationNeverSplitsSurrogatePairs()
    {
        string key = char.ConvertFromUtf32(0x1F511);

        Assert.Equal(2, PasswordText.AnalysisLength("aa" + key, 3));
        Assert.Equal(4, PasswordText.AnalysisLength("aa" + key, 4));
        Assert.Equal(3, PasswordText.AnalysisLength("abc", 5));
        Assert.Equal(2, PasswordText.AnalysisLength("abcd", 2));
    }

    [Fact]
    internal void OversizedPasswordsAreRejectedWithoutEchoingThem()
    {
        string huge = new('x', PasswordToolkit.MaxLength + 1);

        ArgumentException exception = Assert.Throws<ArgumentException>(() => PasswordToolkit.MeasureStrength(huge));
        Assert.DoesNotContain("xxxx", exception.Message, StringComparison.Ordinal);
        Assert.Equal("password", exception.ParamName);
    }

    [Fact]
    internal void MalformedUtf16IsRejected()
    {
        string[] malformed = ["abc" + (char)0xD800 + "def", (char)0xDC00 + "abc", "abc" + (char)0xD800, "ab" + (char)0xDC00 + (char)0xD800];
        foreach (string password in malformed)
        {
            Assert.Throws<ArgumentException>(() => PasswordToolkit.MeasureStrength(password));
        }
    }

    [Fact]
    internal void ResultsNeverRenderThePasswordOrTheEntropy()
    {
        PasswordStrengthResult result = PasswordToolkit.MeasureStrength("MySecretValue#2024");

        Assert.Equal(result.Strength.ToString(), result.ToString());
        Assert.DoesNotContain("Secret", result.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    internal void DefaultResultsFailClosed()
    {
        PasswordStrengthResult result = default;

        Assert.Equal(PasswordStrength.VeryWeak, result.Strength);
        Assert.Equal(0, result.EntropyBits);
        Assert.Equal(BreachStatus.Unavailable, default);
    }

    [Fact]
    internal void UnknownEstimatesFailClosed()
    {
        var nan = new GuessEstimate(double.NaN, double.NaN);
        var strong = new GuessEstimate(1e12, Math.Log2(1e12));

        Assert.Equal(default, StrengthAnalyzer.ToResult(nan));
        Assert.Equal(nan, StrengthAnalyzer.Weaker(strong, nan));
        Assert.Equal(nan, StrengthAnalyzer.Weaker(nan, strong));
        Assert.Equal(0, StrengthAnalyzer.ToResult(new GuessEstimate(0.5, -1)).EntropyBits);
    }

    [Fact]
    internal void MeasurementIsThreadSafeAndDeterministic()
    {
        string[] passwords = [.. Enumerable.Range(0, 200).Select(k => $"Summer{k % 37}!{k * 7919 % 1000}qwerty{k}")];
        PasswordStrengthResult[] sequential = [.. passwords.Select(Measure)];
        var parallel = new PasswordStrengthResult[passwords.Length];

        Parallel.For(0, passwords.Length, k => parallel[k] = Measure(passwords[k]));

        Assert.Equal(sequential, parallel);
    }

    private static PasswordStrengthResult Measure(string password) =>
        PasswordToolkit.MeasureStrength(password, ReferenceYear);
}
