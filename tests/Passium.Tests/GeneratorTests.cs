using System.Reflection;
using System.Runtime.CompilerServices;
using Passium.Internal;

namespace Passium.Tests;

/// <summary>
/// Unit tests for <see cref="PasswordToolkit.Generate(int, CharacterSets)"/> and <see cref="SecurePassword"/>:
/// lengths, character sets, uniformity, argument validation and the zeroing of the returned password.
/// </summary>
public sealed class GeneratorTests
{
    private static readonly CharacterSets[] EverySelection =
        [.. Enumerable.Range(1, (int)CharacterSets.All).Select(value => (CharacterSets)value)];

    [Theory]
    [InlineData(PasswordToolkit.MinGeneratedLength)]
    [InlineData(16)]
    [InlineData(64)]
    [InlineData(PasswordToolkit.MaxLength)]
    internal void GeneratesTheRequestedLength(int length)
    {
        using SecurePassword password = PasswordToolkit.Generate(length);

        Assert.Equal(length, password.Length);
        Assert.Equal(length, password.AsSpan().Length);
        Assert.True(PasswordGenerator.ContainsEverySet(password.AsSpan(), CharacterSets.All));
    }

    [Fact]
    internal void EverySelectionUsesOnlyAndAllOfItsSets()
    {
        foreach (CharacterSets sets in EverySelection)
        {
            for (int attempt = 0; attempt < 20; attempt++)
            {
                using SecurePassword password = PasswordToolkit.Generate(PasswordToolkit.MinGeneratedLength, sets);
                string allowed = Alphabet(sets);
                foreach (char c in password.AsSpan())
                {
                    Assert.Contains(c, allowed);
                }

                Assert.True(PasswordGenerator.ContainsEverySet(password.AsSpan(), sets), sets.ToString());
            }
        }
    }

    [Fact]
    internal void CharacterSetsMatchTheDocumentedAlphabets()
    {
        Assert.Equal(26, PasswordGenerator.LowercaseCharacters.Distinct().Count());
        Assert.Equal(26, PasswordGenerator.UppercaseCharacters.Distinct().Count());
        Assert.Equal(10, PasswordGenerator.DigitCharacters.Distinct().Count());
        Assert.Equal(32, PasswordGenerator.SymbolCharacters.Distinct().Count());
        string all = Alphabet(CharacterSets.All);
        Assert.Equal(94, all.Length);
        Assert.Equal(Enumerable.Range('!', 94).Select(c => (char)c).Order(), all.Order());
    }

    [Fact]
    internal void CharactersAreDrawnUniformly()
    {
        const int Samples = 94 * 2000;
        string alphabet = Alphabet(CharacterSets.All);
        char[] output = new char[Samples];
        byte[] random = new byte[256];
        PasswordGenerator.Fill(output, alphabet, random);

        double expected = (double)Samples / alphabet.Length;
        double chiSquare = output
            .GroupBy(c => c)
            .Sum(group => Math.Pow(group.Count() - expected, 2) / expected);
        Assert.Equal(alphabet.Length, output.Distinct().Count());
        Assert.True(chiSquare < 200, $"chi-square {chiSquare:F1} with 93 degrees of freedom");
    }

    [Fact]
    internal void GeneratedPasswordsAreUniqueAndStrong()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int k = 0; k < 200; k++)
        {
            using SecurePassword password = PasswordToolkit.Generate(16);
            Assert.True(seen.Add(new string(password.AsSpan())));
            Assert.Equal(PasswordStrength.VeryStrong, PasswordToolkit.MeasureStrength(password.AsSpan()).Strength);
        }
    }

    [Theory]
    [InlineData(PasswordToolkit.MinGeneratedLength - 1)]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(PasswordToolkit.MaxLength + 1)]
    internal void LengthsOutsideTheLimitsAreRejected(int length)
    {
        ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(() => PasswordToolkit.Generate(length));
        Assert.Equal("length", exception.ParamName);
    }

    [Theory]
    [InlineData(CharacterSets.None)]
    [InlineData((CharacterSets)16)]
    [InlineData(CharacterSets.All | (CharacterSets)32)]
    internal void EmptyOrUndefinedCharacterSetsAreRejected(CharacterSets sets)
    {
        ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(() => PasswordToolkit.Generate(16, sets));
        Assert.Equal("characterSets", exception.ParamName);
    }

    [Fact]
    internal void DisposingZeroesThePassword()
    {
        using SecurePassword password = PasswordToolkit.Generate(32);
        ReadOnlySpan<char> view = password.AsSpan();
        char[] alias = view.ToArray();
        Assert.DoesNotContain('\0', alias);

        password.Dispose();
        password.Dispose();

        Assert.All(view.ToArray(), c => Assert.Equal('\0', c));
        Assert.Throws<ObjectDisposedException>(() => password.AsSpan().Length);
        Assert.Throws<ObjectDisposedException>(() => password.Length);
    }

    [Fact]
    internal void ToStringNeverRevealsThePassword()
    {
        using SecurePassword password = PasswordToolkit.Generate(32);

        Assert.Equal(typeof(SecurePassword).FullName, password.ToString());
    }

    [Fact]
    internal void UndisposedPasswordsAreZeroedWhenFinalized()
    {
        WeakReference reference = GenerateAndForget(out char[] snapshot, out Func<char[]> read);
        Assert.DoesNotContain('\0', snapshot);

        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true);
        GC.WaitForPendingFinalizers();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true);

        Assert.False(reference.IsAlive);
        Assert.All(read(), c => Assert.Equal('\0', c));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference GenerateAndForget(out char[] snapshot, out Func<char[]> read)
    {
        SecurePassword password = PasswordToolkit.Generate(24);
        snapshot = password.AsSpan().ToArray();
        Memory<char> memory = PinnedMemory(password);
        read = () => memory.ToArray();
        return new WeakReference(password);
    }

    private static Memory<char> PinnedMemory(SecurePassword password)
    {
        FieldInfo field = typeof(SecurePassword).GetField("_buffer", BindingFlags.NonPublic | BindingFlags.Instance)!;
        return ((SensitiveBuffer<char>)field.GetValue(password)!).Memory;
    }

    private static string Alphabet(CharacterSets sets)
    {
        Span<char> buffer = stackalloc char[94];
        return new string(PasswordGenerator.BuildAlphabet(sets, buffer));
    }
}
