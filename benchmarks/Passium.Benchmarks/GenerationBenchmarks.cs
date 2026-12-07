using BenchmarkDotNet.Attributes;

namespace Passium.Benchmarks;

/// <summary>Measures the time and memory of <see cref="PasswordToolkit.Generate(int, CharacterSets)"/>.</summary>
[MemoryDiagnoser]
public class GenerationBenchmarks
{
    /// <summary>Gets or sets the length of the generated password.</summary>
    [Params(16, 64, 256)]
    public int Length { get; set; } = 16;

    /// <summary>Gets or sets the allowed character sets.</summary>
    [Params(CharacterSets.Digits, CharacterSets.All)]
    public CharacterSets Sets { get; set; } = CharacterSets.All;

    /// <summary>Generates and disposes one password.</summary>
    /// <returns>The first character, so the work is not eliminated.</returns>
    [Benchmark]
    public char Generate()
    {
        using SecurePassword password = PasswordToolkit.Generate(Length, Sets);
        return password.AsSpan()[0];
    }
}
