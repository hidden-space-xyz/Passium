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

        try
        {
            Dictionary<string, List<string>> options = ParseOptions(args.AsSpan(1));
            switch (args[0])
            {
                case "zxcvbn":
                    ZxcvbnBuilder.Build(Required(options, "lists"), Required(options, "graphs"), Required(options, "out"));
                    return 0;
                case "digests":
                    DigestWriter.Write(Required(options, "zxcvbn"), Required(options, "out"));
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

    private static void PrintUsage()
    {
        Console.Error.WriteLine("usage:");
        Console.Error.WriteLine("  zxcvbn  --lists <dictionaries.json> --graphs <adjacency-graphs.json> --out <zxcvbn.bin>");
        Console.Error.WriteLine("  digests --zxcvbn <zxcvbn.bin> --out <EmbeddedResourceDigests.cs>");
    }
}
