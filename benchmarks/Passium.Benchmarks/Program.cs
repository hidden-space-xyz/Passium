using BenchmarkDotNet.Running;

BenchmarkSwitcher.FromAssembly(typeof(Passium.Benchmarks.EvaluationBenchmarks).Assembly).Run(args);
