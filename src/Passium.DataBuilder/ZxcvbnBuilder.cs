using System.Text.Json;
using Passium.Internal.Data;
using Passium.Internal.Zxcvbn;

namespace Passium.DataBuilder;

internal static class ZxcvbnBuilder
{
    private static readonly string[] ExpectedGraphs = ["azerty", "dvorak", "jcuken", "keypad", "keypadMac", "qwerty", "qwertz"];

    public static void Build(string listsPath, string graphsPath, string outPath)
    {
        var names = new List<string>();
        var lists = new List<IReadOnlyList<string>>();
        using (var document = JsonDocument.Parse(File.ReadAllBytes(listsPath), new JsonDocumentOptions { MaxDepth = 8 }))
        {
            foreach (var list in document.RootElement.EnumerateArray())
            {
                var name = list.GetProperty("name").GetString() ?? throw new InvalidDataException("Dictionary without name.");
                var words = new List<string>();
                foreach (var word in list.GetProperty("words").EnumerateArray())
                {
                    words.Add(word.GetString() ?? throw new InvalidDataException($"Dictionary '{name}' contains a null word."));
                }

                names.Add(name);
                lists.Add(words);
            }
        }

        if (names.Count == 0 || names.Distinct(StringComparer.Ordinal).Count() != names.Count)
        {
            throw new InvalidDataException("The dictionary set is empty or has duplicate names.");
        }

        var graphs = new List<RawGraph>();
        using (var document = JsonDocument.Parse(File.ReadAllBytes(graphsPath)))
        {
            foreach (var graph in document.RootElement.EnumerateArray())
            {
                graphs.Add(ReadGraph(graph));
            }
        }

        if (!graphs.Select(g => g.Name).SequenceEqual(ExpectedGraphs, StringComparer.Ordinal))
        {
            throw new InvalidDataException("Unexpected adjacency graph set or order.");
        }

        var data = new ZxcvbnRawData(names, WordIndex.Build(lists), graphs);
        var payload = ZxcvbnDataFormat.Serialize(data);
        VerifyRoundTrip(payload, ZxcvbnDataFormat.Serialize(ZxcvbnDataFormat.Deserialize(payload)));
        var container = DataContainer.Pack(ZxcvbnDataFormat.Kind, payload);
        VerifyRoundTrip(payload, DataContainer.Unpack(container, ZxcvbnDataFormat.Kind));
        VerifyLookups(lists, ZxcvbnDataFormat.Deserialize(payload).Words);
        File.WriteAllBytes(outPath, container);
        var listed = lists.Sum(l => l.Count);
        Console.WriteLine($"zxcvbn: {listed} entries in {names.Count} dictionaries, {data.Words.Count} distinct words, {data.Words.HitCount} ranks, {graphs.Count} graphs; payload {payload.Length} bytes, container {container.Length} bytes -> {outPath}");
    }

    private static RawGraph ReadGraph(JsonElement graph)
    {
        var name = graph.GetProperty("name").GetString() ?? throw new InvalidDataException("Graph without name.");
        var keys = new List<RawGraphKey>();
        var slotCount = -1;
        foreach (var key in graph.GetProperty("keys").EnumerateArray())
        {
            var keyText = key.GetProperty("key").GetString() ?? throw new InvalidDataException("Null graph key.");
            if (keyText.Length != 1)
            {
                throw new InvalidDataException("Graph keys must be single UTF-16 code units.");
            }

            var neighbors = new List<string?>();
            foreach (var neighbor in key.GetProperty("neighbors").EnumerateArray())
            {
                neighbors.Add(neighbor.ValueKind == JsonValueKind.Null ? null : neighbor.GetString());
            }

            if (slotCount == -1)
            {
                slotCount = neighbors.Count;
            }
            else if (slotCount != neighbors.Count)
            {
                throw new InvalidDataException($"Graph '{name}' has inconsistent neighbor counts.");
            }

            keys.Add(new RawGraphKey(keyText[0], neighbors));
        }

        return new RawGraph(name, slotCount, keys);
    }

    private static void VerifyRoundTrip(byte[] expected, byte[] actual)
    {
        if (!expected.AsSpan().SequenceEqual(actual))
        {
            throw new InvalidDataException("zxcvbn data did not survive a serialization round trip.");
        }
    }

    private static void VerifyLookups(List<IReadOnlyList<string>> lists, WordIndex index)
    {
        for (var d = 0; d < lists.Count; d++)
        {
            var words = lists[d];
            var lastRank = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var r = 0; r < words.Count; r++)
            {
                if (words[r].Length > 0)
                {
                    lastRank[words[r]] = r + 1;
                }
            }

            foreach (var (word, rank) in lastRank)
            {
                var found = index.Find(word);
                var matched = false;
                for (var hit = found < 0 ? 0 : index.GetHitStart(found); found >= 0 && hit < index.GetHitEnd(found); hit++)
                {
                    matched |= index.GetHitDictionary(hit) == d && index.GetHitRank(hit) == rank;
                }

                if (!matched)
                {
                    throw new InvalidDataException($"Dictionary {d} lost a word or its rank.");
                }
            }
        }
    }
}
