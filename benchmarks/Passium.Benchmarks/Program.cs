using BenchmarkDotNet.Running;

BenchmarkSwitcher.FromAssembly(typeof(Passium.Benchmarks.StrengthBenchmarks).Assembly).Run(args);
