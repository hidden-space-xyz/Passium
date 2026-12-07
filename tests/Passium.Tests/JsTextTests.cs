using Passium.Internal.Zxcvbn;

namespace Passium.Tests;

/// <summary>
/// Tests for <see cref="JsText"/>: the Greek final sigma rule of JavaScript lowercasing, which decides how user inputs and
/// passwords with a capital sigma are compared.
/// </summary>
public sealed class JsTextTests
{
    [Theory]
    [InlineData("ΟΔΟΣ", "οδος")]
    [InlineData("ΣΑ", "σα")]
    [InlineData("Σ", "σ")]
    [InlineData("ΣΣ", "σς")]
    [InlineData("ΑΣ'", "ας'")]
    [InlineData("ΑΣ'Β", "ασ'β")]
    [InlineData("ΑΣ1", "ας1")]
    [InlineData("1Σ", "1σ")]
    [InlineData("ªΣ", "ªς")]
    internal void CapitalSigmaLowersLikeJavaScript(string source, string expected)
    {
        char[] lower = new char[source.Length];
        JsText.ToLowerSameLength(source, lower);

        Assert.Equal(expected, new string(lower));
    }

    [Fact]
    internal void CaseIgnorableAndCasedCharactersFollowUnicode()
    {
        Assert.True(JsText.IsCaseIgnorable(0x02B0));
        Assert.True(JsText.IsCaseIgnorable(0x0301));
        Assert.True(JsText.IsCaseIgnorable(0x2019));
        Assert.False(JsText.IsCaseIgnorable('a'));
        Assert.True(JsText.IsCased(0x24B6));
        Assert.True(JsText.IsCased(0x1F130));
        Assert.True(JsText.IsCased('a'));
        Assert.False(JsText.IsCased('1'));
        Assert.False(JsText.IsFinalSigma(string.Concat("A", char.ConvertFromUtf32(0x1F600), "Σ"), 3));
        Assert.True(JsText.IsFinalSigma(string.Concat(char.ConvertFromUtf32(0x10400), "Σ"), 2));
    }

    [Fact]
    internal void UserInputsWithAFinalSigmaMatchTheirLowercaseSpelling()
    {
        PasswordStrengthResult alone = PasswordToolkit.MeasureStrength("ζορβαξιας", 2026);
        PasswordStrengthResult withInput = PasswordToolkit.MeasureStrength("ζορβαξιας", ["ΖΟΡΒΑΞΙΑΣ"], 2026);

        Assert.True(withInput.EntropyBits < alone.EntropyBits, $"{alone.EntropyBits} vs {withInput.EntropyBits}");
    }
}
