using BenchmarkDotNet.Attributes;
using Passium.Internal.Markov;

namespace Passium.Benchmarks;

/// <summary>
/// Measures the time and memory of a full evaluation and of the Markov estimator alone, on ordinary and adversarial
/// passwords.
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
        ["random128"] = string.Concat(Enumerable.Repeat("Zq9!vR2#Lp4$Wm7&", 8)),
        ["l33tAdversarial128"] = string.Concat(Enumerable.Repeat("4@8(3619!|70$5+%2{[<", 7))[..128],
        ["repeatAdversarial128"] = string.Concat(Enumerable.Repeat("ab", 64)),
        ["dictionaryDense128"] = string.Concat(Enumerable.Repeat("theandofinto", 11))[..128],
    };

    private PasswordStrengthEvaluator _evaluator = null!;
    private string _password = null!;

    /// <summary>Gets or sets the name of the password being measured.</summary>
    [Params("common", "l33t", "passphrase", "random16", "random128", "l33tAdversarial128", "repeatAdversarial128", "dictionaryDense128")]
    public string Case { get; set; } = "common";

    /// <summary>Creates the evaluator, selects the password and loads the embedded data before measuring.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _evaluator = new PasswordStrengthEvaluator();
        _password = Inputs[Case];
        _evaluator.Evaluate("warmup");
    }

    /// <summary>Evaluates the password with every estimator.</summary>
    /// <returns>The evaluation result.</returns>
    [Benchmark]
    public PasswordStrengthResult Evaluate() => _evaluator.Evaluate(_password);

    /// <summary>Estimates the password with the Markov model alone.</summary>
    /// <returns>The base-10 logarithm of the estimated guesses.</returns>
    [Benchmark]
    public double MarkovOnly() => MarkovModel.Shared.EstimateGuessesLog10(MarkovModel.Shared.ComputeBits(_password));
}
