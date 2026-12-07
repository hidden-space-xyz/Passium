namespace Passium.DataBuilder;

internal static class CommandLine
{
    public static int Run(string[] args)
    {
        if (args.Length == 0)
        {
            PrintUsage();
            return 2;
        }

        Dictionary<string, List<string>> options = ParseOptions(args.AsSpan(1));
        try
        {
            switch (args[0])
            {
                case "zxcvbn":
                    ZxcvbnBuilder.Build(Required(options, "lists"), Required(options, "graphs"), Required(options, "out"));
                    return 0;
                case "markov":
                    MarkovBuilder.Build(
                        options.TryGetValue("corpus", out List<string>? corpora) ? corpora : throw new ArgumentException("Missing --corpus."),
                        Required(options, "out"),
                        Required(options, "report"),
                        Optional(options, "samples", 2_000_000),
                        (ulong)Optional(options, "seed", 20261207),
                        OptionalDouble(options, "zipf", 0.8),
                        OptionalDouble(options, "min-context-weight", 2.0));
                    return 0;
                case "digests":
                    DigestWriter.Write(Required(options, "zxcvbn"), Required(options, "markov"), Required(options, "out"));
                    return 0;
                default:
                    PrintUsage();
                    return 2;
            }
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or InvalidDataException or FormatException)
        {
            Console.Error.WriteLine($"error: {ex.Message}");
            return 1;
        }
    }

    private static Dictionary<string, List<string>> ParseOptions(ReadOnlySpan<string> args)
    {
        var options = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        for (int k = 0; k < args.Length; k++)
        {
            string arg = args[k];
            if (!arg.StartsWith("--", StringComparison.Ordinal) || k + 1 >= args.Length)
            {
                throw new ArgumentException($"Invalid argument '{arg}'.");
            }

            string name = arg[2..];
            if (!options.TryGetValue(name, out List<string>? values))
            {
                values = [];
                options.Add(name, values);
            }

            values.Add(args[++k]);
        }

        return options;
    }

    private static string Required(Dictionary<string, List<string>> options, string name) =>
        options.TryGetValue(name, out List<string>? values) && values.Count == 1
            ? values[0]
            : throw new ArgumentException($"Expected exactly one --{name} option.");

    private static int Optional(Dictionary<string, List<string>> options, string name, int fallback) =>
        options.TryGetValue(name, out List<string>? values) && values.Count == 1
            ? int.Parse(values[0], System.Globalization.CultureInfo.InvariantCulture)
            : fallback;

    private static double OptionalDouble(Dictionary<string, List<string>> options, string name, double fallback) =>
        options.TryGetValue(name, out List<string>? values) && values.Count == 1
            ? double.Parse(values[0], System.Globalization.CultureInfo.InvariantCulture)
            : fallback;

    private static void PrintUsage()
    {
        Console.Error.WriteLine("usage:");
        Console.Error.WriteLine("  zxcvbn  --lists <frequency-lists.json> --graphs <adjacency-graphs.json> --out <zxcvbn.bin>");
        Console.Error.WriteLine("  markov  --corpus <file> [--corpus <file> ...] --out <markov.bin> --report <report.md> [--samples <n>] [--seed <n>] [--zipf <exponent>] [--min-context-weight <weight>]");
        Console.Error.WriteLine("  digests --zxcvbn <zxcvbn.bin> --markov <markov.bin> --out <EmbeddedResourceDigests.cs>");
    }
}
