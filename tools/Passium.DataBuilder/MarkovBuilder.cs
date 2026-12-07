using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Passium.Internal.Data;
using Passium.Internal.Markov;

namespace Passium.DataBuilder;

internal static class MarkovBuilder
{
    private const int CostScale = 512;
    private const int OtherAlphabetSize = 32;
    private const int GridResolution = 16;
    private const int MaxPasswordCodePoints = 64;
    private const int MaxSampleSymbols = 256;
    private const int HoldoutModulus = 10;

    public static void Build(IReadOnlyList<string> corpusPaths, string outPath, string reportPath, int sampleCount, ulong seed, double zipfExponent, double minContextWeight)
    {
        if (zipfExponent is < 0 or > 2)
        {
            throw new ArgumentException("The Zipf exponent must be between 0 and 2.");
        }

        if (minContextWeight is < 0 or > 1e6)
        {
            throw new ArgumentException("The minimum context weight must be between 0 and 1e6.");
        }

        if (sampleCount < 10_000)
        {
            throw new ArgumentException("At least 10000 Monte Carlo samples are required.");
        }

        CorpusStatistics statistics = LoadCorpus(corpusPaths, zipfExponent, out Dictionary<string, double> weights, out byte[] corpusDigest);
        string[] distinct = [.. weights.Keys];
        Array.Sort(distinct, StringComparer.Ordinal);
        var training = new List<(int[] Symbols, double Weight)>(distinct.Length);
        var holdout = new List<string>(distinct.Length / HoldoutModulus);
        double trainingWeight = 0;
        var others = new HashSet<int>();
        foreach (string password in distinct)
        {
            if (IsHoldout(password))
            {
                holdout.Add(password);
                continue;
            }

            var symbols = new List<int>(password.Length);
            foreach (Rune rune in password.EnumerateRunes())
            {
                int symbol = MarkovSymbols.FromRune(rune);
                if (symbol == MarkovSymbols.Other)
                {
                    others.Add(rune.Value);
                }

                symbols.Add(symbol);
            }

            training.Add(([.. symbols], weights[password]));
            trainingWeight += weights[password];
        }

        double scale = training.Count / trainingWeight;
        for (int k = 0; k < training.Count; k++)
        {
            training[k] = (training[k].Symbols, training[k].Weight * scale);
        }

        ushort[] costs = TrainDenseCosts(training);
        MarkovContextTable order4 = TrainContexts(training, 3, minContextWeight);
        MarkovContextTable order5 = TrainContexts(training, 4, minContextWeight);
        var draft = new MarkovModelData(CostScale, OtherAlphabetSize, costs, order4, order5, GridResolution, [0f], sampleCount, seed, training.Count, corpusDigest);
        double[] samples = SampleCosts(new MarkovScorer(draft), sampleCount, seed, out long discarded);
        MarkovModelData model = draft with { Log2Guesses = BuildCalibration(samples) };

        byte[] payload = MarkovModelFormat.Serialize(model);
        byte[] container = DataContainer.Pack(MarkovModelFormat.Kind, payload);
        VerifyRoundTrip(model, MarkovModelFormat.Deserialize(DataContainer.Unpack(container, MarkovModelFormat.Kind)), holdout);
        File.WriteAllBytes(outPath, container);

        var settings = new BuildSettings(zipfExponent, minContextWeight, others.Count, payload.Length, container.Length, discarded);
        string report = BuildReport(statistics, training.Count, holdout, model, samples, settings);
        File.WriteAllText(reportPath, report, new UTF8Encoding(false));
        Console.WriteLine($"markov: trained on {training.Count} passwords, held out {holdout.Count}; order-4 contexts {order4.ContextCount}, order-5 contexts {order5.ContextCount}; container {container.Length} bytes -> {outPath}");
    }

    private static bool IsHoldout(string password)
    {
        uint hash = 2166136261;
        foreach (char c in password)
        {
            hash ^= c;
            hash = unchecked(hash * 16777619);
        }

        return hash % HoldoutModulus == 0;
    }

