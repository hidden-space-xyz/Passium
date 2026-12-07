using System.Globalization;
using System.Text.Json;
using Passium.Internal.Zxcvbn;

namespace Passium.Tests;

/// <summary>
/// Parity tests that replay the zxcvbn-ts 4.3.0 reference vectors, computed with every language package, through the
/// internal engine and require identical guesses, scores and pattern sequences, and the same dictionaries, keyboard
/// graphs and l33t table.
/// </summary>
public sealed class ZxcvbnParityTests
{
    private const double RelativeTolerance = 1e-9;

    private static readonly Lazy<JsonDocument> Document = new(Load);

    private static JsonElement Root => Document.Value.RootElement;

    [Fact]
    internal void VectorsAreLoaded()
    {
        Assert.True(Root.GetProperty("vectors").GetArrayLength() >= 4000);
        Assert.Equal(PasswordToolkit.MaxLength, Root.GetProperty("maxLength").GetInt32());
        Assert.Equal(PasswordToolkit.MaxUserInputs, Root.GetProperty("maxUserInputs").GetInt32());
    }

    [Fact]
    internal void EmbeddedDataMatchesTheReferenceDictionariesAndGraphs()
    {
        ZxcvbnData data = ZxcvbnData.Shared;
        Assert.Equal(Root.GetProperty("dictionaries").EnumerateArray().Select(e => e.GetString()), data.DictionaryNames);
        Assert.Equal(Root.GetProperty("graphs").EnumerateArray().Select(e => e.GetString()), data.Graphs.Select(g => g.Name));
    }

    [Fact]
    internal void L33tTableMatchesTheReference()
    {
        var expected = Root.GetProperty("l33tTable").EnumerateObject()
            .Select(p => (p.Name, string.Join('\0', p.Value.EnumerateArray().Select(e => e.GetString()))))
            .ToList();
        var actual = ZxcvbnEngine.L33tSubstitutionTable
            .Select(entry => (entry.Letter.ToString(), string.Join('\0', entry.Substitutions)))
            .ToList();
        Assert.Equal(expected, actual);
    }

    [Fact]
    internal void AllVectorsMatchReferenceImplementation()
    {
        int referenceYear = Root.GetProperty("referenceYear").GetInt32();
        var engine = new ZxcvbnEngine(ZxcvbnData.Shared);
        JsonElement vectors = Root.GetProperty("vectors");
        var failures = new List<string>();
        foreach (JsonElement vector in vectors.EnumerateArray())
        {
            string password = vector.GetProperty("password").GetString()!;
            string[] inputs = [.. vector.GetProperty("userInputs").EnumerateArray().Select(e => e.GetString()!)];
            using UserInputIndex userInputs = UserInputIndex.Create(string.Concat(inputs), [.. inputs.Select(input => input.Length)]);
            ZxcvbnAnalysis actual = engine.Analyze(password, referenceYear, userInputs);
            var errors = new List<string>();
            CompareNumber(errors, "guesses", vector.GetProperty("guesses").GetDouble(), actual.Guesses);
            CompareNumber(errors, "guessesLog10", vector.GetProperty("guessesLog10").GetDouble(), actual.GuessesLog10);
            CompareExact(errors, "score", vector.GetProperty("score").GetInt32(), (int)actual.Score);
            CompareSequence(errors, vector.GetProperty("sequence"), actual.Sequence, password, userInputs);
            if (errors.Count > 0)
            {
                failures.Add($"{JsonSerializer.Serialize(password)}: {string.Join("; ", errors.Take(6))}");
            }
        }

        Assert.True(failures.Count == 0, $"{failures.Count} of {vectors.GetArrayLength()} vectors differ:\n{string.Join('\n', failures.Take(40))}");
    }

    private static string PatternName(ZxcvbnPattern pattern) => pattern switch
    {
        ZxcvbnPattern.WordSequence => "wordSequence",
        _ => pattern.ToString().ToLowerInvariant(),
    };

    private static void CompareSequence(List<string> errors, JsonElement expected, IReadOnlyList<ZxcvbnMatch> actual, string password, UserInputIndex userInputs)
    {
        int expectedCount = expected.GetArrayLength();
        if (expectedCount != actual.Count)
        {
            string expectedText = string.Join(", ", expected.EnumerateArray().Select(m => $"{m.GetProperty("pattern").GetString()}[{m.GetProperty("i").GetInt32()},{m.GetProperty("j").GetInt32()}]"));
            string actualText = string.Join(", ", actual.Select(m => $"{PatternName(m.Pattern)}[{m.I},{m.J}]"));
            errors.Add($"sequence.length expected {expectedCount} actual {actual.Count} ({expectedText} vs {actualText})");
            return;
        }

        int k = 0;
        foreach (JsonElement e in expected.EnumerateArray())
        {
            CompareMatch(errors, $"sequence[{k}]", e, actual[k], password, userInputs);
            k++;
        }
    }

