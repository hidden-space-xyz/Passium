using Passium.Internal.Data;

namespace Passium.Internal.Markov;

internal sealed class MarkovModel
{
    private static readonly double Log10Of2 = Math.Log10(2);
    private static readonly Lazy<MarkovModel> SharedInstance = new(LoadEmbedded, LazyThreadSafetyMode.ExecutionAndPublication);

    private readonly MarkovScorer _scorer;

    public MarkovModel(MarkovModelData data)
    {
        _scorer = new MarkovScorer(data);
    }

    public static MarkovModel Shared => SharedInstance.Value;

    public double ComputeBits(ReadOnlySpan<char> text) => _scorer.ComputeBits(text);

    public double EstimateGuessesLog10(double bits) => _scorer.Log2GuessesFromBits(bits) * Log10Of2;

    private static MarkovModel LoadEmbedded()
    {
        byte[] payload = EmbeddedData.LoadVerifiedPayload(
            EmbeddedData.MarkovResourceName,
            EmbeddedResourceDigests.Markov,
            MarkovModelFormat.Kind);
        return new MarkovModel(MarkovModelFormat.Deserialize(payload));
    }
}
