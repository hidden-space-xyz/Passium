using System.Globalization;
using Passium.Feedback;
using Passium.Policy;

namespace Passium.Tests;

/// <summary>
/// Unit tests for <see cref="PasswordStrengthEvaluator"/>: scoring, normalization, alternative forms, context
/// words, word lists, result secrecy and localized feedback.
/// </summary>
public sealed class EvaluatorTests
{
    private static readonly PasswordStrengthEvaluator Default = new();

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
        PasswordStrengthResult result = Default.Evaluate(password);
        Assert.True(result.Score <= PasswordScore.Weak, $"{password}: {result}");
    }

    [Theory]
    [InlineData("Wq8#vL2!pZ7@kR4$xN1&")]
    [InlineData("glacier-tumbleweed-oxidize-pancreas-violin")]
    [InlineData("Gx7$Mq2!Zr9@Lk4#")]
    internal void HighEntropyPasswordsAreVeryStrong(string password)
    {
        PasswordStrengthResult result = Default.Evaluate(password);
        Assert.Equal(PasswordScore.VeryStrong, result.Score);
    }

    [Theory]
    [InlineData("password")]
    [InlineData("Tr0ub4dor&3")]
    [InlineData("correcthorsebatterystaple")]
    [InlineData("ichliebedich")]
    [InlineData("zxcvbnm123")]
    [InlineData("abcdefghijklmnopqrstuvwxyz")]
    [InlineData("Ñandú-2024-Madrid")]
    internal void CombinedEstimateIsTheMinimumOfBothEstimators(string password)
    {
        PasswordStrengthResult result = Default.Evaluate(password);
        Assert.Equal(Math.Min(result.Zxcvbn.GuessesLog10, result.Markov.GuessesLog10), result.GuessesLog10, 12);
        Assert.True(result.Score <= result.Zxcvbn.Score);
        Assert.True(result.Score <= result.Markov.Score);
        StrengthEstimator expected = result.Markov.GuessesLog10 < result.Zxcvbn.GuessesLog10 ? StrengthEstimator.Markov : StrengthEstimator.Zxcvbn;
        Assert.Equal(expected, result.LimitingEstimator);
    }

    [Fact]
    internal void SequenceIsHiddenByDefault()
    {
        PasswordStrengthResult result = Default.Evaluate("password2024");
        Assert.Empty(result.Zxcvbn.Sequence);
    }

    [Fact]
    internal void PatternDetailLevelDoesNotExposePasswordFragments()
    {
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions { MatchDetails = MatchDetailLevel.Patterns });
        PasswordStrengthResult result = evaluator.Evaluate("Password13/03/1997qwerty");
        Assert.NotEmpty(result.Zxcvbn.Sequence);
        foreach (PatternMatch match in result.Zxcvbn.Sequence)
        {
            Assert.Null(match.Token);
            Assert.Null(match.Guesses);
            Assert.Null(match.GuessesLog10);
            Assert.Null(match.MatchedWord);
            Assert.Null(match.Rank);
            Assert.Null(match.Year);
            Assert.Null(match.Month);
            Assert.Null(match.Day);
            Assert.Null(match.Separator);
            Assert.Null(match.BaseToken);
            Assert.Empty(match.Substitutions);
        }

        Assert.Contains(result.Zxcvbn.Sequence, m => m.Kind == PatternKind.Date && m.HasSeparator);
        Assert.Contains(result.Zxcvbn.Sequence, m => m.Kind == PatternKind.Dictionary && m.DictionaryName == "passwords");
    }

    [Fact]
    internal void FullDetailLevelExposesFragments()
    {
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions { MatchDetails = MatchDetailLevel.Full });
        PasswordStrengthResult result = evaluator.Evaluate("p4ssw0rd");
        PatternMatch match = Assert.Single(result.Zxcvbn.Sequence);
        Assert.Equal("p4ssw0rd", match.Token);
        Assert.Equal("password", match.MatchedWord);
        Assert.Equal(["0 -> o", "4 -> a"], match.Substitutions);
    }

    [Fact]
    internal void ResultsNeverRenderThePassword()
    {
        const string Secret = "MySecretValue#2024";
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions { MatchDetails = MatchDetailLevel.Patterns });
        PasswordStrengthResult result = evaluator.Evaluate(Secret);
        Assert.DoesNotContain("Secret", result.ToString(), StringComparison.OrdinalIgnoreCase);
        foreach (PatternMatch match in result.Zxcvbn.Sequence)
        {
            Assert.DoesNotContain("secret", match.ToString(), StringComparison.OrdinalIgnoreCase);
        }

        Assert.DoesNotContain("log10", result.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(".", Default.Evaluate("sunshine").ToString(), StringComparison.Ordinal);
    }

    [Fact]
    internal void CyrillicAndGreekKeyboardWalksAreDetected()
    {
        const string CyrillicRow = "йцукенгшщзхъфыв";
        PasswordStrengthResult result = Default.Evaluate(CyrillicRow);
        Assert.True(result.Score <= PasswordScore.Fair, result.ToString());
        Assert.True(result.AlternateFormWasWeaker);

        Assert.True(Default.Evaluate("ςερτυθιοπ").Score <= PasswordScore.Weak);
        Assert.True(Default.Evaluate("пароль").Score <= PasswordScore.Weak);

        var disabled = new PasswordStrengthEvaluator(new PassiumOptions { EvaluateKeyboardLayoutForms = false });
        Assert.Equal(PasswordScore.VeryStrong, disabled.Evaluate(CyrillicRow).Score);
    }

    [Fact]
    internal void TruncationIsReportedForTheFormThatWasAnalysed()
    {
        string halfWidth = string.Concat(Enumerable.Repeat(new string([(char)0xFF76, (char)0xFF9E]), 70));
        PasswordStrengthResult result = Default.Evaluate(halfWidth);
        Assert.True(result.AlternateFormWasWeaker);
        Assert.False(result.IsTruncated);
        Assert.Equal(70, result.AnalyzedLength);

        var noAlternates = new PasswordStrengthEvaluator(new PassiumOptions { EvaluateCompatibilityForm = false });
        Assert.True(noAlternates.Evaluate(halfWidth).IsTruncated);
    }

    [Fact]
    internal void OversizedAndExcessiveContextWordsDoNotThrow()
    {
        string[] context = [.. Enumerable.Range(0, 400).Select(k => new string((char)('a' + (k % 26)), 300 + k))];
        PasswordStrengthResult result = Default.Evaluate("glacier-tumbleweed-oxidize", context);
        Assert.True(result.Score >= PasswordScore.Weak);
    }

    [Fact]
    internal void OversizedInputIsRejectedWithoutEchoingIt()
    {
        string huge = new('x', 5000);
        ArgumentException exception = Assert.Throws<ArgumentException>(() => Default.Evaluate(huge));
        Assert.DoesNotContain("xxxx", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    internal void MalformedUtf16IsRejected()
    {
        string loneSurrogate = "abc" + (char)0xD800 + "def";
        Assert.Throws<ArgumentException>(() => Default.Evaluate(loneSurrogate));
    }

    [Fact]
    internal void LongPasswordsAreAnalysedOnAPrefix()
    {
        string password = string.Concat(Enumerable.Repeat("Zq9!vR2#", 40));
        PasswordStrengthResult result = Default.Evaluate(password);
        Assert.True(result.IsTruncated);
        Assert.Equal(128, result.AnalyzedLength);
        Assert.Equal(320, result.Length);
    }

    [Fact]
    internal void TruncationNeverSplitsSurrogatePairs()
    {
        string emoji = char.ConvertFromUtf32(0x1F511);
        string password = new string('a', 127) + emoji + "tail";
        PasswordStrengthResult result = Default.Evaluate(password);
        Assert.Equal(127, result.AnalyzedLength);
    }

    [Fact]
    internal void CompatibilityFormDefeatsFullWidthLookalikes()
    {
        string fullWidth = string.Concat("password".Select(c => (char)(c - 'a' + 0xFF41)));
        PasswordStrengthResult result = Default.Evaluate(fullWidth);
        Assert.Equal(PasswordScore.VeryWeak, result.Score);
        Assert.True(result.AlternateFormWasWeaker);

        var withoutCompatibility = new PasswordStrengthEvaluator(new PassiumOptions { EvaluateCompatibilityForm = false });
        Assert.True(withoutCompatibility.Evaluate(fullWidth).Score > PasswordScore.VeryWeak);
    }

    [Fact]
    internal void CanonicallyEquivalentPasswordsAreEvaluatedIdentically()
    {
        string composed = "Caf" + (char)0x00E9 + "-sol-2019";
        string decomposed = "Cafe" + (char)0x0301 + "-sol-2019";
        Assert.Equal(Default.Evaluate(composed).GuessesLog10, Default.Evaluate(decomposed).GuessesLog10);
    }

    [Fact]
    internal void ContextWordsReduceStrength()
    {
        const string Password = "jonathan.hargreaves";
        PasswordStrengthResult without = Default.Evaluate(Password);
        PasswordStrengthResult with = Default.Evaluate(Password, ["Jonathan.Hargreaves@contoso.example"]);
        Assert.True(with.GuessesLog10 < without.GuessesLog10);
    }

    [Fact]
    internal void ContextWordsAreExpandedIntoParts()
    {
        var expanded = new PasswordStrengthEvaluator(new PassiumOptions { MatchDetails = MatchDetailLevel.Patterns });
        var whole = new PasswordStrengthEvaluator(new PassiumOptions { MatchDetails = MatchDetailLevel.Patterns, ExpandContextWords = false });
        string[] context = ["quintessa.blackwood@contoso.example"];
        PasswordStrengthResult a = expanded.Evaluate("blackwood", context);
        PasswordStrengthResult b = whole.Evaluate("blackwood", context);
        Assert.Contains(a.Zxcvbn.Sequence, m => m.DictionaryName == "user_inputs");
        Assert.DoesNotContain(b.Zxcvbn.Sequence, m => m.DictionaryName == "user_inputs");
    }

    [Fact]
    internal void AdditionalWordListsAreMatched()
    {
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions
        {
            MatchDetails = MatchDetailLevel.Patterns,
            AdditionalWordLists = [new RankedWordList("corporate", ["Zorblaxium", "Quintrovex"])],
        });
        PasswordStrengthResult result = evaluator.Evaluate("quintrovex");
        PatternMatch match = Assert.Single(result.Zxcvbn.Sequence);
        Assert.Equal("corporate", match.DictionaryName);
        Assert.Equal(PasswordScore.VeryWeak, result.Zxcvbn.Score);
    }

    [Fact]
    internal void AdditionalWordListsAreNormalizedLikePasswords()
    {
        string decomposed = "pe" + (char)0x0301 + "rez-ferna" + (char)0x0301 + "ndez";
        string composed = "p" + (char)0x00E9 + "rez-fern" + (char)0x00E1 + "ndez";
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions
        {
            MatchDetails = MatchDetailLevel.Patterns,
            AdditionalWordLists = [new RankedWordList("surnames-es", [decomposed])],
        });
        PatternMatch match = Assert.Single(evaluator.Evaluate(composed).Zxcvbn.Sequence);
        Assert.Equal("surnames-es", match.DictionaryName);
        Assert.Throws<ArgumentException>(() => new RankedWordList("bad", ["ok", "x" + (char)0xD800]));
    }

    [Fact]
    internal void ReservedOrDuplicateWordListNamesAreRejected()
    {
        Assert.Throws<ArgumentException>(() => new RankedWordList("passwords", ["x"]));
        Assert.Throws<ArgumentException>(() => new RankedWordList("bad name", ["x"]));
        Assert.Throws<ArgumentException>(() => new PasswordStrengthEvaluator(new PassiumOptions
        {
            AdditionalWordLists = [new RankedWordList("a", ["x"]), new RankedWordList("A", ["y"])],
        }));
    }

    [Fact]
    internal void RecentYearsAfter2019AreRecognizedByDefault()
    {
        var modern = new PasswordStrengthEvaluator(new PassiumOptions { MatchDetails = MatchDetailLevel.Patterns, TimeProvider = FixedTimeProvider.ForYear(2026) });
        var legacy = new PasswordStrengthEvaluator(new PassiumOptions { MatchDetails = MatchDetailLevel.Patterns, TimeProvider = FixedTimeProvider.ForYear(2026), RecognizeRecentYearsAfter2019 = false });
        Assert.Contains(modern.Evaluate("2025").Zxcvbn.Sequence, m => m.Kind == PatternKind.RecentYear);
        Assert.DoesNotContain(legacy.Evaluate("2025").Zxcvbn.Sequence, m => m.Kind == PatternKind.RecentYear);
    }

    [Fact]
    internal void ReferenceYearComesFromTheTimeProvider()
    {
        var past = new PasswordStrengthEvaluator(new PassiumOptions { TimeProvider = FixedTimeProvider.ForYear(1990) });
        var future = new PasswordStrengthEvaluator(new PassiumOptions { TimeProvider = FixedTimeProvider.ForYear(2090) });
        Assert.True(past.Evaluate("1991").Zxcvbn.Guesses < future.Evaluate("1991").Zxcvbn.Guesses);
    }

    [Fact]
    internal void ObjectPrototypeNamesAreOrdinaryDictionaryWords()
    {
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions { MatchDetails = MatchDetailLevel.Patterns });
        PatternMatch match = Assert.Single(evaluator.Evaluate("constructor").Zxcvbn.Sequence);
        Assert.Equal(PatternKind.Dictionary, match.Kind);
        Assert.Equal(11, match.Length);
    }

    [Fact]
    internal void FeedbackIsLocalized()
    {
        PasswordStrengthResult result = Default.Evaluate("password");
        Assert.Equal(FeedbackWarning.TopTenPassword, result.Feedback.Warning);
        Assert.Equal("This is a top-10 common password", result.Feedback.GetWarningText(CultureInfo.GetCultureInfo("en-GB")));
        Assert.Equal("Es una de las 10 contraseñas más comunes", result.Feedback.GetWarningText(CultureInfo.GetCultureInfo("es-ES")));
    }

    [Fact]
    internal void EveryFeedbackCodeHasEnglishAndSpanishText()
    {
        foreach (FeedbackWarning warning in Enum.GetValues<FeedbackWarning>().Where(w => w != FeedbackWarning.None))
        {
            Assert.False(string.IsNullOrWhiteSpace(FeedbackText.Get(warning, CultureInfo.InvariantCulture)));
            Assert.False(string.IsNullOrWhiteSpace(FeedbackText.Get(warning, CultureInfo.GetCultureInfo("es"))));
        }

        foreach (FeedbackSuggestion suggestion in Enum.GetValues<FeedbackSuggestion>())
        {
            Assert.False(string.IsNullOrWhiteSpace(FeedbackText.Get(suggestion, CultureInfo.InvariantCulture)));
            Assert.False(string.IsNullOrWhiteSpace(FeedbackText.Get(suggestion, CultureInfo.GetCultureInfo("es"))));
        }
    }

    [Fact]
    internal void StrongResultsCarryNoFeedback()
    {
        PasswordStrengthResult result = Default.Evaluate("glacier-tumbleweed-oxidize-pancreas-violin");
        Assert.Equal(FeedbackWarning.None, result.Feedback.Warning);
        Assert.Empty(result.Feedback.Suggestions);
    }

    [Fact]
    internal void EvaluationIsThreadSafeAndDeterministic()
    {
        string[] passwords = [.. Enumerable.Range(0, 400).Select(k => $"Summer{k % 37}!{k * 7919 % 1000}qwerty{k}")];
        double[] sequential = [.. passwords.Select(p => Default.Evaluate(p).GuessesLog10)];
        var parallel = new double[passwords.Length];
        Parallel.For(0, passwords.Length, k => parallel[k] = Default.Evaluate(passwords[k]).GuessesLog10);
        Assert.Equal(sequential, parallel);
    }

    [Fact]
    internal void InvalidOptionsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PasswordStrengthEvaluator(new PassiumOptions { MaxAnalyzedLength = 8 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PasswordStrengthEvaluator(new PassiumOptions { MaxAnalyzedLength = 1000 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PasswordStrengthEvaluator(new PassiumOptions { MaxInputLength = 64, MaxAnalyzedLength = 128 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PasswordStrengthEvaluator(new PassiumOptions { Normalization = (PasswordNormalization)42 }));
    }

    [Fact]
    internal void MissingOrUndefinedOptionValuesAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new PasswordStrengthEvaluator(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PasswordStrengthEvaluator(new PassiumOptions { MatchDetails = (MatchDetailLevel)7 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PasswordStrengthEvaluator(new PassiumOptions { MaxInputLength = PassiumOptions.MaxInputLengthLimit + 1 }));
        Assert.Throws<ArgumentException>(() => new PasswordStrengthEvaluator(new PassiumOptions { AdditionalWordLists = null! }));
        Assert.Throws<ArgumentException>(() => new PasswordStrengthEvaluator(new PassiumOptions { AdditionalWordLists = [new RankedWordList("corporate", ["x"]), null!] }));
        Assert.Throws<ArgumentException>(() => new PasswordStrengthEvaluator(new PassiumOptions { TimeProvider = null! }));
    }

    [Fact]
    internal void WordListsFollowTheConfiguredNormalization()
    {
        string fullWidth = string.Concat("quintrovex".Select(c => (char)(c - 'a' + 0xFF41)));
        RankedWordList list = new("corporate", [fullWidth]);

        var compatibility = new PasswordStrengthEvaluator(new PassiumOptions
        {
            Normalization = PasswordNormalization.Nfkc,
            MatchDetails = MatchDetailLevel.Patterns,
            AdditionalWordLists = [list],
        });
        PatternMatch match = Assert.Single(compatibility.Evaluate("quintrovex").Zxcvbn.Sequence);
        Assert.Equal("corporate", match.DictionaryName);

        var verbatim = new PasswordStrengthEvaluator(new PassiumOptions
        {
            Normalization = PasswordNormalization.None,
            EvaluateCompatibilityForm = false,
            MatchDetails = MatchDetailLevel.Patterns,
            AdditionalWordLists = [list],
        });
        Assert.DoesNotContain(verbatim.Evaluate("quintrovex").Zxcvbn.Sequence, m => m.DictionaryName == "corporate");
        Assert.Contains(verbatim.Evaluate(fullWidth).Zxcvbn.Sequence, m => m.DictionaryName == "corporate");
    }

    [Fact]
    internal void ContextWordsAreNormalizedLikePasswords()
    {
        string fullWidth = string.Concat("blackwood".Select(c => (char)(c - 'a' + 0xFF41)));
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions
        {
            Normalization = PasswordNormalization.Nfkc,
            MatchDetails = MatchDetailLevel.Patterns,
        });

        PasswordValidationResult result = evaluator.Validate("blackwood", PasswordPolicy.NistMultiFactor, [fullWidth]);

        Assert.Contains(PasswordPolicyViolation.ContextSpecificWord, result.Violations);
        Assert.Contains(result.Strength!.Zxcvbn.Sequence, m => m.DictionaryName == "user_inputs");
    }

    [Fact]
    internal void FeedbackTextFollowsTheCurrentUiCultureByDefault()
    {
        CultureInfo original = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("es-MX");
            Assert.Equal("Evite las secuencias", FeedbackText.Get(FeedbackSuggestion.AvoidSequences));
            Assert.Equal("Las fechas suelen ser fáciles de adivinar", FeedbackText.Get(FeedbackWarning.Dates));

            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fr-FR");
            Assert.Equal("Avoid sequences", FeedbackText.Get(FeedbackSuggestion.AvoidSequences));
            Assert.Equal("Dates are often easy to guess", FeedbackText.Get(FeedbackWarning.Dates));
        }
        finally
        {
            CultureInfo.CurrentUICulture = original;
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("es")]
    internal void MissingWarningsRenderAsEmptyText(string language)
    {
        Assert.Empty(FeedbackText.Get(FeedbackWarning.None, CultureInfo.GetCultureInfo(language)));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("es")]
    internal void UndefinedFeedbackCodesAreRejected(string language)
    {
        CultureInfo culture = CultureInfo.GetCultureInfo(language);
        Assert.Throws<ArgumentOutOfRangeException>(() => FeedbackText.Get((FeedbackWarning)999, culture));
        Assert.Throws<ArgumentOutOfRangeException>(() => FeedbackText.Get((FeedbackSuggestion)999, culture));
    }

    [Fact]
    internal void CrackTimesDeriveFromCombinedGuesses()
    {
        PasswordStrengthResult result = Default.Evaluate("Tr0ub4dor&3");
        Assert.Equal(result.Guesses / 1e10, result.CrackTimes.OfflineFastHashing1e10PerSecondSeconds, 6);
        Assert.Equal(result.Guesses / 10, result.CrackTimes.OnlineNoThrottling10PerSecondSeconds, 6);
    }
}
