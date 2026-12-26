using BenchmarkDotNet.Running;

BenchmarkSwitcher.FromAssembly(typeof(Passium.PerformanceTests.StrengthBenchmarks).Assembly).Run(args);
