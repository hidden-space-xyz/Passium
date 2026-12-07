using System.Security.Cryptography;
using System.Text;
using Passium.Internal;
using Passium.Internal.Data;
using Passium.Internal.Markov;
using Passium.Internal.Text;
using Passium.Internal.Zxcvbn;

namespace Passium.Tests;

/// <summary>
/// Unit tests for the internal building blocks: embedded data integrity, the ranked trie, the Markov model,
/// keyboard-layout transliteration, guess conversions and the zeroing of sensitive buffers.
/// </summary>
public sealed class InternalsTests
{
    [Fact]
    internal void EmbeddedZxcvbnDataIsComplete()
    {
        ZxcvbnData data = ZxcvbnData.Shared;
        Assert.Equal(["passwords", "english_wikipedia", "female_names", "surnames", "us_tv_and_film", "male_names"], data.DictionaryNames);
        Assert.Equal(4, data.Graphs.Count);
        Assert.True(data.Trie.TryGetFirstEntry("password", out TrieEntry entry));
        Assert.Equal(0, entry.DictionaryIndex);
        Assert.Equal(2, entry.Rank);
        Assert.False(data.Trie.TryGetFirstEntry("qzqzqzqzq", out _));
        Assert.Equal(94, data.KeyboardStartingPositions);
        Assert.Equal(15, data.KeypadStartingPositions);
    }

    [Fact]
    internal void TrieKeepsDictionaryOrderAndLastRankForDuplicates()
    {
        RankedTrie trie = RankedTrie.Build([["alpha", "beta", "alpha"], ["beta"]], 3);
        Assert.True(trie.TryGetFirstEntry("alpha", out TrieEntry alpha));
        Assert.Equal(new TrieEntry(3, 3), alpha);

        int node = 0;
        foreach (char c in "beta")
        {
            node = trie.FindChild(node, c);
        }

        Assert.Equal([new TrieEntry(3, 2), new TrieEntry(4, 1)], trie.GetEntries(node).ToArray());
        Assert.Equal(5, trie.MaxWordLength);
    }