    private static void VerifyRoundTrip(MarkovModelData expected, MarkovModelData actual, List<string> probes)
    {
        var a = new MarkovScorer(expected);
        var b = new MarkovScorer(actual);
        bool same = expected.Costs.AsSpan().SequenceEqual(actual.Costs)
            && expected.Log2Guesses.AsSpan().SequenceEqual(actual.Log2Guesses)
            && expected.Order4.Keys.SequenceEqual(actual.Order4.Keys)
            && expected.Order5.Keys.SequenceEqual(actual.Order5.Keys)
            && expected.Order4.Counts.SequenceEqual(actual.Order4.Counts)
            && expected.Order5.Counts.SequenceEqual(actual.Order5.Counts);
        for (int k = 0; same && k < Math.Min(probes.Count, 5000); k++)
        {
            same = a.ComputeBits(probes[k]).Equals(b.ComputeBits(probes[k]));
        }

        if (!same)
        {
            throw new InvalidDataException("Markov model did not survive a serialization round trip.");
        }
    }

    private static ushort[] TrainDenseCosts(List<(int[] Symbols, double Weight)> training)
    {
        const int S = MarkovSymbols.Count;
        var c3 = new double[MarkovSymbols.DenseTableLength];
        foreach ((int[] symbols, double weight) in training)
        {
            int h2 = MarkovSymbols.Boundary;
            int h1 = MarkovSymbols.Boundary;
            foreach (int w in symbols)
            {
                c3[MarkovSymbols.DenseIndex(h2, h1, w)] += weight;
                h2 = h1;
                h1 = w;
            }

            c3[MarkovSymbols.DenseIndex(h2, h1, MarkovSymbols.Boundary)] += weight;
        }

        var c2 = new double[S * S];
        var c1 = new double[S];
        for (int h2 = 0; h2 < S; h2++)
        {
            for (int h1 = 0; h1 < S; h1++)
            {
                for (int w = 0; w < S; w++)
                {
                    double count = c3[MarkovSymbols.DenseIndex(h2, h1, w)];
                    c2[(h1 * S) + w] += count;
                    c1[w] += count;
                }
            }
        }

        double p0 = 1.0 / S;
        var p1 = new double[S];
        (double n1, long t1) = Totals(c1);
        for (int w = 0; w < S; w++)
        {
            p1[w] = (c1[w] + (t1 * p0)) / (n1 + t1);
        }

        var p2 = new double[S * S];
        for (int h1 = 0; h1 < S; h1++)
        {
            (double n2, long t2) = Totals(c2.AsSpan(h1 * S, S));
            for (int w = 0; w < S; w++)
            {
                p2[(h1 * S) + w] = n2 == 0 ? p1[w] : (c2[(h1 * S) + w] + (t2 * p1[w])) / (n2 + t2);
            }
        }

        var costs = new ushort[MarkovSymbols.DenseTableLength];
        for (int h2 = 0; h2 < S; h2++)
        {
            for (int h1 = 0; h1 < S; h1++)
            {
                int contextStart = MarkovSymbols.DenseIndex(h2, h1, 0);
                (double n3, long t3) = Totals(c3.AsSpan(contextStart, S));
                double sum = 0;
                for (int w = 0; w < S; w++)
                {
                    double lower = p2[(h1 * S) + w];
                    double p = n3 == 0 ? lower : (c3[contextStart + w] + (t3 * lower)) / (n3 + t3);
                    sum += p;
                    double units = Math.Round(-Math.Log2(p) * CostScale, MidpointRounding.AwayFromZero);
                    costs[contextStart + w] = (ushort)Math.Clamp(units, 1, ushort.MaxValue);
                }

                if (Math.Abs(sum - 1) > 1e-9)
                {
                    throw new InvalidDataException("Witten-Bell distribution does not sum to one.");
                }
            }
        }

        return costs;
    }

    private static (double Total, long Types) Totals(ReadOnlySpan<double> counts)
    {
        double total = 0;
        long types = 0;
        foreach (double count in counts)
        {
            total += count;
            if (count > 0)
            {
                types++;
            }
        }

        return (total, types);
    }

