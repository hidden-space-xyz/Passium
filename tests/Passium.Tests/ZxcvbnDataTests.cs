using Passium.Internal.Zxcvbn;

namespace Passium.Tests;

/// <summary>
/// Unit tests for the zxcvbn dictionaries and keyboard graphs: the sorted word index and its order-preserving unit
/// encoding, dictionary ranks, dictionary name families and adjacency graphs.
/// </summary>
public sealed class ZxcvbnDataTests
{
    [Fact]
    internal void EmbeddedDataContainsEveryLanguage()
    {
        ZxcvbnData data = ZxcvbnData.Shared;
        string[] languages = ["common", "ar", "cs", "da-dk", "de", "en", "es-es", "fa", "fi", "fr", "hr", "id", "it", "ja", "ko", "ku", "nl-be", "pl", "pt-br", "ro", "ru", "th", "tr", "zh"];
        foreach (string language in languages)
        {
            Assert.Contains(data.DictionaryNames, name => name.EndsWith("-" + language, StringComparison.Ordinal));
        }

        Assert.Equal(7, data.Graphs.Count);
        int word = data.Words.Find("desarrollador");
        Assert.True(word >= 0);
        Assert.Contains(Enumerable.Range(data.Words.GetHitStart(word), data.Words.GetHitEnd(word) - data.Words.GetHitStart(word)), hit => data.DictionaryNames[data.Words.GetHitDictionary(hit)] == "wikipedia-es-es");
        Assert.Equal(-1, data.Words.Find("qzqzqzqzqzqzq"));
    }

    [Fact]
    internal void WordIndexKeepsDictionaryOrderAndTheLastRankOfDuplicates()
    {
        WordIndex index = WordIndex.Build([["alpha", "beta", "alpha", string.Empty], ["beta"]]);
        Assert.Equal(2, index.Count);
        Assert.Equal(3, index.HitCount);
        int alpha = index.Find("alpha");
        Assert.Equal(1, index.GetHitEnd(alpha) - index.GetHitStart(alpha));
        Assert.Equal((0, 3), (index.GetHitDictionary(index.GetHitStart(alpha)), index.GetHitRank(index.GetHitStart(alpha))));
        int beta = index.Find("beta");
        Assert.Equal([(0, 2), (1, 1)], Enumerable.Range(index.GetHitStart(beta), 2).Select(h => (index.GetHitDictionary(h), index.GetHitRank(h))));
        Assert.Throws<ArgumentNullException>(() => WordIndex.Build(null!));
    }

    [Fact]
    internal void WordIndexSortsWordsInUtf16OrderAndRoundTripsThem()
    {
        string pair = char.ConvertFromUtf32(0x1F3B5);
        string[] words = ["zeta", "b", string.Concat((char)0x4E2D, (char)0x6587), "ab", "a", pair, string.Concat((char)0x00F1, 'a'), string.Concat((char)0x0436), new string((char)0xFFFF, 3)];
        WordIndex index = WordIndex.Build([words]);
        string[] sorted = [.. words.Order(StringComparer.Ordinal)];
        Assert.Equal(sorted, Enumerable.Range(0, index.Count).Select(index.GetWord));
        foreach (string word in words)
        {
            int found = index.Find(word);
            Assert.True(found >= 0, word);
            Assert.True(index.EqualsWord(found, word));
            Assert.False(index.EqualsWord(found, word + "x"));
            Assert.False(index.EqualsWord(found, word.AsSpan()[..^1]));
        }

        Assert.Equal(-1, index.Find("abc"));
        Assert.Equal(-1, index.Find("zet"));
        Assert.Equal(-1, index.Find(pair.AsSpan()[..1]));
    }

    [Fact]
    internal void NarrowingAnEmptyIndexFindsNothing()
    {
        WordIndex index = WordIndex.Build([]);
        WordRange range = index.All;
        Assert.True(range.IsEmpty);
        Assert.False(index.Narrow(ref range, 'a'));
        Assert.Equal(-1, index.ExactWord(range));
        Assert.Equal(-1, index.Find("a"));
        Assert.Equal(-1, index.Find(string.Empty));
    }

