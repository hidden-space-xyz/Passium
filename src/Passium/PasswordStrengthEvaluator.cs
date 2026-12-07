using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Passium.Breach;
using Passium.Feedback;
using Passium.Internal;
using Passium.Internal.Markov;
using Passium.Internal.Text;
using Passium.Internal.Zxcvbn;
using Passium.Policy;

namespace Passium;

/// <summary>
/// Evaluates password strength by combining a zxcvbn 4.4.2 port, a character-level Markov model and, optionally,
/// a breach corpus check. Instances are immutable, thread-safe and intended to be reused (register as a singleton).
/// </summary>
/// <remarks>
/// The password is never stored, logged or included in results (unless <see cref="MatchDetailLevel.Full"/> is
/// requested). Internal copies of the password text live in pinned buffers that are zeroed after use; derived metadata
/// such as match positions, dictionary ranks and dates lives in ordinary managed objects until they are collected.
/// Pass passwords as spans or memory to avoid creating additional immutable string copies.
/// </remarks>
public sealed class PasswordStrengthEvaluator
{
    private const int MinExpandedTokenLength = 3;
    private const int MaxContextWordLength = 256;

    private readonly PassiumOptions _options;
    private readonly ZxcvbnEngine _engine;
    private readonly MarkovModel _markov;
    private readonly IBreachedPasswordChecker? _breachChecker;

    /// <summary>Creates an offline evaluator with the default options.</summary>
    public PasswordStrengthEvaluator()
        : this(new PassiumOptions())
    {
    }

    /// <summary>Creates an evaluator.</summary>
    /// <param name="options">The options.</param>
    /// <param name="breachChecker">
    /// An optional breach corpus checker, such as <see cref="PwnedPasswordsClient"/>, used by the asynchronous methods.
    /// </param>
    /// <exception cref="ArgumentException">The options are invalid.</exception>
    /// <exception cref="InvalidDataException">The embedded data failed its integrity check.</exception>
    public PasswordStrengthEvaluator(PassiumOptions options, IBreachedPasswordChecker? breachChecker = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate(nameof(options));
        _options = options;
        _engine = new ZxcvbnEngine(
            ZxcvbnData.Shared,
            NormalizeWordLists(options.AdditionalWordLists, options.Normalization),
            options.RecognizeRecentYearsAfter2019 ? RecentYearPattern.Extended : RecentYearPattern.Legacy);
        _markov = MarkovModel.Shared;
        _breachChecker = breachChecker;
    }

    /// <summary>Gets a value indicating whether a breach checker is configured.</summary>
    public bool HasBreachChecker => _breachChecker is not null;

    /// <summary>Evaluates a password offline (no breach check).</summary>
    /// <param name="password">The password.</param>
    /// <param name="contextWords">
    /// Context-specific words such as the user name, e-mail address, real name or service name (NIST SP 800-63B-4).
    /// </param>
    /// <returns>The evaluation.</returns>
    /// <exception cref="ArgumentException">The password exceeds <see cref="PassiumOptions.MaxInputLength"/> or is not well-formed UTF-16.</exception>
    public PasswordStrengthResult Evaluate(ReadOnlySpan<char> password, IEnumerable<string>? contextWords = null)
    {
        EnsureEvaluable(password);
        using SensitiveBuffer<char> normalized = PasswordText.Normalize(password, _options.Normalization);
        return EvaluateCore(password, normalized.Span, contextWords, BreachCheckResult.NotChecked);
    }

    /// <summary>Evaluates a password, including the breach check when a checker is configured.</summary>
    /// <param name="password">The password.</param>
    /// <param name="contextWords">Context-specific words such as the user name, e-mail address or service name.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The evaluation.</returns>
    /// <exception cref="ArgumentException">The password exceeds <see cref="PassiumOptions.MaxInputLength"/> or is not well-formed UTF-16.</exception>
    public async Task<PasswordStrengthResult> EvaluateAsync(ReadOnlyMemory<char> password, IEnumerable<string>? contextWords = null, CancellationToken cancellationToken = default)
    {
        EnsureEvaluable(password.Span);
        using SensitiveBuffer<char> normalized = PasswordText.Normalize(password.Span, _options.Normalization);
        BreachCheckResult breach = await CheckBreachAsync(password, normalized.Memory, cancellationToken).ConfigureAwait(false);
        return EvaluateCore(password.Span, normalized.Span, contextWords, breach);
    }