    private static MarkovContextTable TrainContexts(List<(int[] Symbols, double Weight)> training, int contextLength, double minContextWeight)
    {
        long eventCount = 0;
        foreach ((int[] symbols, double _) in training)
        {
            eventCount += symbols.Length + 1;
        }

        var keys = new ulong[eventCount];
        var weights = new double[eventCount];
        long e = 0;
        Span<int> history = stackalloc int[4];
        foreach ((int[] symbols, double weight) in training)
        {
            history.Clear();
            for (int t = 0; t <= symbols.Length; t++)
            {
                int w = t < symbols.Length ? symbols[t] : MarkovSymbols.Boundary;
                uint context = contextLength == 3
                    ? MarkovSymbols.Key3(history[1], history[2], history[3])
                    : MarkovSymbols.Key4(history[0], history[1], history[2], history[3]);
                keys[e] = ((ulong)context << 7) | (uint)w;
                weights[e] = weight;
                e++;
                history[0] = history[1];
                history[1] = history[2];
                history[2] = history[3];
                history[3] = w;
            }
        }

        Array.Sort(keys, weights);

        var contextKeys = new List<uint>();
        var entryStart = new List<int> { 0 };
        var symbolsOut = new List<byte>();
        var countsOut = new List<ushort>();
        var pendingSymbols = new List<byte>(MarkovSymbols.Count);
        var pendingCounts = new List<ushort>(MarkovSymbols.Count);
        long k = 0;
        while (k < eventCount)
        {
            uint context = (uint)(keys[k] >> 7);
            pendingSymbols.Clear();
            pendingCounts.Clear();
            double total = 0;
            while (k < eventCount && (uint)(keys[k] >> 7) == context)
            {
                ulong key = keys[k];
                double weight = 0;
                while (k < eventCount && keys[k] == key)
                {
                    weight += weights[k];
                    k++;
                }

                pendingSymbols.Add((byte)(key & 0x7F));
                pendingCounts.Add(MarkovContextTable.QuantizeCount(weight));
                total += weight;
            }

            if (total >= minContextWeight)
            {
                contextKeys.Add(context);
                symbolsOut.AddRange(pendingSymbols);
                countsOut.AddRange(pendingCounts);
                entryStart.Add(symbolsOut.Count);
            }
        }

        return new MarkovContextTable([.. contextKeys], [.. entryStart], [.. symbolsOut], [.. countsOut]);
    }

    private static double[] SampleCosts(MarkovScorer scorer, int sampleCount, ulong seed, out long discarded)
    {
        const int S = MarkovSymbols.Count;
        var cdf = new double[MarkovSymbols.DenseTableLength];
        for (int h2 = 0; h2 < S; h2++)
        {
            for (int h1 = 0; h1 < S; h1++)
            {
                int start = MarkovSymbols.DenseIndex(h2, h1, 0);
                double total = 0;
                for (int w = 0; w < S; w++)
                {
                    total += scorer.DenseProbability(h2, h1, w);
                    cdf[start + w] = total;
                }

                for (int w = 0; w < S; w++)
                {
                    cdf[start + w] /= total;
                }

                cdf[start + S - 1] = 1;
            }
        }

        var random = new Xoshiro256StarStar(seed);
        var samples = new double[sampleCount];
        discarded = 0;
        int produced = 0;
        while (produced < sampleCount)
        {
            int h4 = MarkovSymbols.Boundary;
            int h3 = MarkovSymbols.Boundary;
            int h2 = MarkovSymbols.Boundary;
            int h1 = MarkovSymbols.Boundary;
            double bits = 0;
            int symbols = 0;
            bool complete = false;
            while (symbols <= MaxSampleSymbols)
            {
                int w = SampleSymbol(scorer, cdf, random, h4, h3, h2, h1);
                bits += scorer.SymbolBits(h4, h3, h2, h1, w);
                if (w == MarkovSymbols.Boundary)
                {
                    complete = true;
                    break;
                }

                symbols++;
                h4 = h3;
                h3 = h2;
                h2 = h1;
                h1 = w;
            }

            if (!complete)
            {
                discarded++;
                continue;
            }

            if (bits > 1000)
            {
                throw new InvalidDataException("Sampled a password with an implausible cost; the model is degenerate.");
            }

            samples[produced++] = bits;
        }

        Array.Sort(samples);
        return samples;
    }

