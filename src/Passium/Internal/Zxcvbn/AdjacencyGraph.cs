namespace Passium.Internal.Zxcvbn;

internal sealed class AdjacencyGraph
{
    private const int TableSize = 128;

    private readonly string?[]?[] _neighbors;

    public AdjacencyGraph(RawGraph raw)
    {
        ArgumentNullException.ThrowIfNull(raw);
        Name = raw.Name;
        SlotCount = raw.SlotCount;
        _neighbors = new string?[]?[TableSize];
        int degreeSum = 0;
        foreach (RawGraphKey key in raw.Keys)
        {
            if (key.Key >= TableSize || _neighbors[key.Key] is not null)
            {
                throw new InvalidDataException($"Adjacency graph '{raw.Name}' contains an invalid key.");
            }

            _neighbors[key.Key] = [.. key.Neighbors];
            foreach (string? neighbor in key.Neighbors)
            {
                if (neighbor is not null)
                {
                    degreeSum++;
                }
            }
        }

        StartingPositions = raw.Keys.Count;
        AverageDegree = (double)degreeSum / raw.Keys.Count;
        IsKeyboard = raw.Name is "qwerty" or "dvorak";
    }

    public string Name { get; }

    public int SlotCount { get; }

    public int StartingPositions { get; }

    public double AverageDegree { get; }

    public bool IsKeyboard { get; }

    public ReadOnlySpan<string?> GetNeighbors(char key) =>
        key < TableSize && _neighbors[key] is { } neighbors ? neighbors : [];
}