    /// <summary>
    /// Validates a password against a policy without a breach check. When a breach checker is configured, the result
    /// always contains <see cref="PasswordPolicyViolation.BreachCheckNotPerformed"/>; use
    /// <see cref="ValidateAsync(ReadOnlyMemory{char}, PasswordPolicy, IEnumerable{string}?, CancellationToken)"/> instead.
    /// </summary>
    /// <param name="password">The password.</param>
    /// <param name="policy">The policy.</param>
    /// <param name="contextWords">Context-specific words such as the user name, e-mail address or service name.</param>
    /// <returns>The validation result, listing every violated rule.</returns>
    /// <exception cref="ArgumentException">The policy is invalid.</exception>
    public PasswordValidationResult Validate(ReadOnlySpan<char> password, PasswordPolicy policy, IEnumerable<string>? contextWords = null)
    {
        ArgumentNullException.ThrowIfNull(policy);
        policy.Validate(_options.MaxInputLength, nameof(policy));
        if (TryRejectBeforeAnalysis(password, out PasswordValidationResult? rejected))
        {
            return rejected;
        }

        using SensitiveBuffer<char> normalized = PasswordText.Normalize(password, _options.Normalization);
        PasswordStrengthResult strength = EvaluateCore(password, normalized.Span, contextWords, BreachCheckResult.NotChecked);
        return new PasswordValidationResult(CollectViolations(normalized.Span, policy, strength), strength);
    }

    /// <summary>Validates a password against a policy, including the breach check when a checker is configured.</summary>
    /// <param name="password">The password.</param>
    /// <param name="policy">The policy.</param>
    /// <param name="contextWords">Context-specific words such as the user name, e-mail address or service name.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The validation result, listing every violated rule.</returns>
    /// <exception cref="ArgumentException">The policy is invalid.</exception>
    public async Task<PasswordValidationResult> ValidateAsync(ReadOnlyMemory<char> password, PasswordPolicy policy, IEnumerable<string>? contextWords = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(policy);
        policy.Validate(_options.MaxInputLength, nameof(policy));
        if (TryRejectBeforeAnalysis(password.Span, out PasswordValidationResult? rejected))
        {
            return rejected;
        }

        using SensitiveBuffer<char> normalized = PasswordText.Normalize(password.Span, _options.Normalization);
        BreachCheckResult breach = await CheckBreachAsync(password, normalized.Memory, cancellationToken).ConfigureAwait(false);
        PasswordStrengthResult strength = EvaluateCore(password.Span, normalized.Span, contextWords, breach);
        return new PasswordValidationResult(CollectViolations(normalized.Span, policy, strength), strength);
    }

    private void EnsureEvaluable(ReadOnlySpan<char> password)
    {
        if (password.Length > _options.MaxInputLength)
        {
            throw new ArgumentException($"The password exceeds the maximum input length of {_options.MaxInputLength} UTF-16 code units.", nameof(password));
        }

        if (!PasswordText.IsWellFormedUtf16(password))
        {
            throw new ArgumentException("The password is not well-formed UTF-16.", nameof(password));
        }
    }

    private bool TryRejectBeforeAnalysis(ReadOnlySpan<char> password, [NotNullWhen(true)] out PasswordValidationResult? result)
    {
        if (password.Length > _options.MaxInputLength)
        {
            result = new PasswordValidationResult([PasswordPolicyViolation.TooLong], null);
            return true;
        }

        if (!PasswordText.IsWellFormedUtf16(password))
        {
            result = new PasswordValidationResult([PasswordPolicyViolation.InvalidCharacters], null);
            return true;
        }

        result = null;
        return false;
    }