    private static int SampleSymbol(MarkovScorer scorer, double[] cdf, Xoshiro256StarStar random, int h4, int h3, int h2, int h1)
    {
        int context5 = scorer.Order5.Find(MarkovSymbols.Key4(h4, h3, h2, h1));
        if (context5 >= 0 && scorer.Order5.TrySampleObserved(context5, random.NextDouble(), out int w5))
        {
            return w5;
        }

        int context4 = scorer.Order4.Find(MarkovSymbols.Key3(h3, h2, h1));
        if (context4 >= 0 && scorer.Order4.TrySampleObserved(context4, random.NextDouble(), out int w4))
        {
            return w4;
        }

        ReadOnlySpan<double> row = cdf.AsSpan(MarkovSymbols.DenseIndex(h2, h1, 0), MarkovSymbols.Count);
        double u = random.NextDouble();
        int lo = 0;
        int hi = row.Length - 1;
        while (lo < hi)
        {
            int mid = (lo + hi) >>> 1;
            if (u < row[mid])
            {
                hi = mid;
            }
            else
            {
                lo = mid + 1;
            }
        }

        return lo;
    }

    private static float[] BuildCalibration(double[] sortedCosts)
    {
        int n = sortedCosts.Length;
        double maxBits = Math.Ceiling(sortedCosts[^1]) + 1;
        int gridLength = checked((int)(maxBits * GridResolution) + 1);
        var grid = new float[gridLength];
        double rankSum = 0;
        int index = 0;
        for (int g = 0; g < gridLength; g++)
        {
            double x = g / (double)GridResolution;
            while (index < n && sortedCosts[index] < x)
            {
                rankSum += Math.Pow(2, sortedCosts[index]) / n;
                index++;
            }

            grid[g] = (float)Math.Log2(1 + rankSum);
        }

        for (int g = 1; g < gridLength; g++)
        {
            grid[g] = Math.Max(grid[g], grid[g - 1]);
        }

        return grid;
    }

    private sealed record BuildSettings(double ZipfExponent, double MinContextWeight, int DistinctOtherCodePoints, int PayloadLength, int ContainerLength, long Discarded);

    private static double Log10Guesses(MarkovScorer scorer, string password) =>
        scorer.Log2GuessesFromBits(scorer.ComputeBits(password)) * Math.Log10(2);

    private static int Score(double log10Guesses)
    {
        double guesses = Math.Pow(10, log10Guesses);
        return guesses < 1e3 + 5 ? 0 : guesses < 1e6 + 5 ? 1 : guesses < 1e8 + 5 ? 2 : guesses < 1e10 + 5 ? 3 : 4;
    }