    [Fact]
    internal void ContainerRoundTripsAndRejectsTampering()
    {
        byte[] payload = Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("passium", 1000)));
        byte[] container = DataContainer.Pack("TEST"u8, payload);
        Assert.Equal(payload, DataContainer.Unpack(container, "TEST"u8));

        Assert.Throws<InvalidDataException>(() => DataContainer.Unpack(container, "ZXCV"u8));
        byte[] badMagic = (byte[])container.Clone();
        badMagic[0] ^= 0xFF;
        Assert.Throws<InvalidDataException>(() => DataContainer.Unpack(badMagic, "TEST"u8));
        byte[] badLength = (byte[])container.Clone();
        badLength[8] ^= 0x01;
        Assert.Throws<InvalidDataException>(() => DataContainer.Unpack(badLength, "TEST"u8));
        Assert.Throws<InvalidDataException>(() => DataContainer.Unpack(container.AsSpan(0, container.Length - 4), "TEST"u8));
    }

    [Fact]
    internal void EmbeddedResourcesFailClosedOnDigestMismatch()
    {
        byte[] wrongDigest = new byte[SHA256.HashSizeInBytes];
        Assert.Throws<InvalidDataException>(() => EmbeddedData.LoadVerifiedPayload(EmbeddedData.ZxcvbnResourceName, wrongDigest, ZxcvbnDataFormat.Kind));
        Assert.Throws<InvalidDataException>(() => EmbeddedData.LoadVerifiedPayload(EmbeddedData.MarkovResourceName, EmbeddedResourceDigests.Zxcvbn, MarkovModelFormat.Kind));
        Assert.NotEmpty(EmbeddedData.LoadVerifiedPayload(EmbeddedData.MarkovResourceName, EmbeddedResourceDigests.Markov, MarkovModelFormat.Kind));
    }

    [Fact]
    internal void MarkovEstimatesAreMonotonicInBits()
    {
        MarkovModel model = MarkovModel.Shared;
        double previous = model.EstimateGuessesLog10(0);
        for (double bits = 0.25; bits < 400; bits += 0.25)
        {
            double current = model.EstimateGuessesLog10(bits);
            Assert.True(current >= previous, $"not monotonic at {bits} bits");
            Assert.True(current <= (bits * Math.Log10(2)) + 1e-9, $"rank exceeds 1/p at {bits} bits");
            previous = current;
        }

        Assert.Equal(0, model.EstimateGuessesLog10(double.NaN));
    }

    [Fact]
    internal void MarkovModelIsAProperProbabilityDistribution()
    {
        MarkovModelData data = MarkovModelFormat.Deserialize(EmbeddedData.LoadVerifiedPayload(EmbeddedData.MarkovResourceName, EmbeddedResourceDigests.Markov, MarkovModelFormat.Kind));
        var scorer = new MarkovScorer(data);
        int[][] histories =
        [
            [0, 0, 0, 0],
            [0, 0, 0, MarkovSymbols.FromRune(new Rune('p'))],
            [MarkovSymbols.FromRune(new Rune('p')), MarkovSymbols.FromRune(new Rune('a')), MarkovSymbols.FromRune(new Rune('s')), MarkovSymbols.FromRune(new Rune('s'))],
            [MarkovSymbols.FromRune(new Rune('1')), MarkovSymbols.FromRune(new Rune('2')), MarkovSymbols.FromRune(new Rune('3')), MarkovSymbols.FromRune(new Rune('4'))],
            [MarkovSymbols.Other, MarkovSymbols.Other, MarkovSymbols.FromRune(new Rune('~')), MarkovSymbols.FromRune(new Rune(' '))],
        ];
        foreach (int[] h in histories)
        {
            int context4 = scorer.Order4.Find(MarkovSymbols.Key3(h[1], h[2], h[3]));
            int context5 = scorer.Order5.Find(MarkovSymbols.Key4(h[0], h[1], h[2], h[3]));
            double sum = 0;
            for (int w = 0; w < MarkovSymbols.Count; w++)
            {
                sum += scorer.SymbolProbability(context4, context5, h[2], h[3], w);
            }

            Assert.Equal(1.0, sum, 9);
        }
    }

    [Fact]
    internal void MarkovSymbolsCoverPrintableAsciiAndOther()
    {
        Assert.Equal(1, MarkovSymbols.FromRune(new Rune(' ')));
        Assert.Equal(95, MarkovSymbols.FromRune(new Rune('~')));
        Assert.Equal(MarkovSymbols.Other, MarkovSymbols.FromRune(new Rune(0x00F1)));
        Assert.Equal(MarkovSymbols.Other, MarkovSymbols.FromRune(new Rune(0x1F511)));
        Assert.Equal(MarkovSymbols.Other, MarkovSymbols.FromRune(new Rune('\t')));
    }

    [Fact]
    internal void MarkovRatesCommonPasswordsBelowRandomOnes()
    {
        MarkovModel model = MarkovModel.Shared;
        Assert.True(model.ComputeBits("password") < model.ComputeBits("q7#Vz!2kP0"));
        Assert.True(model.ComputeBits("iloveyou") < model.ComputeBits("uoyevoli"));
    }

    [Fact]
    internal void SensitiveBuffersAreZeroedOnDispose()
    {
        var buffer = new SensitiveBuffer<char>(8);
        "secret!!".AsSpan().CopyTo(buffer.Span);
        Memory<char> alias = buffer.Memory;
        buffer.Dispose();
        Assert.All(alias.ToArray(), c => Assert.Equal('\0', c));
        Assert.Throws<ObjectDisposedException>(() => buffer.Span.Length);
        buffer.Dispose();
    }

    [Fact]
    internal void KeyboardTransliterationMapsOnlyNonLatinKeys()
    {
        const string Source = "пароль-123 ΑΒ é";
        Span<char> mapped = stackalloc char[Source.Length];
        KeyboardLayouts.MapToQwerty(Source, mapped);
        Assert.Equal("gfhjkm-123 AB é", mapped.ToString());
        Assert.True(KeyboardLayouts.ContainsMappableCharacters("abcй"));
        Assert.False(KeyboardLayouts.ContainsMappableCharacters("abc-123 é"));
        Assert.False(KeyboardLayouts.ContainsMappableCharacters(string.Empty));
    }

    [Fact]
    internal void GuessConversionFromLog10IsSafeForExtremeValues()
    {
        Assert.Equal(0, PasswordStrengthResult.FromLog10(double.NaN));
        Assert.Equal(1000, PasswordStrengthResult.FromLog10(3));
        Assert.Equal(1, PasswordStrengthResult.FromLog10(0));
        Assert.Equal(double.MaxValue, PasswordStrengthResult.FromLog10(400));
        Assert.Equal(double.MaxValue, PasswordStrengthResult.FromLog10(double.PositiveInfinity));
    }

    [Fact]
    internal void ScoreThresholdsMatchZxcvbnAndFailSafeOnNaN()
    {
        Assert.Equal(PasswordScore.VeryWeak, ZxcvbnMath.GuessesToScore(1e3 + 4));
        Assert.Equal(PasswordScore.Weak, ZxcvbnMath.GuessesToScore(1e3 + 5));
        Assert.Equal(PasswordScore.Fair, ZxcvbnMath.GuessesToScore(1e6 + 5));
        Assert.Equal(PasswordScore.Strong, ZxcvbnMath.GuessesToScore(1e8 + 5));
        Assert.Equal(PasswordScore.VeryStrong, ZxcvbnMath.GuessesToScore(1e10 + 5));
        Assert.Equal(PasswordScore.VeryWeak, ZxcvbnMath.GuessesToScore(double.NaN));
    }
}