    private List<PasswordPolicyViolation> CollectViolations(ReadOnlySpan<char> normalized, PasswordPolicy policy, PasswordStrengthResult strength)
    {
        var violations = new List<PasswordPolicyViolation>();
        if (strength.ShortestFormLength < policy.MinimumLength)
        {
            violations.Add(PasswordPolicyViolation.TooShort);
        }

        if (strength.Length > policy.MaximumLength)
        {
            violations.Add(PasswordPolicyViolation.TooLong);
        }

        if (policy.RejectControlCharacters && PasswordText.ContainsControlCharacters(normalized))
        {
            violations.Add(PasswordPolicyViolation.InvalidCharacters);
        }

        if (strength.IsWholeDictionaryWord)
        {
            violations.Add(PasswordPolicyViolation.CommonPassword);
        }

        if (strength.IsWholeContextWord)
        {
            violations.Add(PasswordPolicyViolation.ContextSpecificWord);
        }

        switch (strength.Breach.Status)
        {
            case BreachCheckStatus.Found:
                violations.Add(PasswordPolicyViolation.Breached);
                break;
            case BreachCheckStatus.Unavailable when !policy.AllowBreachCheckFailure:
                violations.Add(PasswordPolicyViolation.BreachCheckUnavailable);
                break;
            case BreachCheckStatus.NotChecked when policy.RequireBreachCheck || _breachChecker is not null:
                violations.Add(PasswordPolicyViolation.BreachCheckNotPerformed);
                break;
            default:
                break;
        }

        if (strength.Score < policy.MinimumScore)
        {
            violations.Add(PasswordPolicyViolation.InsufficientStrength);
        }

        return violations;
    }