    private static string BuildReport(CorpusStatistics statistics, int trainingCount, List<string> holdout, MarkovModelData model, double[] samples, BuildSettings settings)
    {
        var inv = CultureInfo.InvariantCulture;
        var scorer = new MarkovScorer(model);
        var sb = new StringBuilder();
        sb.Append("# Passium Markov model build report\n\n");
        sb.Append("Generated by `tools/Passium.DataBuilder` (`markov` command). Deterministic for the same inputs and parameters.\n\n");
        sb.Append("## Corpus\n\n| File | SHA-256 | Lines | Accepted | Duplicates in file | Invalid UTF-8 | Control chars | Too long | Empty |\n|---|---|---:|---:|---:|---:|---:|---:|---:|\n");
        foreach (CorpusFileStatistics f in statistics.Files)
        {
            sb.Append(inv, $"| {f.Name} | `{f.Sha256}` | {f.Lines} | {f.Accepted} | {f.Duplicates} | {f.InvalidUtf8} | {f.ControlCharacters} | {f.TooLong} | {f.Empty} |\n");
        }

        sb.Append(inv, $"\nEach file is ordered by frequency. A password at rank r among the accepted entries of a file receives weight r^-{settings.ZipfExponent:0.###} divided by that file's harmonic sum; the weights of both files are added, so training uses the equal mixture of the Zipf-weighted files. Training weights are rescaled to sum to the number of training passwords.\n");
        sb.Append(inv, $"\nDistinct passwords after NFC normalization: {statistics.Distinct}. Training: {trainingCount}. Held out (FNV-1a mod {HoldoutModulus} = 0): {holdout.Count}.\n");
        sb.Append(inv, $"Distinct non-ASCII code points seen in training (mapped to the OTHER symbol): {settings.DistinctOtherCodePoints}.\n\n");
        sb.Append("## Model\n\n");
        sb.Append(inv, $"- Order 5 (four characters of context) over {MarkovSymbols.Count} symbols: boundary, printable ASCII U+0020-U+007E and OTHER.\n");
        sb.Append("- Interpolated Witten-Bell smoothing at every order down to a uniform distribution: orders 1-3 are stored as a dense table, orders 4 and 5 as sparse context tables. Every transition has non-zero probability.\n");
        sb.Append(inv, $"- Sparse contexts kept when their training weight is at least {settings.MinContextWeight:0.###}: order 4 {model.Order4.ContextCount} contexts / {model.Order4.EntryCount} continuations, order 5 {model.Order5.ContextCount} contexts / {model.Order5.EntryCount} continuations.\n");
        sb.Append(inv, $"- OTHER emits one of {OtherAlphabetSize} equiprobable code points (adds {Math.Log2(OtherAlphabetSize):0.##} bits).\n");
        sb.Append(inv, $"- Dense costs quantized to 1/{CostScale} bit and renormalized per context; payload {settings.PayloadLength} bytes, Brotli container {settings.ContainerLength} bytes.\n");
        sb.Append(inv, $"- Guess numbers calibrated with the Monte Carlo estimator of Dell'Amico and Filippone (ACM CCS 2015): {samples.Length} samples drawn exactly from the model, seed {model.Seed}, {settings.Discarded} discarded samples longer than {MaxSampleSymbols} symbols.\n");
        sb.Append(inv, $"- Sample cost range: {samples[0]:0.##} to {samples[^1]:0.##} bits; median {samples[samples.Length / 2]:0.##} bits.\n\n");

        sb.Append("## Score distribution\n\nScores use the zxcvbn thresholds applied to the Markov guess estimate alone (the library combines it with zxcvbn by taking the minimum).\n\n");
        sb.Append("| Set | Count | 0 | 1 | 2 | 3 | 4 |\n|---|---:|---:|---:|---:|---:|---:|\n");
        AppendDistribution(sb, "Held-out leaked passwords", holdout, scorer);
        var random = new Xoshiro256StarStar(model.Seed ^ 0x9E3779B97F4A7C15UL);
        foreach (int length in new[] { 8, 12, 16 })
        {
            var randoms = new List<string>(10_000);
            for (int k = 0; k < 10_000; k++)
            {
                var chars = new char[length];
                for (int c = 0; c < length; c++)
                {
                    chars[c] = (char)(0x21 + (int)(random.NextDouble() * 94));
                }

                randoms.Add(new string(chars));
            }

            AppendDistribution(sb, $"Uniform random printable, length {length}", randoms, scorer);
        }

        sb.Append("\n## Examples\n\n| Password | Bits | log10 guesses | Score |\n|---|---:|---:|---:|\n");
        foreach (string example in new[] { "password", "iloveyou", "ichliebedich", "contrasena2024", "abcdefghijklmnopqrstuvwxyz", "correct horse battery staple", "Tr0ub4dor&3", "qwertyuiop", "zxcvbnm123", "P@ssw0rd2024!" })
        {
            double bits = scorer.ComputeBits(example);
            double log10 = Log10Guesses(scorer, example);
            sb.Append(inv, $"| `{example}` | {bits:0.00} | {log10:0.00} | {Score(log10)} |\n");
        }

        return sb.ToString();
    }

