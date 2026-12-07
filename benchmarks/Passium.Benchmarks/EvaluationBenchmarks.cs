using BenchmarkDotNet.Attributes;
using Passium.Internal.Markov;

namespace Passium.Benchmarks;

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

    [Params("common", "l33t", "passphrase", "random16", "random128", "l33tAdversarial128", "repeatAdversarial128", "dictionaryDense128")]
    public string Case { get; set; } = "common";

    [GlobalSetup]
    public void Setup()
    {
        _evaluator = new PasswordStrengthEvaluator();
        _password = Inputs[Case];
        _evaluator.Evaluate("warmup");
    }

    [Benchmark]
    public PasswordStrengthResult Evaluate() => _evaluator.Evaluate(_password);

    [Benchmark]
    public double MarkovOnly() => MarkovModel.Shared.EstimateGuessesLog10(MarkovModel.Shared.ComputeBits(_password));
}