    private async Task<BreachCheckResult> CheckBreachAsync(ReadOnlyMemory<char> original, ReadOnlyMemory<char> normalized, CancellationToken cancellationToken)
    {
        if (_breachChecker is null)
        {
            return BreachCheckResult.NotChecked;
        }

        BreachCheckResult primary = await CheckOneAsync(_breachChecker, normalized, cancellationToken).ConfigureAwait(false);
        if (primary.Status == BreachCheckStatus.Found || original.Span.SequenceEqual(normalized.Span))
        {
            return primary;
        }

        BreachCheckResult raw = await CheckOneAsync(_breachChecker, original, cancellationToken).ConfigureAwait(false);
        if (raw.Status == BreachCheckStatus.Found || primary.Status != BreachCheckStatus.Unavailable)
        {
            return raw.Status == BreachCheckStatus.NotFound ? primary : raw;
        }

        return primary;
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "A failing third-party checker must fail closed as Unavailable instead of crashing the caller.")]
    private static async Task<BreachCheckResult> CheckOneAsync(IBreachedPasswordChecker checker, ReadOnlyMemory<char> password, CancellationToken cancellationToken)
    {
        try
        {
            BreachCheckResult? result = await checker.CheckAsync(password, cancellationToken).ConfigureAwait(false);
            return result ?? BreachCheckResult.Unavailable(BreachCheckFailure.Other);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return BreachCheckResult.Unavailable(BreachCheckFailure.Other);
        }
    }

    private PasswordStrengthResult EvaluateCore(ReadOnlySpan<char> original, ReadOnlySpan<char> normalized, IEnumerable<string>? contextWords, BreachCheckResult breach)
    {
        RankedTrie? userInputs = BuildContextWords(contextWords);
        int referenceYear = _options.TimeProvider.GetUtcNow().Year;

        CoreEvaluation chosen = Analyze(normalized, userInputs, referenceYear);
        bool alternateWeaker = false;
        bool wholeDictionary = chosen.IsWholeDictionaryWord;
        bool wholeContext = chosen.IsWholeContextWord;
        int shortestLength = PasswordText.CountCodePoints(normalized);
        var forms = new List<SensitiveBuffer<char>>();
        try
        {
            AddAlternateForms(original, forms);
            for (int k = 0; k < forms.Count; k++)
            {
                ReadOnlySpan<char> form = forms[k].Span;
                if (form.SequenceEqual(normalized) || IsDuplicateForm(forms, k))
                {
                    continue;
                }

                shortestLength = Math.Min(shortestLength, PasswordText.CountCodePoints(form));
                CoreEvaluation alternative = Analyze(form, userInputs, referenceYear);
                wholeDictionary |= alternative.IsWholeDictionaryWord;
                wholeContext |= alternative.IsWholeContextWord;
                if (alternative.GuessesLog10 < chosen.GuessesLog10)
                {
                    chosen = alternative;
                    alternateWeaker = true;
                }
            }
        }
        finally
        {
            foreach (SensitiveBuffer<char> form in forms)
            {
                form.Dispose();
            }
        }

        PasswordScore score = chosen.Score;
        StrengthEstimator limiting = chosen.LimitingEstimator;
        PasswordFeedback feedback = chosen.Feedback;
        if (breach.Status == BreachCheckStatus.Found)
        {
            score = PasswordScore.VeryWeak;
            limiting = StrengthEstimator.BreachCorpus;
            feedback = new PasswordFeedback(FeedbackWarning.BreachedPassword, [FeedbackSuggestion.UseUniquePassword, FeedbackSuggestion.UseFewWords]);
        }

        return new PasswordStrengthResult(
            score,
            chosen.Guesses,
            chosen.GuessesLog10,
            limiting,
            chosen.Zxcvbn,
            chosen.Markov,
            breach,
            feedback,
            PasswordText.CountCodePoints(normalized),
            chosen.AnalyzedLength,
            chosen.IsTruncated,
            alternateWeaker)
        {
            IsWholeDictionaryWord = wholeDictionary,
            IsWholeContextWord = wholeContext,
            ShortestFormLength = shortestLength,
        };
    }

    private void AddAlternateForms(ReadOnlySpan<char> original, List<SensitiveBuffer<char>> forms)
    {
        using SensitiveBuffer<char> canonical = PasswordText.Normalize(original, PasswordNormalization.Nfc);
        if (_options.Normalization == PasswordNormalization.Nfkc)
        {
            forms.Add(PasswordText.Normalize(canonical.Span, PasswordNormalization.None));
        }

        if (_options.EvaluateCompatibilityForm)
        {
            forms.Add(PasswordText.Normalize(original, PasswordNormalization.Nfkc));
        }

        if (_options.EvaluateKeyboardLayoutForms && KeyboardLayouts.ContainsMappableCharacters(canonical.Span))
        {
            var mapped = new SensitiveBuffer<char>(canonical.Length);
            forms.Add(mapped);
            KeyboardLayouts.MapToQwerty(canonical.Span, mapped.Span);
        }
    }

    private static bool IsDuplicateForm(List<SensitiveBuffer<char>> forms, int index)
    {
        for (int k = 0; k < index; k++)
        {
            if (forms[k].Span.SequenceEqual(forms[index].Span))
            {
                return true;
            }
        }

        return false;
    }

    private CoreEvaluation Analyze(ReadOnlySpan<char> text, RankedTrie? userInputs, int referenceYear)
    {
        int analyzedLength = PasswordText.AnalysisLength(text, _options.MaxAnalyzedLength);
        ReadOnlySpan<char> analyzed = text[..analyzedLength];
        bool complete = analyzedLength == text.Length;

        ZxcvbnAnalysis zxcvbn = _engine.Analyze(analyzed, userInputs, referenceYear);
        double bits = _markov.ComputeBits(analyzed);
        var markov = new MarkovEstimate(bits, _markov.EstimateGuessesLog10(bits));

        bool markovLimits = markov.GuessesLog10 < zxcvbn.GuessesLog10;
        double guesses = markovLimits ? markov.Guesses : zxcvbn.Guesses;
        double guessesLog10 = markovLimits ? markov.GuessesLog10 : zxcvbn.GuessesLog10;
        PasswordScore score = ZxcvbnMath.GuessesToScore(guesses);

        ZxcvbnFeedbackResult combined = ZxcvbnFeedback.GetFeedback(_engine, analyzed, score, zxcvbn.Sequence);
        FeedbackWarning warning = combined.Warning;
        var suggestions = new List<FeedbackSuggestion>(combined.Suggestions);
        if (markovLimits && score <= PasswordScore.Fair && warning == FeedbackWarning.None)
        {
            warning = FeedbackWarning.PredictablePattern;
            if (!suggestions.Contains(FeedbackSuggestion.AvoidCommonPatterns))
            {
                suggestions.Add(FeedbackSuggestion.AvoidCommonPatterns);
            }
        }

        var zxcvbnEstimate = new ZxcvbnEstimate(
            zxcvbn.Guesses,
            zxcvbn.GuessesLog10,
            zxcvbn.Score,
            BuildSequence(zxcvbn.Sequence, analyzed),
            new PasswordFeedback(zxcvbn.Feedback.Warning, zxcvbn.Feedback.Suggestions));

        return new CoreEvaluation(
            score,
            guesses,
            guessesLog10,
            markovLimits ? StrengthEstimator.Markov : StrengthEstimator.Zxcvbn,
            zxcvbnEstimate,
            markov,
            new PasswordFeedback(warning, suggestions),
            analyzedLength,
            !complete,
            complete && zxcvbn.IsWholeDictionaryWord,
            complete && zxcvbn.IsWholeUserInput);
    }

    private static List<RankedWordList> NormalizeWordLists(IReadOnlyList<RankedWordList> lists, PasswordNormalization normalization)
    {
        var normalized = new List<RankedWordList>(lists.Count);
        foreach (RankedWordList list in lists)
        {
            normalized.Add(normalization == PasswordNormalization.None
                ? list
                : new RankedWordList(list.Name, list.Words.Select(word => NormalizeText(word, normalization))));
        }

        return normalized;
    }

    private static string NormalizeText(string text, PasswordNormalization normalization) => normalization switch
    {
        PasswordNormalization.Nfc => text.Normalize(System.Text.NormalizationForm.FormC),
        PasswordNormalization.Nfkc => text.Normalize(System.Text.NormalizationForm.FormKC),
        _ => text,
    };

    private RankedTrie? BuildContextWords(IEnumerable<string>? contextWords)
    {
        if (contextWords is null)
        {
            return null;
        }

        var inputs = new List<string>();
        foreach (string? word in contextWords)
        {
            if (inputs.Count >= PassiumOptions.MaxContextWords)
            {
                break;
            }

            if (string.IsNullOrEmpty(word) || !PasswordText.IsWellFormedUtf16(word))
            {
                continue;
            }

            string bounded = word[..PasswordText.AnalysisLength(word, MaxContextWordLength)];
            inputs.Add(NormalizeText(bounded, _options.Normalization).ToLowerInvariant());
        }

        if (_options.ExpandContextWords)
        {
            var seen = new HashSet<string>(inputs, StringComparer.Ordinal);
            int originalCount = inputs.Count;
            for (int k = 0; k < originalCount; k++)
            {
                foreach (string token in SplitAlphanumeric(inputs[k]))
                {
                    if (token.Length >= MinExpandedTokenLength && seen.Add(token))
                    {
                        inputs.Add(token);
                    }
                }
            }
        }

        return _engine.BuildUserInputs(inputs);
    }

    private static List<string> SplitAlphanumeric(string text)
    {
        var tokens = new List<string>();
        int start = -1;
        for (int k = 0; k <= text.Length; k++)
        {
            bool isWordChar = k < text.Length && (char.IsLetterOrDigit(text[k]) || char.IsSurrogate(text[k]));
            if (isWordChar && start < 0)
            {
                start = k;
            }
            else if (!isWordChar && start >= 0)
            {
                tokens.Add(text[start..k]);

                start = -1;
            }
        }

        return tokens;
    }

    private PatternMatch[] BuildSequence(IReadOnlyList<ZxcvbnMatch> sequence, ReadOnlySpan<char> text)
    {
        if (_options.MatchDetails == MatchDetailLevel.None)
        {
            return [];
        }

        var result = new PatternMatch[sequence.Count];
        for (int k = 0; k < result.Length; k++)
        {
            result[k] = ToPublic(sequence[k], text);
        }

        return result;
    }

    private PatternMatch ToPublic(ZxcvbnMatch match, ReadOnlySpan<char> text)
    {
        bool full = _options.MatchDetails == MatchDetailLevel.Full;
        ReadOnlySpan<char> token = text.Slice(match.I, match.Length);
        IReadOnlyList<PatternMatch> baseMatches = [];
        if (match.Pattern == ZxcvbnPattern.Repeat)
        {
            ReadOnlySpan<char> baseToken = text.Slice(match.I, match.BaseLength);
            var converted = new PatternMatch[match.BaseMatches.Count];
            for (int k = 0; k < converted.Length; k++)
            {
                converted[k] = ToPublic(match.BaseMatches[k], baseToken);
            }

            baseMatches = converted;
        }

        bool isDictionary = match.Pattern == ZxcvbnPattern.Dictionary;
        bool isDate = match.Pattern == ZxcvbnPattern.Date;
        return new PatternMatch
        {
            Kind = match.Pattern switch
            {
                ZxcvbnPattern.Dictionary => PatternKind.Dictionary,
                ZxcvbnPattern.Spatial => PatternKind.Spatial,
                ZxcvbnPattern.Repeat => PatternKind.Repeat,
                ZxcvbnPattern.Sequence => PatternKind.Sequence,
                ZxcvbnPattern.Regex => PatternKind.RecentYear,
                ZxcvbnPattern.Date => PatternKind.Date,
                _ => PatternKind.Bruteforce,
            },
            Start = match.I,
            Length = match.Length,
            Guesses = full ? match.Guesses : null,
            GuessesLog10 = full ? match.GuessesLog10 : null,
            DictionaryName = isDictionary ? _engine.GetDictionaryName(match.DictionaryIndex) : null,
            IsReversed = match.Reversed,
            IsL33t = match.L33t,
            Graph = match.Pattern == ZxcvbnPattern.Spatial ? _engine.Data.Graphs[match.GraphIndex].Name : null,
            Turns = match.Turns,
            ShiftedCount = match.ShiftedCount,
            RepeatCount = match.RepeatCount,
            BaseMatches = baseMatches,
            SequenceName = match.Pattern == ZxcvbnPattern.Sequence ? match.SequenceName.ToString().ToLowerInvariant() : null,
            IsAscending = match.Ascending,
            HasSeparator = isDate && match.Separator != '\0',
            Token = full ? token.ToString() : null,
            MatchedWord = full && isDictionary ? MatchedWord(match, token) : null,
            Rank = full && isDictionary ? match.Rank : null,
            Substitutions = full ? FormatSubstitutions(match.Substitutions) : [],
            BaseToken = full && match.Pattern == ZxcvbnPattern.Repeat ? text.Slice(match.I, match.BaseLength).ToString() : null,
            Year = full && (isDate || match.Pattern == ZxcvbnPattern.Regex) ? match.Year : null,
            Month = full && isDate ? match.Month : null,
            Day = full && isDate ? match.Day : null,
            Separator = full && isDate ? (match.Separator == '\0' ? string.Empty : match.Separator.ToString()) : null,
        };
    }

    private static string MatchedWord(ZxcvbnMatch match, ReadOnlySpan<char> token)
    {
        var word = new char[token.Length];
        for (int k = 0; k < token.Length; k++)
        {
            char c = token[k];
            foreach (L33tSubstitution substitution in match.Substitutions)
            {
                if (substitution.Substituted == c)
                {
                    c = substitution.Letter;
                    break;
                }
            }

            word[k] = char.ToLowerInvariant(c);
        }

        if (match.Reversed)
        {
            Array.Reverse(word);
        }

        return new string(word);
    }

    private static string[] FormatSubstitutions(IReadOnlyList<L33tSubstitution> substitutions)
    {
        var formatted = new string[substitutions.Count];
        for (int k = 0; k < formatted.Length; k++)
        {
            formatted[k] = string.Create(CultureInfo.InvariantCulture, $"{substitutions[k].Substituted} -> {substitutions[k].Letter}");
        }

        return formatted;
    }

    private sealed record CoreEvaluation(
        PasswordScore Score,
        double Guesses,
        double GuessesLog10,
        StrengthEstimator LimitingEstimator,
        ZxcvbnEstimate Zxcvbn,
        MarkovEstimate Markov,
        PasswordFeedback Feedback,
        int AnalyzedLength,
        bool IsTruncated,
        bool IsWholeDictionaryWord,
        bool IsWholeContextWord);
}