    private static void AppendDistribution(StringBuilder sb, string name, List<string> passwords, MarkovScorer scorer)
    {
        var counts = new int[5];
        foreach (string password in passwords)
        {
            counts[Score(Log10Guesses(scorer, password))]++;
        }

        double total = Math.Max(1, passwords.Count);
        sb.Append(CultureInfo.InvariantCulture, $"| {name} | {passwords.Count} |");
        foreach (int count in counts)
        {
            sb.Append(CultureInfo.InvariantCulture, $" {count} ({100.0 * count / total:0.00}%) |");
        }

        sb.Append('\n');
    }

    private static CorpusStatistics LoadCorpus(IReadOnlyList<string> paths, double zipfExponent, out Dictionary<string, double> weights, out byte[] corpusDigest)
    {
        var strict = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
        weights = new Dictionary<string, double>(StringComparer.Ordinal);
        var statistics = new CorpusStatistics { ZipfExponent = zipfExponent };
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (string path in paths)
        {
            byte[] bytes = File.ReadAllBytes(path);
            hash.AppendData(bytes);
            var file = new CorpusFileStatistics(Path.GetFileName(path), Convert.ToHexStringLower(SHA256.HashData(bytes)));
            statistics.Files.Add(file);
            var set = new HashSet<string>(StringComparer.Ordinal);
            var ranked = new List<string>();
            int start = 0;
            while (start < bytes.Length)
            {
                int end = Array.IndexOf(bytes, (byte)'\n', start);
                if (end < 0)
                {
                    end = bytes.Length;
                }

                int length = end - start;
                if (length > 0 && bytes[start + length - 1] == (byte)'\r')
                {
                    length--;
                }

                file.Lines++;
                Classify(strict, bytes.AsSpan(start, length), set, ranked, file);
                start = end + 1;
            }

            double harmonic = 0;
            for (int rank = 1; rank <= ranked.Count; rank++)
            {
                harmonic += Math.Pow(rank, -zipfExponent);
            }

            for (int rank = 1; rank <= ranked.Count; rank++)
            {
                double weight = Math.Pow(rank, -zipfExponent) / harmonic;
                weights[ranked[rank - 1]] = weights.GetValueOrDefault(ranked[rank - 1]) + weight;
            }
        }

        statistics.Distinct = weights.Count;
        corpusDigest = hash.GetHashAndReset();
        return statistics;
    }

    private static void Classify(UTF8Encoding strict, ReadOnlySpan<byte> line, HashSet<string> set, List<string> ranked, CorpusFileStatistics file)
    {
        if (line.IsEmpty)
        {
            file.Empty++;
            return;
        }

        string text;
        try
        {
            text = strict.GetString(line);
        }
        catch (DecoderFallbackException)
        {
            file.InvalidUtf8++;
            return;
        }

        foreach (char c in text)
        {
            if (char.IsControl(c))
            {
                file.ControlCharacters++;
                return;
            }
        }

        string normalized = text.Normalize(NormalizationForm.FormC);
        int codePoints = 0;
        foreach (Rune unused in normalized.EnumerateRunes())
        {
            codePoints++;
        }

        if (codePoints > MaxPasswordCodePoints)
        {
            file.TooLong++;
            return;
        }

        if (set.Add(normalized))
        {
            ranked.Add(normalized);
            file.Accepted++;
        }
        else
        {
            file.Duplicates++;
        }
    }


    private sealed class CorpusStatistics
    {
        public List<CorpusFileStatistics> Files { get; } = [];

        public int Distinct { get; set; }

        public double ZipfExponent { get; init; }
    }

    private sealed class CorpusFileStatistics(string name, string sha256)
    {
        public string Name { get; } = name;

        public string Sha256 { get; } = sha256;

        public int Lines { get; set; }

        public int Accepted { get; set; }

        public int Duplicates { get; set; }

        public int InvalidUtf8 { get; set; }

        public int ControlCharacters { get; set; }

        public int TooLong { get; set; }

        public int Empty { get; set; }
    }
}
