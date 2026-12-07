using System.Globalization;
using System.Text.Json;
using Passium.Feedback;

namespace Passium.Tests;

/// <summary>
/// Parity tests that replay the zxcvbn 4.4.2 reference vectors and require identical guesses, scores,
/// patterns and feedback.
/// </summary>
public sealed class ZxcvbnParityTests
{
    private const double RelativeTolerance = 1e-9;

    private static readonly Lazy<(int ReferenceYear, JsonElement[] Vectors)> Data = new(Load);

    [Fact]
    internal void VectorsAreLoaded()
    {
        Assert.True(Data.Value.Vectors.Length >= 4000);
    }

    [Fact]
    internal void AllVectorsMatchReferenceImplementation()
    {
        (int referenceYear, JsonElement[] vectors) = Data.Value;
        var evaluator = new PasswordStrengthEvaluator(new PassiumOptions
        {
            Normalization = PasswordNormalization.None,
            EvaluateCompatibilityForm = false,
            MaxAnalyzedLength = PassiumOptions.MaxAnalyzedLengthLimit,
            MatchDetails = MatchDetailLevel.Full,
            ExpandContextWords = false,
            RecognizeRecentYearsAfter2019 = false,
            EvaluateKeyboardLayoutForms = false,
            TimeProvider = FixedTimeProvider.ForYear(referenceYear),
        });

        var failures = new List<string>();
        foreach (JsonElement vector in vectors)
        {
            string password = vector.GetProperty("password").GetString()!;
            string[] inputs = [.. vector.GetProperty("user_inputs").EnumerateArray().Select(e => e.GetString()!)];
            ZxcvbnEstimate actual = evaluator.Evaluate(password, inputs.Length == 0 ? null : inputs).Zxcvbn;
            var errors = new List<string>();
            CompareNumber(errors, "guesses", vector.GetProperty("guesses").GetDouble(), actual.Guesses);
            CompareNumber(errors, "guesses_log10", vector.GetProperty("guesses_log10").GetDouble(), actual.GuessesLog10);
            CompareExact(errors, "score", vector.GetProperty("score").GetInt32(), (int)actual.Score);
            CompareFeedback(errors, vector.GetProperty("feedback"), actual.Feedback);
            CompareSequence(errors, "sequence", vector.GetProperty("sequence"), actual.Sequence);
            if (errors.Count > 0)
            {
                failures.Add($"{JsonSerializer.Serialize(password)} {JsonSerializer.Serialize(inputs)}: {string.Join("; ", errors.Take(6))}");
            }
        }

        Assert.True(failures.Count == 0, $"{failures.Count} of {vectors.Length} vectors differ:\n{string.Join('\n', failures.Take(40))}");
    }

    private static void CompareFeedback(List<string> errors, JsonElement expected, PasswordFeedback actual)
    {
        CompareExact(errors, "feedback.warning", expected.GetProperty("warning").GetString(), FeedbackText.Get(actual.Warning, CultureInfo.InvariantCulture));
        string[] expectedSuggestions = [.. expected.GetProperty("suggestions").EnumerateArray().Select(e => e.GetString()!)];
        string[] actualSuggestions = [.. actual.GetSuggestionTexts(CultureInfo.InvariantCulture)];
        CompareExact(errors, "feedback.suggestions", string.Join(" | ", expectedSuggestions), string.Join(" | ", actualSuggestions));
    }

    private static void CompareSequence(List<string> errors, string path, JsonElement expected, IReadOnlyList<PatternMatch> actual)
    {
        int expectedCount = expected.GetArrayLength();
        if (expectedCount != actual.Count)
        {
            errors.Add($"{path}.length expected {expectedCount} actual {actual.Count} ({Describe(expected)} vs {string.Join(", ", actual.Select(m => m.Kind + "[" + m.Start + "," + (m.Start + m.Length - 1) + "]"))})");
            return;
        }

        int k = 0;
        foreach (JsonElement e in expected.EnumerateArray())
        {
            CompareMatch(errors, $"{path}[{k}]", e, actual[k]);
            k++;
        }
    }

    private static string Describe(JsonElement sequence) =>
        string.Join(", ", sequence.EnumerateArray().Select(m => m.GetProperty("pattern").GetString() + "[" + m.GetProperty("i").GetInt32() + "," + m.GetProperty("j").GetInt32() + "]"));

