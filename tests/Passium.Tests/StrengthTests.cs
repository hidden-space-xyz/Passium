using Passium.Internal;
using Passium.Internal.Markov;
using Passium.Internal.Text;
using Passium.Internal.Zxcvbn;

namespace Passium.Tests;

/// <summary>
/// Unit tests for <see cref="PasswordToolkit.MeasureStrength(ReadOnlySpan{char}, AnalysisMethod)"/>: grades and
/// entropy for each analysis method, Unicode and keyboard-layout forms, input limits and result secrecy.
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
        PasswordStrengthResult result = Measure(password, AnalysisMethod.Both);

        Assert.True(result.Strength <= PasswordStrength.Weak, $"{password}: {result}");
        Assert.True(result.EntropyBits < 20, $"{password}: {result.EntropyBits}");
    }

    [Theory]
    [InlineData("Wq8#vL2!pZ7@kR4$xN1&")]
    [InlineData("glacier-tumbleweed-oxidize-pancreas-violin")]
    [InlineData("Gx7$Mq2!Zr9@Lk4#")]
    internal void HighEntropyPasswordsAreVeryStrongWithEveryMethod(string password)
    {
        foreach (AnalysisMethod method in Enum.GetValues<AnalysisMethod>())
        {
            PasswordStrengthResult result = Measure(password, method);
            Assert.Equal(PasswordStrength.VeryStrong, result.Strength);
            Assert.True(result.EntropyBits > Math.Log2(1e10), $"{method}: {result.EntropyBits}");
        }
    }

    [Theory]
    [InlineData("password")]
    [InlineData("Tr0ub4dor&3")]
    [InlineData("correcthorsebatterystaple")]
    [InlineData("ichliebedich")]
    [InlineData("zxcvbnm123")]
    [InlineData("Gx7$Mq2!Zr9@Lk4#")]
    internal void BothKeepsTheLowerOfTheTwoEstimates(string password)
    {
        PasswordStrengthResult zxcvbn = Measure(password, AnalysisMethod.Zxcvbn);
        PasswordStrengthResult markov = Measure(password, AnalysisMethod.Markov);
        PasswordStrengthResult both = Measure(password, AnalysisMethod.Both);

        Assert.Equal(Math.Min(zxcvbn.EntropyBits, markov.EntropyBits), both.EntropyBits, 12);
        Assert.Equal((PasswordStrength)Math.Min((int)zxcvbn.Strength, (int)markov.Strength), both.Strength);
    }

    [Fact]
    internal void EstimatorsMatchTheUnderlyingModels()
    {
        const string Password = "Tr0ub4dor&3";
        ZxcvbnAnalysis zxcvbn = new ZxcvbnEngine(ZxcvbnData.Shared).Analyze(Password, ReferenceYear);
        double markovLog2 = MarkovModel.Shared.EstimateGuessesLog2(MarkovModel.Shared.ComputeBits(Password));

        Assert.Equal(Math.Log2(zxcvbn.Guesses), Measure(Password, AnalysisMethod.Zxcvbn).EntropyBits, 12);
        Assert.Equal(zxcvbn.Score, Measure(Password, AnalysisMethod.Zxcvbn).Strength);
        Assert.Equal(markovLog2, Measure(Password, AnalysisMethod.Markov).EntropyBits, 12);
    }

    [Fact]
    internal void MarkovCatchesPasswordLikeStringsThatZxcvbnMisses()
    {
        Assert.Equal(PasswordStrength.VeryStrong, Measure("nhfycajhvth", AnalysisMethod.Zxcvbn).Strength);
        Assert.True(Measure("nhfycajhvth", AnalysisMethod.Both).Strength < PasswordStrength.VeryStrong);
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
        Assert.Equal(PasswordStrength.Weak, Measure(password, AnalysisMethod.Zxcvbn).Strength);
        Assert.True(Measure(password, AnalysisMethod.Both).Strength <= PasswordStrength.Weak);
    }

    [Fact]
    internal void StrengthAndEntropyAgree()
    {
        string[] passwords = ["", "a", "password", "Tr0ub4dor&3", "kq7rT2mp", "Gx7$Mq2!Zr9@Lk4#", new string('x', 512)];
        foreach (string password in passwords)
        {
            foreach (AnalysisMethod method in Enum.GetValues<AnalysisMethod>())
            {
                PasswordStrengthResult result = Measure(password, method);
                Assert.Equal(ZxcvbnMath.GuessesToScore(StrengthAnalyzer.FromLog2(result.EntropyBits)), result.Strength);
                Assert.True(result.EntropyBits >= 0);
            }
        }
    }

    [Fact]
    internal void EmptyPasswordsHaveNoEntropy()
    {
        PasswordStrengthResult result = Measure(string.Empty, AnalysisMethod.Zxcvbn);

        Assert.Equal(PasswordStrength.VeryWeak, result.Strength);
        Assert.Equal(0, result.EntropyBits);
    }

    [Fact]
    internal void CyrillicAndGreekKeyboardWalksAreDetected()
    {
        Assert.True(Measure("йцукенгшщзхъфыв", AnalysisMethod.Both).Strength <= PasswordStrength.Fair);
        Assert.True(Measure("ςερτυθιοπ", AnalysisMethod.Both).Strength <= PasswordStrength.Weak);
        Assert.True(Measure("пароль", AnalysisMethod.Zxcvbn).Strength <= PasswordStrength.Weak);
        Assert.True(Measure("пароль", AnalysisMethod.Markov).Strength <= PasswordStrength.Weak);
    }

    [Fact]
    internal void CompatibilityFormDefeatsFullWidthLookalikes()
    {
        string fullWidth = string.Concat("password".Select(c => (char)(c - 'a' + 0xFF41)));

        Assert.Equal(PasswordStrength.VeryWeak, Measure(fullWidth, AnalysisMethod.Both).Strength);
        Assert.Equal(PasswordStrength.VeryWeak, Measure(fullWidth, AnalysisMethod.Zxcvbn).Strength);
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
        foreach (AnalysisMethod method in Enum.GetValues<AnalysisMethod>())
        {
            Assert.True(Measure(accented, method).EntropyBits <= Measure(plain, method).EntropyBits, method.ToString());
        }
    }

    [Fact]
    internal void CommonPasswordsWithDiacriticsAreNotOverrated()
    {
        Assert.True(Measure("contraseña", AnalysisMethod.Both).Strength <= PasswordStrength.Weak);
        Assert.True(Measure("contraseña2024", AnalysisMethod.Both).Strength <= PasswordStrength.Fair);
        Assert.True(Measure("corazón", AnalysisMethod.Markov).Strength <= PasswordStrength.Weak);
        Assert.Equal(PasswordStrength.VeryStrong, Measure("Gx7$Mq2!Zr9@Lk4#é", AnalysisMethod.Both).Strength);
    }

    [Fact]
    internal void CanonicallyEquivalentPasswordsAreMeasuredIdentically()
    {
        string composed = "Caf" + (char)0x00E9 + "-sol-2019";
        string decomposed = "Cafe" + (char)0x0301 + "-sol-2019";

        Assert.Equal(Measure(composed, AnalysisMethod.Both), Measure(decomposed, AnalysisMethod.Both));
    }

    [Fact]
    internal void RecentYearsAfter2019AreWeak()
    {
        Assert.Equal(PasswordStrength.VeryWeak, Measure("2025", AnalysisMethod.Zxcvbn).Strength);
    }

    [Fact]
    internal void ReferenceYearAffectsDateEstimates()
    {
        double past = PasswordToolkit.MeasureStrength("1991", AnalysisMethod.Zxcvbn, 1990).EntropyBits;
        double future = PasswordToolkit.MeasureStrength("1991", AnalysisMethod.Zxcvbn, 2090).EntropyBits;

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
    internal void BothEstimatorsReadTheWholePassword()
    {
        string password = string.Concat(Enumerable.Repeat("Zq9!vR2#", PasswordToolkit.MaxLength / 8));
        string prefix = password[..128];

        Assert.True(Measure(password, AnalysisMethod.Zxcvbn).EntropyBits > Measure(prefix, AnalysisMethod.Zxcvbn).EntropyBits);
        Assert.True(Measure(password, AnalysisMethod.Markov).EntropyBits > Measure(prefix, AnalysisMethod.Markov).EntropyBits);
        Assert.True(Measure(password, AnalysisMethod.Both).EntropyBits > Measure(prefix, AnalysisMethod.Both).EntropyBits);
    }

    [Fact]
    internal void FormsExpandedBeyondTheLimitAreMeasuredOnTheirFirst512Characters()
    {
        string ligatures = new((char)0xFDFA, PasswordToolkit.MaxLength);

        foreach (AnalysisMethod method in Enum.GetValues<AnalysisMethod>())
        {
            PasswordStrengthResult result = Measure(ligatures, method);
            Assert.True(result.EntropyBits > 0, method.ToString());
        }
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
    internal void UndefinedMethodsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PasswordToolkit.MeasureStrength("password", (AnalysisMethod)3));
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
        Assert.Equal(AnalysisMethod.Both, default);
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
        PasswordStrengthResult[] sequential = [.. passwords.Select(p => Measure(p, AnalysisMethod.Both))];
        var parallel = new PasswordStrengthResult[passwords.Length];

        Parallel.For(0, passwords.Length, k => parallel[k] = Measure(passwords[k], AnalysisMethod.Both));

        Assert.Equal(sequential, parallel);
    }

    private static PasswordStrengthResult Measure(string password, AnalysisMethod method) =>
        PasswordToolkit.MeasureStrength(password, method, ReferenceYear);
}
