namespace Passium.Tests;

public sealed class PolicyTests
{
    private const string StrongPassword = "glacier-tumbleweed-oxidize-pancreas-violin";

    private static readonly PasswordStrengthEvaluator Offline = new();

    [Fact]
    public void StrongPassphraseSatisfiesTheDefaultPolicy()
    {
        PasswordValidationResult result = Offline.Validate(StrongPassword, PasswordPolicy.Default);
        Assert.True(result.IsValid, string.Join(", ", result.Violations));
    }

    [Fact]
    public void CommonShortPasswordReportsEveryViolation()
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
    public void TrivialVariantsOfBlocklistedPasswordsAreRejected(string password)
    {
        PasswordValidationResult result = Offline.Validate(password, PasswordPolicy.NistMultiFactor);
        Assert.Contains(PasswordPolicyViolation.CommonPassword, result.Violations);
    }

    [Fact]
    public void ContextSpecificWordsAreRejected()
    {
        PasswordValidationResult result = Offline.Validate("Quintessa-Blackwood", PasswordPolicy.NistMultiFactor, ["quintessa-blackwood"]);
        Assert.Contains(PasswordPolicyViolation.ContextSpecificWord, result.Violations);
    }

    [Fact]
    public void LengthIsCountedInCodePoints()
    {
        string key = char.ConvertFromUtf32(0x1F511);
        string fifteen = string.Concat(Enumerable.Repeat(key, 15));
        string fourteen = string.Concat(Enumerable.Repeat(key, 14));
        Assert.DoesNotContain(PasswordPolicyViolation.TooShort, Offline.Validate(fifteen, PasswordPolicy.Default).Violations);
        Assert.Contains(PasswordPolicyViolation.TooShort, Offline.Validate(fourteen, PasswordPolicy.Default).Violations);
    }

    [Fact]
    public void CompatibilityExpansionCannotSatisfyTheLengthRule()
    {
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions { Normalization = PasswordNormalization.Nfkc });
        PasswordValidationResult ligature = evaluator.Validate(((char)0xFDFA).ToString(), PasswordPolicy.Default);
        Assert.Contains(PasswordPolicyViolation.TooShort, ligature.Violations);
        Assert.Contains(PasswordPolicyViolation.InsufficientStrength, ligature.Violations);

        string squares = new([(char)0x3300, (char)0x3301, (char)0x3302, (char)0x3303]);
        Assert.Contains(PasswordPolicyViolation.TooShort, evaluator.Validate(squares, PasswordPolicy.Default).Violations);
    }

    [Fact]
    public void SynchronousValidationFailsClosedWhenABreachCheckerIsConfigured()
    {
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions(), new StubChecker(BreachCheckResult.NotFound));
        Assert.Contains(PasswordPolicyViolation.BreachCheckNotPerformed, evaluator.Validate(StrongPassword, PasswordPolicy.Default).Violations);
    }

    [Fact]
    public async Task RawFormIsAlsoCheckedWhenNormalizationChangesIt()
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
    public void ControlCharactersAreRejected()
    {
        PasswordValidationResult result = Offline.Validate("glacier-tumbleweed\u0000oxidize-pancreas", PasswordPolicy.Default);
        Assert.Contains(PasswordPolicyViolation.InvalidCharacters, result.Violations);
    }

    [Fact]
    public void MalformedOrOversizedInputIsRejectedBeforeAnalysis()
    {
        PasswordValidationResult malformed = Offline.Validate("glacier-tumbleweed" + (char)0xDC00, PasswordPolicy.Default);
        Assert.Equal([PasswordPolicyViolation.InvalidCharacters], malformed.Violations);
        Assert.Null(malformed.Strength);

        PasswordValidationResult oversized = Offline.Validate(new string('z', 5000), PasswordPolicy.Default);
        Assert.Equal([PasswordPolicyViolation.TooLong], oversized.Violations);
        Assert.Null(oversized.Strength);
    }

    [Fact]
    public void PasswordsLongerThanTheMaximumAreRejected()
    {
        string password = string.Concat(Enumerable.Repeat("Zq9!vR2#", 20));
        Assert.Contains(PasswordPolicyViolation.TooLong, Offline.Validate(password, PasswordPolicy.Default).Violations);
    }

    [Theory]
    [InlineData(7, 128)]
    [InlineData(15, 63)]
    [InlineData(70, 64)]
    [InlineData(15, 100_000)]
    public void NonCompliantPoliciesAreRejected(int minimum, int maximum)
    {
        var policy = new PasswordPolicy { MinimumLength = minimum, MaximumLength = maximum };
        Assert.Throws<ArgumentOutOfRangeException>(() => Offline.Validate(StrongPassword, policy));
    }

    [Fact]
    public void RequiredBreachCheckFailsWhenNotPerformed()
    {
        var policy = new PasswordPolicy { RequireBreachCheck = true };
        Assert.Contains(PasswordPolicyViolation.BreachCheckNotPerformed, Offline.Validate(StrongPassword, policy).Violations);
    }

    [Fact]
    public async Task BreachedPasswordsAreRejectedAndScoredVeryWeak()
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
    public async Task UnavailableBreachChecksFailClosedByDefault()
    {
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions(), new StubChecker(BreachCheckResult.Unavailable(BreachCheckFailure.Timeout)));
        PasswordValidationResult strict = await evaluator.ValidateAsync(StrongPassword.AsMemory(), PasswordPolicy.Default, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Contains(PasswordPolicyViolation.BreachCheckUnavailable, strict.Violations);

        var lenient = new PasswordPolicy { AllowBreachCheckFailure = true };
        PasswordValidationResult allowed = await evaluator.ValidateAsync(StrongPassword.AsMemory(), lenient, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(allowed.IsValid);
    }

    [Fact]
    public async Task ThrowingCheckersFailClosed()
    {
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions(), new ThrowingChecker());
        PasswordStrengthResult result = await evaluator.EvaluateAsync(StrongPassword.AsMemory(), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(BreachCheckStatus.Unavailable, result.Breach.Status);
        Assert.Equal(BreachCheckFailure.Other, result.Breach.Failure);
    }

    [Fact]
    public async Task CheckerReceivesTheNormalizedPassword()
    {
        var checker = new RecordingChecker();
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions(), checker);
        string decomposed = "Cafe" + (char)0x0301 + "-tumbleweed-oxidize";
        await evaluator.EvaluateAsync(decomposed.AsMemory(), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(["Caf" + (char)0x00E9 + "-tumbleweed-oxidize", decomposed], checker.Seen);
    }

    [Fact]
    public async Task CancellationIsPropagated()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions(), new CancellingChecker());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await evaluator.EvaluateAsync(StrongPassword.AsMemory(), cancellationToken: cts.Token));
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
