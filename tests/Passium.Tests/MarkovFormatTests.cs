using System.Buffers.Binary;
using Passium.Internal.Data;
using Passium.Internal.Markov;

namespace Passium.Tests;

/// <summary>
/// Unit tests for the Markov model binary format and its context tables: exact round trips, count quantization,
/// interpolated probabilities, sampling, and the rejection of malformed, tampered or out-of-range models.
/// </summary>
public sealed class MarkovFormatTests
{
    private const ushort CountOfOne = MarkovContextTable.CountQuantizationOffset;
    private const ushort CountOfFour = MarkovContextTable.CountQuantizationOffset + (2 * MarkovContextTable.CountQuantizationScale);
    private const int CostsOffset = 12;
    private const int Order4Offset = CostsOffset + (2 * MarkovSymbols.DenseTableLength);
    private const int Order4Length = 8 + (5 * 2) + (3 * 3);
    private const int Order5Offset = Order4Offset + Order4Length;
    private const int Order5Length = 8 + (5 * 1) + (3 * 1);
    private const int GridLength = 4;
    private const int TailLength = 2 + 4 + (4 * GridLength) + 8 + 8 + 4 + 32;
    private const int GridResolutionFromEnd = TailLength;
    private const int GridLengthFromEnd = TailLength - 2;
    private const int GridFromEnd = TailLength - 6;
    private const int SampleCountFromEnd = 52;
    private const int TrainingCountFromEnd = 36;

    private static readonly Lazy<byte[]> ValidPayload = new(() => MarkovModelFormat.Serialize(CreateModel()));

    [Fact]
    internal void SyntheticModelRoundTripsExactly()
    {
        MarkovModelData model = CreateModel();
        byte[] payload = MarkovModelFormat.Serialize(model);
        Assert.Equal(Order5Offset + Order5Length + TailLength, payload.Length);

        MarkovModelData copy = MarkovModelFormat.Deserialize(payload);
        Assert.Equal(model.CostScale, copy.CostScale);
        Assert.Equal(model.OtherAlphabetSize, copy.OtherAlphabetSize);
        Assert.True(model.Costs.AsSpan().SequenceEqual(copy.Costs));
        AssertSameTable(model.Order4, copy.Order4);
        AssertSameTable(model.Order5, copy.Order5);
        Assert.Equal(model.GridResolution, copy.GridResolution);
        Assert.Equal(model.Log2Guesses, copy.Log2Guesses);
        Assert.Equal(model.SampleCount, copy.SampleCount);
        Assert.Equal(model.Seed, copy.Seed);
        Assert.Equal(model.TrainingPasswordCount, copy.TrainingPasswordCount);
        Assert.Equal(model.CorpusDigest, copy.CorpusDigest);
        Assert.True(payload.AsSpan().SequenceEqual(MarkovModelFormat.Serialize(copy)));
    }

    [Fact]
    internal void EmbeddedModelRoundTripsByteForByte()
    {
        byte[] payload = EmbeddedData.LoadVerifiedPayload(EmbeddedData.MarkovResourceName, EmbeddedResourceDigests.Markov, MarkovModelFormat.Kind);
        MarkovModelData model = MarkovModelFormat.Deserialize(payload);
        byte[] serialized = MarkovModelFormat.Serialize(model);

        Assert.Equal(payload.Length, serialized.Length);
        Assert.True(payload.AsSpan().SequenceEqual(serialized));
        Assert.True(model.Order4.ContextCount > 0);
        Assert.True(model.Order5.EntryCount >= model.Order5.ContextCount);
    }

