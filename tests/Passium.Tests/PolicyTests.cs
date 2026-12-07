using Passium.Breach;
using Passium.Feedback;
using Passium.Policy;

namespace Passium.Tests;

/// <summary>
/// Unit tests for <see cref="PasswordPolicy"/> validation: length rules, blocklists, context words and the
/// fail-closed handling of breach checks.
/// </summary>
public sealed class PolicyTests
{
    private const string StrongPassword = "glacier-tumbleweed-oxidize-pancreas-violin";

    private static readonly PasswordStrengthEvaluator Offline = new();

    [Fact]
    internal void StrongPassphraseSatisfiesTheDefaultPolicy()
    {
        PasswordValidationResult result = Offline.Validate(StrongPassword, PasswordPolicy.Default);
        Assert.True(result.IsValid, string.Join(", ", result.Violations));
    }

    [Fact]
    internal void CommonShortPasswordReportsEveryViolation()
    {
        PasswordValidationResult result = Offline.Validate("password", PasswordPolicy.Default);
        Assert.False(result.IsValid);
        Assert.Contains(PasswordPolicyViolation.TooShort, result.Violations);
        Assert.Contains(PasswordPolicyViolation.CommonPassword, result.Violations);
        Assert.Contains(PasswordPolicyViolation.InsufficientStrength, result.Violations);
        Assert.NotNull(result.Strength);
    }

    [Theory]
    [InlineData("P@55w0rd")]
    [InlineData("drowssap")]
    [InlineData("PASSWORD")]
    internal void TrivialVariantsOfBlocklistedPasswordsAreRejected(string password)
    {
        PasswordValidationResult result = Offline.Validate(password, PasswordPolicy.NistMultiFactor);
        Assert.Contains(PasswordPolicyViolation.CommonPassword, result.Violations);
    }

    [Fact]
    internal void ContextSpecificWordsAreRejected()
    {
        PasswordValidationResult result = Offline.Validate("Quintessa-Blackwood", PasswordPolicy.NistMultiFactor, ["quintessa-blackwood"]);
        Assert.Contains(PasswordPolicyViolation.ContextSpecificWord, result.Violations);
    }

    [Fact]
    internal void LengthIsCountedInCodePoints()
    {
        string key = char.ConvertFromUtf32(0x1F511);
        string fifteen = string.Concat(Enumerable.Repeat(key, 15));
        string fourteen = string.Concat(Enumerable.Repeat(key, 14));
        Assert.DoesNotContain(PasswordPolicyViolation.TooShort, Offline.Validate(fifteen, PasswordPolicy.Default).Violations);
        Assert.Contains(PasswordPolicyViolation.TooShort, Offline.Validate(fourteen, PasswordPolicy.Default).Violations);
    }

    [Fact]
    internal void CompatibilityExpansionCannotSatisfyTheLengthRule()
    {
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions { Normalization = PasswordNormalization.Nfkc });
        PasswordValidationResult ligature = evaluator.Validate(((char)0xFDFA).ToString(), PasswordPolicy.Default);
        Assert.Contains(PasswordPolicyViolation.TooShort, ligature.Violations);
        Assert.Contains(PasswordPolicyViolation.InsufficientStrength, ligature.Violations);