    private static void CompareMatch(List<string> errors, string path, JsonElement e, PatternMatch a)
    {
        string pattern = e.GetProperty("pattern").GetString()!;
        string expectedKind = pattern switch
        {
            "dictionary" => nameof(PatternKind.Dictionary),
            "spatial" => nameof(PatternKind.Spatial),
            "repeat" => nameof(PatternKind.Repeat),
            "sequence" => nameof(PatternKind.Sequence),
            "regex" => nameof(PatternKind.RecentYear),
            "date" => nameof(PatternKind.Date),
            "bruteforce" => nameof(PatternKind.Bruteforce),
            _ => pattern,
        };
        CompareExact(errors, path + ".pattern", expectedKind, a.Kind.ToString());
        CompareExact(errors, path + ".i", e.GetProperty("i").GetInt32(), a.Start);
        CompareExact(errors, path + ".j", e.GetProperty("j").GetInt32(), a.Start + a.Length - 1);
        CompareExact(errors, path + ".token", e.GetProperty("token").GetString(), a.Token);
        CompareNumber(errors, path + ".guesses", e.GetProperty("guesses").GetDouble(), a.Guesses ?? double.NaN);
        CompareNumber(errors, path + ".guesses_log10", e.GetProperty("guesses_log10").GetDouble(), a.GuessesLog10 ?? double.NaN);
        switch (pattern)
        {
            case "dictionary":
                CompareExact(errors, path + ".matched_word", e.GetProperty("matched_word").GetString(), a.MatchedWord);
                CompareExact(errors, path + ".rank", e.GetProperty("rank").GetInt32(), a.Rank);
                CompareExact(errors, path + ".dictionary_name", e.GetProperty("dictionary_name").GetString(), a.DictionaryName);
                CompareExact(errors, path + ".reversed", e.GetProperty("reversed").GetBoolean(), a.IsReversed);
                CompareExact(errors, path + ".l33t", e.GetProperty("l33t").GetBoolean(), a.IsL33t);
                string expectedSubs = string.Join(", ", e.GetProperty("sub").EnumerateArray().Select(p => p[0].GetString() + " -> " + p[1].GetString()));
                CompareExact(errors, path + ".sub", expectedSubs, string.Join(", ", a.Substitutions));
                break;
            case "spatial":
                CompareExact(errors, path + ".graph", e.GetProperty("graph").GetString(), a.Graph);
                CompareExact(errors, path + ".turns", e.GetProperty("turns").GetInt32(), a.Turns);
                CompareExact(errors, path + ".shifted_count", e.GetProperty("shifted_count").GetInt32(), a.ShiftedCount);
                break;
            case "repeat":
                CompareExact(errors, path + ".base_token", e.GetProperty("base_token").GetString(), a.BaseToken);
                CompareExact(errors, path + ".repeat_count", e.GetProperty("repeat_count").GetDouble(), (double)a.RepeatCount);
                CompareSequence(errors, path + ".base_matches", e.GetProperty("base_matches"), a.BaseMatches);
                break;
            case "sequence":
                CompareExact(errors, path + ".sequence_name", e.GetProperty("sequence_name").GetString(), a.SequenceName);
                CompareExact(errors, path + ".ascending", e.GetProperty("ascending").GetBoolean(), a.IsAscending);
                break;
            case "regex":
                CompareExact(errors, path + ".regex_name", e.GetProperty("regex_name").GetString(), "recent_year");
                break;
            case "date":
                CompareExact(errors, path + ".separator", e.GetProperty("separator").GetString(), a.Separator);
                CompareExact(errors, path + ".year", e.GetProperty("year").GetInt32(), a.Year);
                CompareExact(errors, path + ".month", e.GetProperty("month").GetInt32(), a.Month);
                CompareExact(errors, path + ".day", e.GetProperty("day").GetInt32(), a.Day);
                break;
            default:
                break;
        }
    }

    private static void CompareExact<T>(List<string> errors, string path, T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            errors.Add($"{path} expected {expected} actual {actual}");
        }
    }

    private static void CompareExact(List<string> errors, string path, int expected, int? actual) =>
        CompareExact<int?>(errors, path, expected, actual);

    private static void CompareNumber(List<string> errors, string path, double expected, double actual)
    {
        double scale = Math.Max(Math.Abs(expected), Math.Abs(actual));
        if (double.IsNaN(actual) || Math.Abs(expected - actual) > RelativeTolerance * Math.Max(scale, 1))
        {
            errors.Add(string.Create(CultureInfo.InvariantCulture, $"{path} expected {expected:R} actual {actual:R}"));
        }
    }

    private static (int, JsonElement[]) Load()
    {
        string path = Environment.GetEnvironmentVariable("PASSIUM_PARITY_VECTORS") is { Length: > 0 } external
            ? external
            : Path.Combine(AppContext.BaseDirectory, "Vectors", "zxcvbn-4.4.2-vectors.json");
        using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(path));
        int year = document.RootElement.GetProperty("reference_year").GetInt32();
        JsonElement[] vectors = [.. document.RootElement.GetProperty("vectors").EnumerateArray().Select(v => v.Clone())];
        return (year, vectors);
    }
}