    [Theory]
    [InlineData("version")]
    [InlineData("order")]
    [InlineData("alphabet")]
    [InlineData("dense-table-size")]
    [InlineData("cost-scale")]
    [InlineData("other-alphabet")]
    [InlineData("zero-cost")]
    [InlineData("context-count-limit")]
    [InlineData("entry-count-limit")]
    [InlineData("entry-count-mismatch")]
    [InlineData("empty-context")]
    [InlineData("unsorted-keys")]
    [InlineData("symbol-range")]
    [InlineData("unsorted-symbols")]
    [InlineData("zero-count")]
    [InlineData("order5-symbol-range")]
    [InlineData("grid-resolution")]
    [InlineData("empty-grid")]
    [InlineData("grid-limit")]
    [InlineData("grid-overrun")]
    [InlineData("grid-nan")]
    [InlineData("grid-infinity")]
    [InlineData("grid-decreasing")]
    [InlineData("grid-negative")]
    [InlineData("sample-count")]
    [InlineData("sample-count-overflow")]
    [InlineData("training-count")]
    internal void TamperedPayloadsAreRejected(string tamper)
    {
        byte[] payload = (byte[])ValidPayload.Value.Clone();
        Span<byte> data = payload;
        int end = payload.Length;
        switch (tamper)
        {
            case "version":
                BinaryPrimitives.WriteUInt16LittleEndian(data, MarkovModelFormat.Version + 1);
                break;
            case "order":
                data[2] = MarkovModelFormat.Order - 1;
                break;
            case "alphabet":
                data[3] = MarkovSymbols.Count - 1;
                break;
            case "dense-table-size":
                BinaryPrimitives.WriteUInt32LittleEndian(data[8..], MarkovSymbols.DenseTableLength - 1);
                break;
            case "cost-scale":
                BinaryPrimitives.WriteUInt16LittleEndian(data[4..], 0);
                break;
            case "other-alphabet":
                BinaryPrimitives.WriteUInt16LittleEndian(data[6..], 1);
                break;
            case "zero-cost":
                BinaryPrimitives.WriteUInt16LittleEndian(data[CostsOffset..], 0);
                break;
            case "context-count-limit":
                BinaryPrimitives.WriteUInt32LittleEndian(data[Order4Offset..], (16 * 1024 * 1024) + 1);
                break;
            case "entry-count-limit":
                BinaryPrimitives.WriteUInt32LittleEndian(data[(Order4Offset + 4)..], (2 * MarkovSymbols.Count) + 1);
                break;
            case "entry-count-mismatch":
                BinaryPrimitives.WriteUInt32LittleEndian(data[(Order4Offset + 4)..], 2);
                break;
            case "empty-context":
                data[Order4Offset + 16] = 0;
                data[Order4Offset + 17] = 3;
                break;
            case "unsorted-keys":
                BinaryPrimitives.WriteUInt32LittleEndian(data[(Order4Offset + 12)..], 3);
                break;
            case "symbol-range":
                data[Order4Offset + 20] = MarkovSymbols.Count;
                break;
            case "unsorted-symbols":
                data[Order4Offset + 19] = data[Order4Offset + 18];
                break;
            case "zero-count":
                BinaryPrimitives.WriteUInt16LittleEndian(data[(Order4Offset + 21)..], 0);
                break;
            case "order5-symbol-range":
                data[Order5Offset + 13] = 200;
                break;
            case "grid-resolution":
                BinaryPrimitives.WriteUInt16LittleEndian(data[(end - GridResolutionFromEnd)..], 0);
                break;
            case "empty-grid":
                BinaryPrimitives.WriteUInt32LittleEndian(data[(end - GridLengthFromEnd)..], 0);
                break;
            case "grid-limit":
                BinaryPrimitives.WriteUInt32LittleEndian(data[(end - GridLengthFromEnd)..], (1 << 20) + 1);
                break;
            case "grid-overrun":
                BinaryPrimitives.WriteUInt32LittleEndian(data[(end - GridLengthFromEnd)..], 1 << 20);
                break;
            case "grid-nan":
                BinaryPrimitives.WriteSingleLittleEndian(data[(end - GridFromEnd)..], float.NaN);
                break;
            case "grid-infinity":
                BinaryPrimitives.WriteSingleLittleEndian(data[(end - GridFromEnd + (4 * (GridLength - 1)))..], float.PositiveInfinity);
                break;
            case "grid-decreasing":
                BinaryPrimitives.WriteSingleLittleEndian(data[(end - GridFromEnd + 4)..], 0.25f);
                break;
            case "grid-negative":
                BinaryPrimitives.WriteSingleLittleEndian(data[(end - GridFromEnd)..], -1f);
                break;
            case "sample-count":
                BinaryPrimitives.WriteUInt64LittleEndian(data[(end - SampleCountFromEnd)..], 0);
                break;
            case "sample-count-overflow":
                BinaryPrimitives.WriteUInt64LittleEndian(data[(end - SampleCountFromEnd)..], 0x8000000000000000);
                break;
            case "training-count":
                BinaryPrimitives.WriteInt32LittleEndian(data[(end - TrainingCountFromEnd)..], -5);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(tamper));
        }