        string squares = new([(char)0x3300, (char)0x3301, (char)0x3302, (char)0x3303]);
        Assert.Contains(PasswordPolicyViolation.TooShort, evaluator.Validate(squares, PasswordPolicy.Default).Violations);
    }

    [Fact]
    internal void SynchronousValidationFailsClosedWhenABreachCheckerIsConfigured()
    {
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions(), new StubChecker(BreachCheckResult.NotFound));
        Assert.Contains(PasswordPolicyViolation.BreachCheckNotPerformed, evaluator.Validate(StrongPassword, PasswordPolicy.Default).Violations);
    }

    [Fact]
    internal async Task RawFormIsAlsoCheckedWhenNormalizationChangesIt()
    {
        string decomposed = "Cafe" + (char)0x0301 + "-tumbleweed-oxidize-pancreas";
        var checker = new SelectiveChecker(decomposed);
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions(), checker);
        PasswordValidationResult result = await evaluator.ValidateAsync(decomposed.AsMemory(), PasswordPolicy.Default, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Contains(PasswordPolicyViolation.Breached, result.Violations);
        Assert.Equal(2, checker.Calls);

        var composedOnly = new SelectiveChecker("unrelated");
        await new PasswordStrengthEvaluator(new PassiumOptions(), composedOnly).EvaluateAsync("plain-ascii-tumbleweed".AsMemory(), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(1, composedOnly.Calls);
    }

    [Fact]
    internal void ControlCharactersAreRejected()
    {
        PasswordValidationResult result = Offline.Validate("glacier-tumbleweed\u0000oxidize-pancreas", PasswordPolicy.Default);
        Assert.Contains(PasswordPolicyViolation.InvalidCharacters, result.Violations);
    }

    [Fact]
    internal void MalformedOrOversizedInputIsRejectedBeforeAnalysis()
    {
        PasswordValidationResult malformed = Offline.Validate("glacier-tumbleweed" + (char)0xDC00, PasswordPolicy.Default);
        Assert.Equal([PasswordPolicyViolation.InvalidCharacters], malformed.Violations);
        Assert.Null(malformed.Strength);

        PasswordValidationResult oversized = Offline.Validate(new string('z', 5000), PasswordPolicy.Default);
        Assert.Equal([PasswordPolicyViolation.TooLong], oversized.Violations);
        Assert.Null(oversized.Strength);
    }

    [Fact]
    internal void PasswordsLongerThanTheMaximumAreRejected()
    {
        string password = string.Concat(Enumerable.Repeat("Zq9!vR2#", 20));
        Assert.Contains(PasswordPolicyViolation.TooLong, Offline.Validate(password, PasswordPolicy.Default).Violations);
    }

    [Theory]
    [InlineData(7, 128)]
    [InlineData(15, 63)]
    [InlineData(70, 64)]
    [InlineData(15, 100_000)]
    internal void NonCompliantPoliciesAreRejected(int minimum, int maximum)
    {
        var policy = new PasswordPolicy { MinimumLength = minimum, MaximumLength = maximum };
        Assert.Throws<ArgumentOutOfRangeException>(() => Offline.Validate(StrongPassword, policy));
    }

    [Fact]
    internal void RequiredBreachCheckFailsWhenNotPerformed()
    {
        var policy = new PasswordPolicy { RequireBreachCheck = true };
        Assert.Contains(PasswordPolicyViolation.BreachCheckNotPerformed, Offline.Validate(StrongPassword, policy).Violations);
    }

    [Fact]
    internal async Task BreachedPasswordsAreRejectedAndScoredVeryWeak()
    {
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions(), new StubChecker(BreachCheckResult.Found(42)));
        PasswordValidationResult result = await evaluator.ValidateAsync(StrongPassword.AsMemory(), PasswordPolicy.Default, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Contains(PasswordPolicyViolation.Breached, result.Violations);
        Assert.Equal(PasswordScore.VeryWeak, result.Strength!.Score);
        Assert.Equal(StrengthEstimator.BreachCorpus, result.Strength.LimitingEstimator);
        Assert.Equal(FeedbackWarning.BreachedPassword, result.Strength.Feedback.Warning);
        Assert.Equal(42, result.Strength.Breach.Prevalence);
    }

    [Fact]
    internal async Task UnavailableBreachChecksFailClosedByDefault()
    {
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions(), new StubChecker(BreachCheckResult.Unavailable(BreachCheckFailure.Timeout)));
        PasswordValidationResult strict = await evaluator.ValidateAsync(StrongPassword.AsMemory(), PasswordPolicy.Default, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Contains(PasswordPolicyViolation.BreachCheckUnavailable, strict.Violations);

        var lenient = new PasswordPolicy { AllowBreachCheckFailure = true };
        PasswordValidationResult allowed = await evaluator.ValidateAsync(StrongPassword.AsMemory(), lenient, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(allowed.IsValid);
    }

    [Fact]
    internal async Task ThrowingCheckersFailClosed()
    {
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions(), new ThrowingChecker());
        PasswordStrengthResult result = await evaluator.EvaluateAsync(StrongPassword.AsMemory(), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(BreachCheckStatus.Unavailable, result.Breach.Status);
        Assert.Equal(BreachCheckFailure.Other, result.Breach.Failure);
    }

    [Fact]
    internal async Task CheckerReceivesTheNormalizedPassword()
    {
        var checker = new RecordingChecker();
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions(), checker);
        string decomposed = "Cafe" + (char)0x0301 + "-tumbleweed-oxidize";
        await evaluator.EvaluateAsync(decomposed.AsMemory(), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(["Caf" + (char)0x00E9 + "-tumbleweed-oxidize", decomposed], checker.Seen);
    }

    [Fact]
    internal async Task CancellationIsPropagated()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions(), new CancellingChecker());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await evaluator.EvaluateAsync(StrongPassword.AsMemory(), cancellationToken: cts.Token));
    }

    [Fact]
    internal async Task AsynchronousValidationRejectsOversizedOrMalformedInputWithoutCheckingIt()
    {
        var checker = new RecordingChecker();
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions(), checker);

        PasswordValidationResult oversized = await evaluator.ValidateAsync(new string('z', 5000).AsMemory(), PasswordPolicy.Default, cancellationToken: TestContext.Current.CancellationToken);
        PasswordValidationResult malformed = await evaluator.ValidateAsync(("glacier-tumbleweed" + (char)0xD800).AsMemory(), PasswordPolicy.Default, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal([PasswordPolicyViolation.TooLong], oversized.Violations);
        Assert.Null(oversized.Strength);
        Assert.Equal([PasswordPolicyViolation.InvalidCharacters], malformed.Violations);
        Assert.Null(malformed.Strength);
        Assert.Empty(checker.Seen);
    }

    [Fact]
    internal async Task CleanBreachCheckSatisfiesAPolicyThatRequiresIt()
    {
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions(), new StubChecker(BreachCheckResult.NotFound));
        var policy = new PasswordPolicy { RequireBreachCheck = true };

        PasswordValidationResult result = await evaluator.ValidateAsync(StrongPassword.AsMemory(), policy, cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.IsValid, string.Join(", ", result.Violations));
        Assert.Equal(BreachCheckStatus.NotFound, result.Strength!.Breach.Status);
    }

    [Fact]
    internal async Task UnavailableCheckOfEitherFormIsNotMaskedByTheOther()
    {
        string decomposed = "Cafe" + (char)0x0301 + "-tumbleweed-oxidize-pancreas";
        string composed = "Caf" + (char)0x00E9 + "-tumbleweed-oxidize-pancreas";
        BreachCheckResult unavailable = BreachCheckResult.Unavailable(BreachCheckFailure.Network);

        var normalizedFails = new PasswordStrengthEvaluator(new PassiumOptions(), new ScriptedChecker(p => p == composed ? unavailable : BreachCheckResult.NotFound));
        PasswordValidationResult first = await normalizedFails.ValidateAsync(decomposed.AsMemory(), PasswordPolicy.Default, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(BreachCheckFailure.Network, first.Strength!.Breach.Failure);
        Assert.Contains(PasswordPolicyViolation.BreachCheckUnavailable, first.Violations);

        var rawFails = new PasswordStrengthEvaluator(new PassiumOptions(), new ScriptedChecker(p => p == decomposed ? unavailable : BreachCheckResult.NotFound));
        PasswordValidationResult second = await rawFails.ValidateAsync(decomposed.AsMemory(), PasswordPolicy.Default, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(BreachCheckFailure.Network, second.Strength!.Breach.Failure);
        Assert.Contains(PasswordPolicyViolation.BreachCheckUnavailable, second.Violations);
    }

    [Fact]
    internal async Task NullCheckerResultsFailClosed()
    {
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions(), new StubChecker(null!));

        PasswordValidationResult result = await evaluator.ValidateAsync(StrongPassword.AsMemory(), PasswordPolicy.Default, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(BreachCheckStatus.Unavailable, result.Strength!.Breach.Status);
        Assert.Equal(BreachCheckFailure.Other, result.Strength.Breach.Failure);
        Assert.Contains(PasswordPolicyViolation.BreachCheckUnavailable, result.Violations);
    }

    [Fact]
    internal async Task OfflineAsynchronousCallsReportThatNoBreachCheckWasPerformed()
    {
        Assert.False(Offline.HasBreachChecker);
        Assert.True(new PasswordStrengthEvaluator(new PassiumOptions(), new StubChecker(BreachCheckResult.NotFound)).HasBreachChecker);

        PasswordStrengthResult evaluated = await Offline.EvaluateAsync(StrongPassword.AsMemory(), cancellationToken: TestContext.Current.CancellationToken);
        PasswordValidationResult validated = await Offline.ValidateAsync(StrongPassword.AsMemory(), PasswordPolicy.Default, cancellationToken: TestContext.Current.CancellationToken);
        PasswordValidationResult required = await Offline.ValidateAsync(StrongPassword.AsMemory(), new PasswordPolicy { RequireBreachCheck = true }, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(BreachCheckStatus.NotChecked, evaluated.Breach.Status);
        Assert.Equal(Offline.Evaluate(StrongPassword).GuessesLog10, evaluated.GuessesLog10);
        Assert.True(validated.IsValid, string.Join(", ", validated.Violations));
        Assert.Equal([PasswordPolicyViolation.BreachCheckNotPerformed], required.Violations);
    }

    [Fact]
    internal void UndefinedMinimumScoreIsRejected()
    {
        var policy = new PasswordPolicy { MinimumScore = (PasswordScore)9 };
        Assert.Throws<ArgumentOutOfRangeException>(() => Offline.Validate(StrongPassword, policy));
        Assert.Throws<ArgumentNullException>(() => Offline.Validate(StrongPassword, null!));
    }

    private sealed class StubChecker(BreachCheckResult result) : IBreachedPasswordChecker
    {
        public ValueTask<BreachCheckResult> CheckAsync(ReadOnlyMemory<char> password, CancellationToken cancellationToken = default) => ValueTask.FromResult(result);
    }

    private sealed class SelectiveChecker(string breached) : IBreachedPasswordChecker
    {
        private int _calls;

        public int Calls => _calls;

        public ValueTask<BreachCheckResult> CheckAsync(ReadOnlyMemory<char> password, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _calls);
            return ValueTask.FromResult(password.Span.SequenceEqual(breached) ? BreachCheckResult.Found(7) : BreachCheckResult.NotFound);
        }
    }

    private sealed class ScriptedChecker(Func<string, BreachCheckResult> respond) : IBreachedPasswordChecker
    {
        public ValueTask<BreachCheckResult> CheckAsync(ReadOnlyMemory<char> password, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(respond(password.ToString()));
    }

    private sealed class ThrowingChecker : IBreachedPasswordChecker
    {
        public ValueTask<BreachCheckResult> CheckAsync(ReadOnlyMemory<char> password, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("broken");
    }

    private sealed class CancellingChecker : IBreachedPasswordChecker
    {
        public ValueTask<BreachCheckResult> CheckAsync(ReadOnlyMemory<char> password, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(BreachCheckResult.NotFound);
        }
    }

    private sealed class RecordingChecker : IBreachedPasswordChecker
    {
        public List<string> Seen { get; } = [];

        public ValueTask<BreachCheckResult> CheckAsync(ReadOnlyMemory<char> password, CancellationToken cancellationToken = default)
        {
            Seen.Add(password.ToString());
            return ValueTask.FromResult(BreachCheckResult.NotFound);
        }
    }
}