    private static void CompareMatch(List<string> errors, string path, JsonElement e, ZxcvbnMatch a, string password, UserInputIndex userInputs)
    {
        ZxcvbnData data = ZxcvbnData.Shared;
        string pattern = e.GetProperty("pattern").GetString()!;
        CompareExact(errors, path + ".pattern", pattern, PatternName(a.Pattern));
        CompareExact(errors, path + ".i", e.GetProperty("i").GetInt32(), a.I);
        CompareExact(errors, path + ".j", e.GetProperty("j").GetInt32(), a.J);
        CompareExact(errors, path + ".token", e.GetProperty("token").GetString(), password.Substring(a.I, a.Length));
        CompareNumber(errors, path + ".guesses", e.GetProperty("guesses").GetDouble(), a.Guesses);
        CompareNumber(errors, path + ".guessesLog10", e.GetProperty("guessesLog10").GetDouble(), a.GuessesLog10);
        switch (pattern)
        {
            case "dictionary":
                CompareExact(errors, path + ".matchedWord", e.GetProperty("matchedWord").GetString(), MatchedWord(a, userInputs));
                CompareExact(errors, path + ".rank", e.GetProperty("rank").GetInt32(), a.Rank);
                CompareExact(errors, path + ".dictionaryName", e.GetProperty("dictionaryName").GetString(), data.GetDictionaryName(a.DictionaryIndex));
                CompareExact(errors, path + ".reversed", e.GetProperty("reversed").GetBoolean(), a.Reversed);
                CompareExact(errors, path + ".l33t", e.GetProperty("l33t").GetBoolean(), a.L33t);
                CompareNumber(errors, path + ".baseGuesses", e.GetProperty("baseGuesses").GetDouble(), a.BaseGuesses);
                CompareNumber(errors, path + ".uppercaseVariations", e.GetProperty("uppercaseVariations").GetDouble(), a.UppercaseVariations);
                CompareNumber(errors, path + ".l33tVariations", e.GetProperty("l33tVariations").GetDouble(), a.L33tVariations);
                string expectedSubs = string.Join(", ", e.GetProperty("subs").EnumerateArray().Select(p => p[0].GetString() + "=" + p[1].GetString()));
                CompareExact(errors, path + ".subs", expectedSubs, string.Join(", ", a.Substitutions.Select(s => s.Letter + "=" + s.Substitution)));
                break;
            case "spatial":
                CompareExact(errors, path + ".graph", e.GetProperty("graph").GetString(), data.Graphs[a.GraphIndex].Name);
                CompareExact(errors, path + ".turns", e.GetProperty("turns").GetInt32(), a.Turns);
                CompareExact(errors, path + ".shiftedCount", e.GetProperty("shiftedCount").GetInt32(), a.ShiftedCount);
                break;
            case "repeat":
                CompareExact(errors, path + ".baseToken", e.GetProperty("baseToken").GetString(), password.Substring(a.I, a.BaseLength));
                CompareNumber(errors, path + ".baseGuesses", e.GetProperty("baseGuesses").GetDouble(), a.BaseGuesses);
                CompareExact(errors, path + ".repeatCount", e.GetProperty("repeatCount").GetDouble(), (double)a.RepeatCount);
                break;
            case "sequence":
                CompareExact(errors, path + ".sequenceName", e.GetProperty("sequenceName").GetString(), a.SequenceName.ToString().ToLowerInvariant());
                CompareExact(errors, path + ".sequenceSpace", e.GetProperty("sequenceSpace").GetInt32(), a.SequenceSpace);
                CompareExact(errors, path + ".ascending", e.GetProperty("ascending").GetBoolean(), a.Ascending);
                break;
            case "regex":
                CompareExact(errors, path + ".regexName", e.GetProperty("regexName").GetString(), "recentYear");
                break;
            case "date":
                CompareExact(errors, path + ".separator", e.GetProperty("separator").GetString(), a.Separator == '\0' ? string.Empty : a.Separator.ToString());
                CompareExact(errors, path + ".year", e.GetProperty("year").GetInt32(), a.Year);
                CompareExact(errors, path + ".month", e.GetProperty("month").GetInt32(), a.Month);
                CompareExact(errors, path + ".day", e.GetProperty("day").GetInt32(), a.Day);
                break;
            case "wordSequence":
                CompareExact(errors, path + ".words", string.Join('|', e.GetProperty("words").EnumerateArray().Select(w => w.GetString())), string.Join('|', a.Components.Select(c => MatchedWord(c, userInputs))));
                CompareExact(errors, path + ".wordCount", e.GetProperty("wordCount").GetInt32(), a.Components.Count);
                CompareExact(errors, path + ".dictionaryName", e.GetProperty("dictionaryName").GetString(), data.GetDictionaryName(a.DictionaryIndex));
                CompareExact(errors, path + ".ascending", e.GetProperty("ascending").GetBoolean(), a.Ascending);
                CompareExact(errors, path + ".separators", string.Join('|', e.GetProperty("separators").EnumerateArray().Select(s => s.GetString())), string.Join('|', a.Gaps.Select(g => password.Substring(g.Start, g.Length))));
                break;
            default:
                break;
        }
    }

    private static string MatchedWord(ZxcvbnMatch match, UserInputIndex userInputs) =>
        match.Word >= 0 ? ZxcvbnData.Shared.Words.GetWord(match.Word) : userInputs.Words.GetWord(match.UserInputWord);

    private static void CompareExact<T>(List<string> errors, string path, T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            errors.Add($"{path} expected {expected} actual {actual}");
        }
    }

    private static void CompareNumber(List<string> errors, string path, double expected, double actual)
    {
        double scale = Math.Max(Math.Abs(expected), Math.Abs(actual));
        if (double.IsNaN(actual) || Math.Abs(expected - actual) > RelativeTolerance * Math.Max(scale, 1))
        {
            errors.Add(string.Create(CultureInfo.InvariantCulture, $"{path} expected {expected:R} actual {actual:R}"));
        }
    }

    private static JsonDocument Load()
    {
        string path = Environment.GetEnvironmentVariable("PASSIUM_PARITY_VECTORS") is { Length: > 0 } external
            ? external
            : Path.Combine(AppContext.BaseDirectory, "Vectors", "zxcvbn-ts-4.3.0-vectors.json");
        return JsonDocument.Parse(File.ReadAllBytes(path));
    }
}
