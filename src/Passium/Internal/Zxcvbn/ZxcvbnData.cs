using Passium.Internal.Data;

namespace Passium.Internal.Zxcvbn;

internal sealed class ZxcvbnData
{
    private static readonly Lazy<ZxcvbnData> SharedInstance = new(LoadEmbedded, LazyThreadSafetyMode.ExecutionAndPublication);

    private ZxcvbnData(IReadOnlyList<string> dictionaryNames, RankedTrie trie, IReadOnlyList<AdjacencyGraph> graphs)
    {
        DictionaryNames = dictionaryNames;
        Trie = trie;
        Graphs = graphs;
        AdjacencyGraph qwerty = FindGraph("qwerty");
        AdjacencyGraph keypad = FindGraph("keypad");
        KeyboardAverageDegree = qwerty.AverageDegree;
        KeyboardStartingPositions = qwerty.StartingPositions;
        KeypadAverageDegree = keypad.AverageDegree;
        KeypadStartingPositions = keypad.StartingPositions;
    }

    public static ZxcvbnData Shared => SharedInstance.Value;

    public IReadOnlyList<string> DictionaryNames { get; }

    public RankedTrie Trie { get; }

    public IReadOnlyList<AdjacencyGraph> Graphs { get; }

    public double KeyboardAverageDegree { get; }

    public int KeyboardStartingPositions { get; }

    public double KeypadAverageDegree { get; }

    public int KeypadStartingPositions { get; }

    public static ZxcvbnData Create(ZxcvbnRawData raw)
    {
        ArgumentNullException.ThrowIfNull(raw);
        string[] expectedGraphs = ["qwerty", "dvorak", "keypad", "mac_keypad"];
        if (raw.Graphs.Count != expectedGraphs.Length)
        {
            throw new InvalidDataException("Unexpected adjacency graph set.");
        }

        var graphs = new AdjacencyGraph[raw.Graphs.Count];
        for (int g = 0; g < graphs.Length; g++)
        {
            if (!string.Equals(raw.Graphs[g].Name, expectedGraphs[g], StringComparison.Ordinal))
            {
                throw new InvalidDataException("Unexpected adjacency graph order.");
            }

            graphs[g] = new AdjacencyGraph(raw.Graphs[g]);
        }

        var names = new string[raw.Dictionaries.Count];
        var lists = new IReadOnlyList<string>[raw.Dictionaries.Count];
        for (int d = 0; d < names.Length; d++)
        {
            names[d] = raw.Dictionaries[d].Name;
            lists[d] = raw.Dictionaries[d].Words;
        }

        return new ZxcvbnData(names, RankedTrie.Build(lists, 0), graphs);
    }

    private static ZxcvbnData LoadEmbedded()
    {
        byte[] payload = EmbeddedData.LoadVerifiedPayload(
            EmbeddedData.ZxcvbnResourceName,
            EmbeddedResourceDigests.Zxcvbn,
            ZxcvbnDataFormat.Kind);
        return Create(ZxcvbnDataFormat.Deserialize(payload));
    }

    private AdjacencyGraph FindGraph(string name)
    {
        foreach (AdjacencyGraph graph in Graphs)
        {
            if (string.Equals(graph.Name, name, StringComparison.Ordinal))
            {
                return graph;
            }
        }

        throw new InvalidDataException($"Adjacency graph '{name}' is missing.");
    }
}