        Assert.Throws<InvalidDataException>(() => MarkovModelFormat.Deserialize(payload));
    }

    [Fact]
    internal void TruncatedOrExtendedPayloadsAreRejected()
    {
        byte[] payload = ValidPayload.Value;
        int[] cuts =
        [
            0, 1, 3, 7, 11, CostsOffset, Order4Offset - 1, Order4Offset, Order4Offset + 7, Order4Offset + 17,
            Order4Offset + 20, Order5Offset - 1, Order5Offset + 4, Order5Offset + Order5Length,
            payload.Length - GridLengthFromEnd, payload.Length - GridFromEnd, payload.Length - TrainingCountFromEnd,
            payload.Length - 32, payload.Length - 1,
        ];
        foreach (int cut in cuts)
        {
            Assert.Throws<InvalidDataException>(() => MarkovModelFormat.Deserialize(payload.AsSpan(0, cut)));
        }

        byte[] extended = [.. payload, 0];
        Assert.Throws<InvalidDataException>(() => MarkovModelFormat.Deserialize(extended));
    }

    [Fact]
    internal void SerializerRejectsOutOfRangeModels()
    {
        MarkovModelData model = CreateModel();
        ushort[] zeroCost = (ushort[])model.Costs.Clone();
        zeroCost[^1] = 0;
        MarkovModelData[] invalid =
        [
            model with { CostScale = 0 },
            model with { CostScale = ushort.MaxValue + 1 },
            model with { OtherAlphabetSize = 1 },
            model with { OtherAlphabetSize = ushort.MaxValue + 1 },
            model with { Costs = new ushort[MarkovSymbols.DenseTableLength - 1] },
            model with { Costs = zeroCost },
            model with { GridResolution = 0 },
            model with { GridResolution = ushort.MaxValue + 1 },
            model with { Log2Guesses = [] },
            model with { Log2Guesses = new float[(1 << 20) + 1] },
            model with { Log2Guesses = [1f, float.PositiveInfinity] },
            model with { Log2Guesses = [float.NaN] },
            model with { Log2Guesses = [2f, 1f] },
            model with { Log2Guesses = [-0.5f, 1f] },
            model with { SampleCount = 0 },
            model with { SampleCount = -1 },
            model with { TrainingPasswordCount = 0 },
            model with { CorpusDigest = new byte[31] },
            model with { CorpusDigest = new byte[33] },
        ];

        foreach (MarkovModelData candidate in invalid)
        {
            Assert.Throws<InvalidDataException>(() => MarkovModelFormat.Serialize(candidate));
        }

        Assert.Throws<ArgumentNullException>(() => MarkovModelFormat.Serialize(null!));
    }

    [Fact]
    internal void BoundaryParametersAreAccepted()
    {
        MarkovModelData model = CreateModel() with
        {
            CostScale = ushort.MaxValue,
            OtherAlphabetSize = 2,
            GridResolution = ushort.MaxValue,
            Log2Guesses = [0f, 0f, 0f],
            SampleCount = 1,
            TrainingPasswordCount = 1,
        };

        MarkovModelData copy = MarkovModelFormat.Deserialize(MarkovModelFormat.Serialize(model));
        Assert.Equal(ushort.MaxValue, copy.CostScale);
        Assert.Equal(2, copy.OtherAlphabetSize);
        Assert.Equal([0f, 0f, 0f], copy.Log2Guesses);
    }

    [Fact]
    internal void ContextTablesRejectInconsistentLayouts()
    {
        Assert.Throws<ArgumentNullException>(() => new MarkovContextTable(null!, [0], [], []));
        Assert.Throws<ArgumentNullException>(() => new MarkovContextTable([], null!, [], []));
        Assert.Throws<ArgumentNullException>(() => new MarkovContextTable([], [0], null!, []));
        Assert.Throws<ArgumentNullException>(() => new MarkovContextTable([], [0], [], null!));
        Assert.Throws<InvalidDataException>(() => new MarkovContextTable([1], [0], [5], [CountOfOne]));
        Assert.Throws<InvalidDataException>(() => new MarkovContextTable([1], [1, 1], [5], [CountOfOne]));
        Assert.Throws<InvalidDataException>(() => new MarkovContextTable([1], [0, 2], [5], [CountOfOne]));
        Assert.Throws<InvalidDataException>(() => new MarkovContextTable([1], [0, 1], [5], [CountOfOne, CountOfOne]));
        Assert.Throws<InvalidDataException>(() => new MarkovContextTable([2, 2], [0, 1, 2], [5, 6], [CountOfOne, CountOfOne]));
        Assert.Throws<InvalidDataException>(() => new MarkovContextTable([2, 1], [0, 1, 2], [5, 6], [CountOfOne, CountOfOne]));
        Assert.Throws<InvalidDataException>(() => new MarkovContextTable([1, 2], [0, 0, 1], [5], [CountOfOne]));
        Assert.Throws<InvalidDataException>(() => new MarkovContextTable([1], [0, 1], [MarkovSymbols.Count], [CountOfOne]));
        Assert.Throws<InvalidDataException>(() => new MarkovContextTable([1], [0, 2], [6, 5], [CountOfOne, CountOfOne]));
        Assert.Throws<InvalidDataException>(() => new MarkovContextTable([1], [0, 2], [5, 5], [CountOfOne, CountOfOne]));
        Assert.Throws<InvalidDataException>(() => new MarkovContextTable([1], [0, 1], [5], [0]));
        Assert.Throws<InvalidDataException>(() => new MarkovContextTable([1, 2], [0, 5, 3], [5, 6, 7], [CountOfOne, CountOfOne, CountOfOne]));
    }

    [Theory]
    [InlineData("context-count")]
    [InlineData("grid-length")]
    internal void DeclaredSizesBeyondThePayloadAreRejectedBeforeAllocating(string field)
    {
        byte[] payload = (byte[])ValidPayload.Value.Clone();
        if (field == "context-count")
        {
            BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(Order4Offset), 16 * 1024 * 1024);
            BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(Order4Offset + 4), 0);
        }
        else
        {
            BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(payload.Length - GridLengthFromEnd), 1 << 20);
        }

        long allocated = AllocationProbe.BytesAllocatedBy(
            () => Assert.Throws<InvalidDataException>(() => MarkovModelFormat.Deserialize(payload)));
        long budget = (MarkovSymbols.DenseTableLength * sizeof(ushort)) + (1024 * 1024);
        Assert.True(allocated < budget, $"{allocated} bytes were allocated before the payload was rejected.");
    }

    [Fact]
    internal void EmptyContextTablesAreValidAndFindNothing()
    {
        var table = new MarkovContextTable([], [0], [], []);
        Assert.Equal(0, table.ContextCount);
        Assert.Equal(0, table.EntryCount);
        Assert.Equal(-1, table.Find(0));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    internal void QuantizationRejectsNonPositiveOrNonFiniteCounts(double count)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MarkovContextTable.QuantizeCount(count));
    }

    [Fact]
    internal void QuantizationIsLogarithmicAndSaturates()
    {
        Assert.Equal(CountOfOne, MarkovContextTable.QuantizeCount(1));
        Assert.Equal(CountOfOne + MarkovContextTable.CountQuantizationScale, MarkovContextTable.QuantizeCount(2));
        Assert.Equal(CountOfFour, MarkovContextTable.QuantizeCount(4));
        Assert.Equal(CountOfOne - MarkovContextTable.CountQuantizationScale, MarkovContextTable.QuantizeCount(0.5));
        Assert.Equal(1, MarkovContextTable.QuantizeCount(1e-300));
        Assert.Equal(ushort.MaxValue, MarkovContextTable.QuantizeCount(double.MaxValue));
        Assert.True(MarkovContextTable.QuantizeCount(1000) < MarkovContextTable.QuantizeCount(1100));
    }

    [Fact]
    internal void ContextProbabilitiesInterpolateWithTheLowerOrderAndSumToOne()
    {
        MarkovContextTable table = CreateTable();
        Assert.Equal(2, table.ContextCount);
        Assert.Equal(3, table.EntryCount);
        Assert.Equal(0, table.Find(10));
        Assert.Equal(1, table.Find(20));
        Assert.Equal(-1, table.Find(15));
        Assert.Equal(-1, table.Find(30));

        double lower = 1.0 / MarkovSymbols.Count;
        Assert.Equal((1 + (2 * lower)) / 7, table.Probability(0, 4, lower), 12);
        Assert.Equal((4 + (2 * lower)) / 7, table.Probability(0, 9, lower), 12);
        Assert.Equal(2 * lower / 7, table.Probability(0, 5, lower), 12);
        Assert.Equal((1 + lower) / 2, table.Probability(1, 4, lower), 12);

        for (int context = 0; context < table.ContextCount; context++)
        {
            double sum = 0;
            for (int w = 0; w < MarkovSymbols.Count; w++)
            {
                sum += table.Probability(context, w, lower);
            }

            Assert.Equal(1.0, sum, 12);
        }
    }

    [Theory]
    [InlineData(0, 0.0, 4)]
    [InlineData(0, 0.1, 4)]
    [InlineData(0, 0.15, 9)]
    [InlineData(0, 0.7, 9)]
    [InlineData(1, 0.4, 4)]
    internal void SamplingFollowsTheObservedCounts(int context, double uniform, int expected)
    {
        Assert.True(CreateTable().TrySampleObserved(context, uniform, out int symbol));
        Assert.Equal(expected, symbol);
    }

    [Theory]
    [InlineData(0, 0.75)]
    [InlineData(0, 0.999)]
    [InlineData(1, 0.5)]
    internal void SamplingBeyondTheObservedMassBacksOffToTheLowerOrder(int context, double uniform)
    {
        Assert.False(CreateTable().TrySampleObserved(context, uniform, out int symbol));
        Assert.Equal(-1, symbol);
    }

    [Fact]
    internal void SamplingWithANaNDrawStillReturnsAnObservedSymbol()
    {
        Assert.True(CreateTable().TrySampleObserved(0, double.NaN, out int symbol));
        Assert.Equal(9, symbol);
    }

    private static MarkovContextTable CreateTable() =>
        new([10u, 20u], [0, 2, 3], [4, 9, 4], [CountOfOne, CountOfFour, CountOfOne]);

    private static MarkovModelData CreateModel()
    {
        var costs = new ushort[MarkovSymbols.DenseTableLength];
        for (int k = 0; k < costs.Length; k++)
        {
            costs[k] = (ushort)(100 + (k % 900));
        }

        var order4 = new MarkovContextTable([3u, 9u], [0, 2, 3], [1, 40, 96], [CountOfOne, CountOfFour, CountOfOne]);
        var order5 = new MarkovContextTable([77u], [0, 1], [0], [CountOfFour]);
        byte[] digest = [.. Enumerable.Range(0, 32).Select(k => (byte)(k * 7))];
        return new MarkovModelData(256, 1000, costs, order4, order5, GridLength, [0.5f, 1f, 1f, 3.25f], 5000, 0x0123456789ABCDEF, 1234, digest);
    }

    private static void AssertSameTable(MarkovContextTable expected, MarkovContextTable actual)
    {
        Assert.Equal(expected.Keys.ToArray(), actual.Keys.ToArray());
        Assert.Equal(expected.EntryStart.ToArray(), actual.EntryStart.ToArray());
        Assert.Equal(expected.Symbols.ToArray(), actual.Symbols.ToArray());
        Assert.Equal(expected.Counts.ToArray(), actual.Counts.ToArray());
    }
}
