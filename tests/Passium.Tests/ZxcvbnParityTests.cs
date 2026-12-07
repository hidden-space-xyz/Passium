using System.Globalization;
using System.Text.Json;
using Passium.Internal.Zxcvbn;

namespace Passium.Tests;

/// <summary>
/// Parity tests that replay the zxcvbn 4.4.2 reference vectors through the internal engine and require identical
/// guesses, scores and pattern sequences.
/// </summary>
public sealed class ZxcvbnParityTests
{
    private const double RelativeTolerance = 1e-9;
    private const int MaxUserInputLength = 256;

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
        var engine = new ZxcvbnEngine(ZxcvbnData.Shared, RecentYearPattern.Legacy);

        var failures = new List<string>();
        foreach (JsonElement vector in vectors)
        {
            string password = vector.GetProperty("password").GetString()!;
            string[] inputs = [.. vector.GetProperty("user_inputs").EnumerateArray().Select(e => e.GetString()!)];
            ZxcvbnAnalysis actual = engine.Analyze(password, BuildUserInputs(inputs), referenceYear);
            var errors = new List<string>();
            CompareNumber(errors, "guesses", vector.GetProperty("guesses").GetDouble(), actual.Guesses);
            CompareNumber(errors, "guesses_log10", vector.GetProperty("guesses_log10").GetDouble(), actual.GuessesLog10);
            CompareExact(errors, "score", vector.GetProperty("score").GetInt32(), (int)actual.Score);
            CompareSequence(errors, "sequence", vector.GetProperty("sequence"), actual.Sequence, password);
            if (errors.Count > 0)
            {
                failures.Add($"{JsonSerializer.Serialize(password)} {JsonSerializer.Serialize(inputs)}: {string.Join("; ", errors.Take(6))}");
            }
        }

        Assert.True(failures.Count == 0, $"{failures.Count} of {vectors.Length} vectors differ:\n{string.Join('\n', failures.Take(40))}");
    }

    private static RankedTrie? BuildUserInputs(string[] inputs)
    {
        string[] lowercase = [.. inputs
            .Where(input => input.Length > 0)
            .Select(input => input[..Math.Min(input.Length, MaxUserInputLength)].ToLowerInvariant())];
        if (lowercase.Length == 0)
        {
            return null;
        }

        RankedTrie trie = RankedTrie.Build([lowercase], ZxcvbnData.Shared.DictionaryNames.Count);
        return trie.IsEmpty ? null : trie;
    }

    private static string DictionaryName(int index) =>
        index < ZxcvbnData.Shared.DictionaryNames.Count ? ZxcvbnData.Shared.DictionaryNames[index] : "user_inputs";

    private static void CompareSequence(List<string> errors, string path, JsonElement expected, IReadOnlyList<ZxcvbnMatch> actual, string text)
    {
        int expectedCount = expected.GetArrayLength();
        if (expectedCount != actual.Count)
        {
            errors.Add($"{path}.length expected {expectedCount} actual {actual.Count} ({Describe(expected)} vs {string.Join(", ", actual.Select(m => m.Pattern + "[" + m.I + "," + m.J + "]"))})");
            return;
        }

        int k = 0;
        foreach (JsonElement e in expected.EnumerateArray())
        {
            CompareMatch(errors, $"{path}[{k}]", e, actual[k], text);
            k++;
        }
    }

    private static string Describe(JsonElement sequence) =>
        string.Join(", ", sequence.EnumerateArray().Select(m => m.GetProperty("pattern").GetString() + "[" + m.GetProperty("i").GetInt32() + "," + m.GetProperty("j").GetInt32() + "]"));

    private static void CompareMatch(List<string> errors, string path, JsonElement e, ZxcvbnMatch a, string text)
    {
        string pattern = e.GetProperty("pattern").GetString()!;
        string token = text.Substring(a.I, a.Length);
        CompareExact(errors, path + ".pattern", pattern, a.Pattern.ToString().ToLowerInvariant());
        CompareExact(errors, path + ".i", e.GetProperty("i").GetInt32(), a.I);
        CompareExact(errors, path + ".j", e.GetProperty("j").GetInt32(), a.J);
        CompareExact(errors, path + ".token", e.GetProperty("token").GetString(), token);
        CompareNumber(errors, path + ".guesses", e.GetProperty("guesses").GetDouble(), a.Guesses);
        CompareNumber(errors, path + ".guesses_log10", e.GetProperty("guesses_log10").GetDouble(), a.GuessesLog10);
        switch (pattern)
        {
            case "dictionary":
                CompareExact(errors, path + ".matched_word", e.GetProperty("matched_word").GetString(), MatchedWord(a, token));
                CompareExact(errors, path + ".rank", e.GetProperty("rank").GetInt32(), a.Rank);
                CompareExact(errors, path + ".dictionary_name", e.GetProperty("dictionary_name").GetString(), DictionaryName(a.DictionaryIndex));
                CompareExact(errors, path + ".reversed", e.GetProperty("reversed").GetBoolean(), a.Reversed);
                CompareExact(errors, path + ".l33t", e.GetProperty("l33t").GetBoolean(), a.L33t);
                string expectedSubs = string.Join(", ", e.GetProperty("sub").EnumerateArray().Select(p => p[0].GetString() + " -> " + p[1].GetString()));
                CompareExact(errors, path + ".sub", expectedSubs, string.Join(", ", a.Substitutions.Select(s => s.Substituted + " -> " + s.Letter)));
                break;
            case "spatial":
                CompareExact(errors, path + ".graph", e.GetProperty("graph").GetString(), ZxcvbnData.Shared.Graphs[a.GraphIndex].Name);
                CompareExact(errors, path + ".turns", e.GetProperty("turns").GetInt32(), a.Turns);
                CompareExact(errors, path + ".shifted_count", e.GetProperty("shifted_count").GetInt32(), a.ShiftedCount);
                break;
            case "repeat":
                string baseToken = text.Substring(a.I, a.BaseLength);
                CompareExact(errors, path + ".base_token", e.GetProperty("base_token").GetString(), baseToken);
                CompareExact(errors, path + ".repeat_count", e.GetProperty("repeat_count").GetDouble(), (double)a.RepeatCount);
                CompareSequence(errors, path + ".base_matches", e.GetProperty("base_matches"), a.BaseMatches, baseToken);
                break;
            case "sequence":
                CompareExact(errors, path + ".sequence_name", e.GetProperty("sequence_name").GetString(), a.SequenceName.ToString().ToLowerInvariant());
                CompareExact(errors, path + ".ascending", e.GetProperty("ascending").GetBoolean(), a.Ascending);
                break;
            case "regex":
                CompareExact(errors, path + ".regex_name", e.GetProperty("regex_name").GetString(), "recent_year");
                break;
            case "date":
                CompareExact(errors, path + ".separator", e.GetProperty("separator").GetString(), a.Separator == '\0' ? string.Empty : a.Separator.ToString());
                CompareExact(errors, path + ".year", e.GetProperty("year").GetInt32(), a.Year);
                CompareExact(errors, path + ".month", e.GetProperty("month").GetInt32(), a.Month);
                CompareExact(errors, path + ".day", e.GetProperty("day").GetInt32(), a.Day);
                break;
            default:
                break;
        }
    }

    private static string MatchedWord(ZxcvbnMatch match, string token)
    {
        char[] word = new char[token.Length];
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
