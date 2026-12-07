using BenchmarkDotNet.Attributes;

namespace Passium.Benchmarks;

/// <summary>
/// Measures the time and memory of <see cref="PasswordToolkit.MeasureStrength(ReadOnlySpan{char})"/> on ordinary and
/// adversarial passwords.
/// </summary>
[MemoryDiagnoser]
public class EvaluationBenchmarks
{
    private static readonly Dictionary<string, string> Inputs = new(StringComparer.Ordinal)
    {
        ["common"] = "password",
        ["l33t"] = "P@ssw0rd2024!",
        ["passphrase"] = "correct-horse-battery-staple-orbit",
        ["random16"] = "Gx7$Mq2!Zr9@Lk4#",
        ["random512"] = string.Concat(Enumerable.Repeat("Zq9!vR2#Lp4$Wm7&", 32)),
        ["l33tAdversarial512"] = string.Concat(Enumerable.Repeat("4@8(3619!|70$5+%2{[<", 26))[..512],
        ["repeatAdversarial512"] = string.Concat(Enumerable.Repeat("ab", 256)),
        ["dictionaryDense512"] = string.Concat(Enumerable.Repeat("theandofinto", 43))[..512],
    };

    private string _password = null!;

    /// <summary>Gets or sets the name of the password being measured.</summary>
    [Params("common", "l33t", "passphrase", "random16", "random512", "l33tAdversarial512", "repeatAdversarial512", "dictionaryDense512")]
    public string Case { get; set; } = "common";

    /// <summary>Selects the password and loads the embedded data before measuring.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _password = Inputs[Case];
        PasswordToolkit.MeasureStrength("warmup");
    }

    /// <summary>Measures the password.</summary>
    /// <returns>The result.</returns>
    [Benchmark]
    public PasswordStrengthResult MeasureStrength() => PasswordToolkit.MeasureStrength(_password);
}
