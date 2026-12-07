using System.Security.Cryptography;
using System.Text;
using Passium.Internal;
using Passium.Internal.Data;
using Passium.Internal.Text;
using Passium.Internal.Zxcvbn;

namespace Passium.Tests;

/// <summary>
/// Unit tests for the internal building blocks: embedded data integrity, keyboard-layout transliteration, Latin
/// diacritic folding, score thresholds and the zeroing of sensitive buffers.
/// </summary>
public sealed class InternalsTests
{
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
        Assert.NotEmpty(EmbeddedData.LoadVerifiedPayload(EmbeddedData.ZxcvbnResourceName, EmbeddedResourceDigests.Zxcvbn, ZxcvbnDataFormat.Kind));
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
    internal void LatinFoldingRemovesDiacriticsFromLatinLettersOnly()
    {
        AssertFolds("ÁÉÍÓÚÜÑ áéíóúüñ ¡¿", "AEIOUUN aeiouun ¡¿");
        AssertFolds("ÆÐØÞßæðøþĐđĦħıĸŁłŊŋŒœŦŧẞ", "AEDOTHssaedothDdHhiqLlNnOEoeTtSS");
        AssertFolds("ệ ǿ ǣ", "e o ae");
        AssertFolds("q\u0301 7\u0301 a\U0001D167", "q 7 a");
        AssertFolds("\u025B\u0301 \u1E9F\u0301 \u2C65\u0301 \uA7B5\u0301 \uAB30\u0301", "\u025B \u1E9F \u2C65 \uA7B5 \uAB30");
        AssertFolds("é и\u0306", "e й");
    }

    [Fact]
    internal void LatinFoldingLeavesOtherTextUnchanged()
    {
        Assert.Null(LatinFolding.Fold("password-123"));
        Assert.Null(LatinFolding.Fold(string.Empty));
        Assert.Null(LatinFolding.Fold("пароль йод"));
        Assert.Null(LatinFolding.Fold("ελλάδα \u2C00\u0301 \u4E2D\u0301 \uA840\u0301 \U00010000\u0301"));
        Assert.Null(LatinFolding.Fold("×\u0301 ¡¿ \U0001F600"));
    }

    [Fact]
    internal void ScoreThresholdsMatchZxcvbnAndFailSafeOnNaN()
    {
        Assert.Equal(PasswordStrength.VeryWeak, ZxcvbnMath.GuessesToScore(1e3 + 4));
        Assert.Equal(PasswordStrength.Weak, ZxcvbnMath.GuessesToScore(1e3 + 5));
        Assert.Equal(PasswordStrength.Fair, ZxcvbnMath.GuessesToScore(1e6 + 5));
        Assert.Equal(PasswordStrength.Strong, ZxcvbnMath.GuessesToScore(1e8 + 5));
        Assert.Equal(PasswordStrength.VeryStrong, ZxcvbnMath.GuessesToScore(1e10 + 5));
        Assert.Equal(PasswordStrength.VeryWeak, ZxcvbnMath.GuessesToScore(double.NaN));
    }

    private static void AssertFolds(string source, string expected)
    {
        using SensitiveBuffer<char>? folded = LatinFolding.Fold(source);
        Assert.NotNull(folded);
        Assert.Equal(expected, folded.Span.ToString());
    }
}
