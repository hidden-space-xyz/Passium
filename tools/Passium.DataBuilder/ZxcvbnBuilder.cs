using System.Text.Json;
using Passium.Internal.Data;
using Passium.Internal.Zxcvbn;

namespace Passium.DataBuilder;

internal static class ZxcvbnBuilder
{
    private static readonly string[] ExpectedLists = ["passwords", "english_wikipedia", "female_names", "surnames", "us_tv_and_film", "male_names"];
    private static readonly string[] ExpectedGraphs = ["qwerty", "dvorak", "keypad", "mac_keypad"];

    public static void Build(string listsPath, string graphsPath, string outPath)
    {
        var dictionaries = new List<RawDictionary>();
        using (JsonDocument lists = JsonDocument.Parse(File.ReadAllBytes(listsPath)))
        {
            foreach (JsonElement list in lists.RootElement.EnumerateArray())
            {
                string name = list.GetProperty("name").GetString() ?? throw new InvalidDataException("List without name.");
                var words = new List<string>();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (JsonElement word in list.GetProperty("words").EnumerateArray())
                {
                    string value = word.GetString() ?? throw new InvalidDataException("Null word.");
                    if (value.Length == 0 || !string.Equals(value, value.ToLowerInvariant(), StringComparison.Ordinal) || !seen.Add(value))
                    {
                        throw new InvalidDataException($"List '{name}' contains an empty, non-lowercase or duplicated word.");
                    }

                    words.Add(value);
                }

                dictionaries.Add(new RawDictionary(name, words));
            }
        }

        if (!dictionaries.Select(d => d.Name).SequenceEqual(ExpectedLists, StringComparer.Ordinal))
        {
            throw new InvalidDataException("Unexpected frequency list set or order.");
        }

        var graphs = new List<RawGraph>();
        using (JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(graphsPath)))
        {
            foreach (JsonElement graph in document.RootElement.EnumerateArray())
            {
                string name = graph.GetProperty("name").GetString() ?? throw new InvalidDataException("Graph without name.");
                var keys = new List<RawGraphKey>();
                int slotCount = -1;
                foreach (JsonElement key in graph.GetProperty("keys").EnumerateArray())
                {
                    string keyText = key.GetProperty("key").GetString() ?? throw new InvalidDataException("Null graph key.");
                    if (keyText.Length != 1)
                    {
                        throw new InvalidDataException("Graph keys must be single characters.");
                    }

                    var neighbors = new List<string?>();
                    foreach (JsonElement neighbor in key.GetProperty("neighbors").EnumerateArray())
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

                graphs.Add(new RawGraph(name, slotCount, keys));
            }
        }

        if (!graphs.Select(g => g.Name).SequenceEqual(ExpectedGraphs, StringComparer.Ordinal))
        {
            throw new InvalidDataException("Unexpected adjacency graph set or order.");
        }

        var data = new ZxcvbnRawData(dictionaries, graphs);
        byte[] payload = ZxcvbnDataFormat.Serialize(data);
        ZxcvbnRawData roundTrip = ZxcvbnDataFormat.Deserialize(payload);
        VerifyRoundTrip(data, roundTrip);
        byte[] container = DataContainer.Pack(ZxcvbnDataFormat.Kind, payload);
        VerifyRoundTrip(data, ZxcvbnDataFormat.Deserialize(DataContainer.Unpack(container, ZxcvbnDataFormat.Kind)));
        File.WriteAllBytes(outPath, container);
        Console.WriteLine($"zxcvbn: {dictionaries.Sum(d => d.Words.Count)} words in {dictionaries.Count} lists, {graphs.Count} graphs; payload {payload.Length} bytes, container {container.Length} bytes -> {outPath}");
    }

    private static void VerifyRoundTrip(ZxcvbnRawData expected, ZxcvbnRawData actual)
    {
        bool same = expected.Dictionaries.Count == actual.Dictionaries.Count
            && expected.Graphs.Count == actual.Graphs.Count
            && expected.Dictionaries.Zip(actual.Dictionaries).All(p => p.First.Name == p.Second.Name && p.First.Words.SequenceEqual(p.Second.Words, StringComparer.Ordinal))
            && expected.Graphs.Zip(actual.Graphs).All(p => p.First.Name == p.Second.Name && p.First.SlotCount == p.Second.SlotCount
                && p.First.Keys.Zip(p.Second.Keys).All(k => k.First.Key == k.Second.Key && k.First.Neighbors.SequenceEqual(k.Second.Neighbors, StringComparer.Ordinal)));
        if (!same)
        {
            throw new InvalidDataException("zxcvbn data did not survive a serialization round trip.");
        }
    }
}
