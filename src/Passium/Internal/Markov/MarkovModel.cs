using Passium.Internal.Data;

namespace Passium.Internal.Markov;

internal sealed class MarkovModel
{
    private static readonly Lazy<MarkovModel> SharedInstance = new(LoadEmbedded, LazyThreadSafetyMode.ExecutionAndPublication);

    private readonly MarkovScorer _scorer;

    public MarkovModel(MarkovModelData data)
    {
        _scorer = new MarkovScorer(data);
    }

    public static MarkovModel Shared => SharedInstance.Value;

    public double ComputeBits(ReadOnlySpan<char> text) => _scorer.ComputeBits(text);

    public double EstimateGuessesLog2(double bits) => _scorer.Log2GuessesFromBits(bits);

    private static MarkovModel LoadEmbedded()
    {
        byte[] payload = EmbeddedData.LoadVerifiedPayload(
            EmbeddedData.MarkovResourceName,
            EmbeddedResourceDigests.Markov,
            MarkovModelFormat.Kind);
        return new MarkovModel(MarkovModelFormat.Deserialize(payload));
    }
}
