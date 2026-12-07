namespace Passium.Internal.Zxcvbn;

internal sealed class AdjacencyGraph
{
    private readonly Dictionary<char, string?[]> _neighbors;

    public AdjacencyGraph(RawGraph raw)
    {
        ArgumentNullException.ThrowIfNull(raw);
        Name = raw.Name;
        _neighbors = new Dictionary<char, string?[]>(raw.Keys.Count);
        int degreeSum = 0;
        foreach (RawGraphKey key in raw.Keys)
        {
            if (!_neighbors.TryAdd(key.Key, [.. key.Neighbors]))
            {
                throw new InvalidDataException($"Adjacency graph '{raw.Name}' contains a duplicate key.");
            }

            foreach (string? neighbor in key.Neighbors)
            {
                if (!string.IsNullOrEmpty(neighbor))
                {
                    degreeSum++;
                }
            }
        }

        StartingPositions = raw.Keys.Count;
        AverageDegree = (double)degreeSum / raw.Keys.Count;
        IsKeypad = raw.Name.Contains("keypad", StringComparison.Ordinal);
    }

    public string Name { get; }

    public int StartingPositions { get; }

    public double AverageDegree { get; }

    public bool IsKeypad { get; }

    public ReadOnlySpan<string?> GetNeighbors(char key) =>
        _neighbors.TryGetValue(key, out string?[]? neighbors) ? neighbors : [];
}
