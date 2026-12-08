using Passium.Internal.Zxcvbn;

namespace Passium.Tests;

/// <summary>
/// Tests for the user inputs of <see cref="PasswordToolkit.MeasureStrength(ReadOnlySpan{char}, ReadOnlySpan{string})"/>:
/// context-specific words lower the estimate in every measured form, and the inputs are validated without being echoed.
/// </summary>
public sealed class UserInputTests
{
    private const int ReferenceYear = 2026;
    private const string Name = "Zorbaxian";

    [Fact]
    internal void PasswordsBuiltFromUserInputsAreWeaker()
    {
        PasswordStrengthResult alone = Measure("zorbaxian1985!");
        PasswordStrengthResult withInputs = Measure("zorbaxian1985!", Name, "zorbaxian@example.com");

        Assert.True(withInputs.EntropyBits < alone.EntropyBits - 10, $"{alone.EntropyBits} vs {withInputs.EntropyBits}");
    }

    [Fact]
    internal void AUserInputAloneIsVeryWeak()
    {
        Assert.Equal(PasswordStrength.VeryWeak, Measure("ZORBAXIAN", Name).Strength);
    }

    [Theory]
    [InlineData("zorbaxian", "Zórbaxian")]
    [InlineData("zórbaxian", "Zorbaxian")]
    [InlineData("zorbaxian", "ｚｏｒｂａｘｉａｎ")]
    [InlineData("ящкифчшфт", "zorbaxian")]
    [InlineData("zorbaxian", "ящкифчшфт")]
    internal void UserInputsGoThroughEveryMeasuredForm(string password, string userInput)
    {
        PasswordStrengthResult alone = Measure(password);
        PasswordStrengthResult withInput = Measure(password, userInput);

        Assert.Equal(PasswordStrength.VeryWeak, withInput.Strength);
        Assert.True(withInput.EntropyBits < alone.EntropyBits, $"{alone.EntropyBits} vs {withInput.EntropyBits}");
    }

    [Fact]
    internal void EmptyAndRepeatedUserInputsAreAccepted()
    {
        PasswordStrengthResult result = Measure("zorbaxian", string.Empty, Name, "x", Name);

        Assert.Equal(PasswordStrength.VeryWeak, result.Strength);
    }

    [Fact]
    internal void NoUserInputsMatchesTheSingleArgumentCall()
    {
        Assert.Equal(PasswordToolkit.MeasureStrength("Gx7$Mq2!Zr9@Lk4#").Strength, Measure("Gx7$Mq2!Zr9@Lk4#").Strength);
    }

    [Fact]
    internal void UserInputsUpToTheLimitsAreAccepted()
    {
        string[] inputs = [.. Enumerable.Range(0, PasswordToolkit.MaxUserInputs).Select(k => new string((char)('a' + k), PasswordToolkit.MaxLength))];

        Assert.True(Measure(new string('a', PasswordToolkit.MaxLength), inputs).EntropyBits >= 0);
    }

    [Fact]
    internal void TooManyUserInputsAreRejected()
    {
        string[] inputs = [.. Enumerable.Repeat(Name, PasswordToolkit.MaxUserInputs + 1)];

        ArgumentException exception = Assert.Throws<ArgumentException>(() => Measure("password", inputs));
        Assert.Equal("userInputs", exception.ParamName);
    }

    [Fact]
    internal void InvalidUserInputsAreRejectedWithoutEchoingThem()
    {
        string secret = "Zorbaxian-secret-" + new string('x', PasswordToolkit.MaxLength);
        string malformed = "Zorbaxian" + (char)0xD800;

        foreach (string?[] inputs in new[] { new[] { secret }, new[] { malformed }, new string?[] { Name, null } })
        {
            ArgumentException exception = Assert.Throws<ArgumentException>(() => Measure("password", inputs!));
            Assert.Equal("userInputs", exception.ParamName);
            Assert.DoesNotContain("Zorbaxian", exception.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    internal void UserInputIndexIsZeroedWhenDisposed()
    {
        using UserInputIndex index = UserInputIndex.Create("Zorbaxian", [9]);
        Assert.Equal("zorbaxian", index.Words.GetWord(0));

        index.Dispose();
        index.Dispose();

        Assert.All(index.Words.GetEncodedWord(0).ToArray(), b => Assert.Equal(0, b));
    }

    private static PasswordStrengthResult Measure(string password, params string[] userInputs) =>
        PasswordToolkit.MeasureStrength(password, userInputs, ReferenceYear);
}