    [Fact]
    internal void WordIndexRejectsWhatItCannotStore()
    {
        Assert.Throws<ArgumentException>(() => WordIndex.Build([[new string((char)0x4E2D, 86)]]));
        Assert.Throws<ArgumentException>(() => WordIndex.Build([.. Enumerable.Repeat<IReadOnlyList<string>>([], WordIndex.MaxDictionaries + 1)]));
        Assert.Equal(1, WordIndex.Build([[new string((char)0x4E2D, 85)]]).Count);
    }

    [Fact]
    internal void UnitEncodingIsCanonicalAndPreservesOrder()
    {
        char[] samples = [(char)0, (char)0x7F, (char)0x80, (char)0x1FFF, (char)0x2000, (char)0xD800, (char)0xDFFF, (char)0xFFFF, 'a', (char)0x4E2D];
        Span<byte> first = stackalloc byte[3];
        Span<byte> second = stackalloc byte[3];
        foreach (char a in samples)
        {
            int length = WordIndex.Encode(a, first);
            Assert.Equal(a < 0x80 ? 1 : a < 0x2000 ? 2 : 3, length);
            int position = 0;
            Assert.True(WordIndex.TryDecode(first[..length], ref position, out char decoded));
            Assert.Equal((a, length), (decoded, position));
            foreach (char b in samples)
            {
                int otherLength = WordIndex.Encode(b, second);
                Assert.Equal(Math.Sign(a.CompareTo(b)), Math.Sign(first[..length].SequenceCompareTo(second[..otherLength])));
            }
        }

        int start = 0;
        Assert.False(WordIndex.TryDecode([0x81], ref start, out _));
        Assert.False(WordIndex.TryDecode([0xC1, 0x00], ref start, out _));
    }

    [Theory]
    [InlineData("months", "months", true)]
    [InlineData("months-en", "months", true)]
    [InlineData("months-es-es", "months", true)]
    [InlineData("monthsX", "months", false)]
    [InlineData("month", "months", false)]
    [InlineData("diceware-common", "diceware", true)]
    internal void DictionaryFamiliesMatchTheNameOrTheNameWithASuffix(string dictionaryName, string family, bool expected)
    {
        Assert.Equal(expected, ZxcvbnData.IsDictionaryNamed(dictionaryName, family));
    }

    [Fact]
    internal void DictionaryFamiliesAreFlagged()
    {
        ZxcvbnData data = ZxcvbnData.Create(new ZxcvbnRawData(
            ["diceware-common", "passwords-common", "months-en", "chineseZodiac-zh", "commonWords-en"],
            WordIndex.Build([["abacus"], ["password"], ["january"], ["rat"], ["the"]]),
            []));
        Assert.Equal([true, false, false, false, false], Enumerable.Range(0, 5).Select(data.IsDiceware));
        Assert.Equal([false, false, true, true, false], Enumerable.Range(0, 5).Select(data.IsWordSequence));
        Assert.Throws<ArgumentNullException>(() => ZxcvbnData.Create(null!));
    }

    [Fact]
    internal void AdjacencyGraphsAcceptAnyKeyAndComputeTheirDegree()
    {
        var jcuken = new AdjacencyGraph(new RawGraph("jcuken", 2, [new RawGraphKey((char)0x0439, ["b", null]), new RawGraphKey('b', ["a", string.Empty])]));
        Assert.Equal("jcuken", jcuken.Name);
        Assert.False(jcuken.IsKeypad);
        Assert.Equal(2, jcuken.StartingPositions);
        Assert.Equal(1.0, jcuken.AverageDegree);
        Assert.Equal(["b", null], jcuken.GetNeighbors((char)0x0439).ToArray());
        Assert.Empty(jcuken.GetNeighbors('z').ToArray());

        Assert.True(new AdjacencyGraph(new RawGraph("keypadMac", 1, [new RawGraphKey('1', ["2"])])).IsKeypad);
        Assert.True(double.IsNaN(new AdjacencyGraph(new RawGraph("empty", 1, [])).AverageDegree));
        Assert.Throws<ArgumentNullException>(() => new AdjacencyGraph(null!));
        Assert.Throws<InvalidDataException>(() => new AdjacencyGraph(new RawGraph("qwerty", 1, [new RawGraphKey('a', ["b"]), new RawGraphKey('a', [null])])));
    }
}
