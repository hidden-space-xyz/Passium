using Passium.Internal.Data;

namespace Passium.Internal.Zxcvbn;

internal sealed class ZxcvbnData
{
    private static readonly Lazy<ZxcvbnData> SharedInstance = new(LoadEmbedded, LazyThreadSafetyMode.ExecutionAndPublication);

    private static readonly string[] WordSequenceNames =
    [
        "cardinalNumbers",
        "ordinalNumbers",
        "daysOfWeek",
        "months",
        "seasons",
        "timePeriods",
        "rainbowColors",
        "directions",
        "intermediateDirections",
        "sizeProgression",
        "militaryAlphabet",
        "planets",
        "zodiacSigns",
        "chineseZodiac",
    ];

    private readonly bool[] _isDiceware;
    private readonly bool[] _isWordSequence;

    private ZxcvbnData(IReadOnlyList<string> dictionaryNames, WordIndex words, IReadOnlyList<AdjacencyGraph> graphs)
    {
        DictionaryNames = dictionaryNames;
        Words = words;
        Graphs = graphs;
        _isDiceware = new bool[dictionaryNames.Count];
        _isWordSequence = new bool[dictionaryNames.Count];
        for (int d = 0; d < dictionaryNames.Count; d++)
        {
            _isDiceware[d] = IsDictionaryNamed(dictionaryNames[d], "diceware");
            foreach (string name in WordSequenceNames)
            {
                _isWordSequence[d] |= IsDictionaryNamed(dictionaryNames[d], name);
            }
        }
    }

    public static ZxcvbnData Shared => SharedInstance.Value;

    public IReadOnlyList<string> DictionaryNames { get; }

    public WordIndex Words { get; }

    public IReadOnlyList<AdjacencyGraph> Graphs { get; }

    public static ZxcvbnData Create(ZxcvbnRawData raw)
    {
        ArgumentNullException.ThrowIfNull(raw);
        var graphs = new AdjacencyGraph[raw.Graphs.Count];
        for (int g = 0; g < graphs.Length; g++)
        {
            graphs[g] = new AdjacencyGraph(raw.Graphs[g]);
        }

        return new ZxcvbnData(raw.DictionaryNames, raw.Words, graphs);
    }

    public bool IsDiceware(int dictionary) => _isDiceware[dictionary];

    public bool IsWordSequence(int dictionary) => _isWordSequence[dictionary];

    internal static bool IsDictionaryNamed(string dictionaryName, string name) =>
        dictionaryName.StartsWith(name, StringComparison.Ordinal)
        && (dictionaryName.Length == name.Length || dictionaryName[name.Length] == '-');

    private static ZxcvbnData LoadEmbedded()
    {
        byte[] payload = EmbeddedData.LoadVerifiedPayload(
            EmbeddedData.ZxcvbnResourceName,
            EmbeddedResourceDigests.Zxcvbn,
            ZxcvbnDataFormat.Kind);
        return Create(ZxcvbnDataFormat.Deserialize(payload));
    }
}
