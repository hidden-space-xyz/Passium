using Passium.Internal.Data;

namespace Passium.Internal.Markov;

internal sealed record MarkovModelData(
    int CostScale,
    int OtherAlphabetSize,
    ushort[] Costs,
    MarkovContextTable Order4,
    MarkovContextTable Order5,
    int GridResolution,
    float[] Log2Guesses,
    long SampleCount,
    ulong Seed,
    int TrainingPasswordCount,
    byte[] CorpusDigest);

internal static class MarkovModelFormat
{
    public const ushort Version = 3;
    public const int Order = 5;

    private const int MaxGridLength = 1 << 20;
    private const int MaxContexts = 16 * 1024 * 1024;

    public static ReadOnlySpan<byte> Kind => "MRKV"u8;

    public static byte[] Serialize(MarkovModelData model)
    {
        ArgumentNullException.ThrowIfNull(model);
        Validate(model);
        var writer = new PayloadWriter();
        writer.WriteUInt16(Version);
        writer.WriteByte(Order);
        writer.WriteByte(MarkovSymbols.Count);
        writer.WriteUInt16(checked((ushort)model.CostScale));
        writer.WriteUInt16(checked((ushort)model.OtherAlphabetSize));
        writer.WriteUInt32((uint)model.Costs.Length);
        foreach (ushort cost in model.Costs)
        {
            writer.WriteUInt16(cost);
        }

        WriteTable(writer, model.Order4);
        WriteTable(writer, model.Order5);
        writer.WriteUInt16(checked((ushort)model.GridResolution));
        writer.WriteUInt32((uint)model.Log2Guesses.Length);
        foreach (float value in model.Log2Guesses)
        {
            writer.WriteSingle(value);
        }

        writer.WriteUInt64(checked((ulong)model.SampleCount));
        writer.WriteUInt64(model.Seed);
        writer.WriteInt32(model.TrainingPasswordCount);
        writer.WriteBytes(model.CorpusDigest);
        return writer.ToArray();
    }

    public static MarkovModelData Deserialize(ReadOnlySpan<byte> payload)
    {
        var reader = new SpanReader(payload);
        if (reader.ReadUInt16() != Version || reader.ReadByte() != Order || reader.ReadByte() != MarkovSymbols.Count)
        {
            throw new InvalidDataException("Unsupported Markov model format.");
        }

        int costScale = reader.ReadUInt16();
        int otherAlphabetSize = reader.ReadUInt16();
        if (reader.ReadUInt32() != MarkovSymbols.DenseTableLength)
        {
            throw new InvalidDataException("Unexpected Markov table size.");
        }

        var costs = new ushort[MarkovSymbols.DenseTableLength];
        for (int k = 0; k < costs.Length; k++)
        {
            costs[k] = reader.ReadUInt16();
        }

        MarkovContextTable order4 = ReadTable(ref reader);
        MarkovContextTable order5 = ReadTable(ref reader);
        int gridResolution = reader.ReadUInt16();
        uint gridLength = reader.ReadUInt32();
        if (gridLength is 0 or > MaxGridLength)
        {
            throw new InvalidDataException("Unexpected Markov calibration size.");
        }

        reader.EnsureAvailable((ulong)gridLength * sizeof(float));
        var grid = new float[gridLength];
        for (int k = 0; k < grid.Length; k++)
        {
            grid[k] = reader.ReadSingle();
        }

        ulong sampleCount = reader.ReadUInt64();
        if (sampleCount > long.MaxValue)
        {
            throw new InvalidDataException("Markov model parameters are out of range.");
        }

        ulong seed = reader.ReadUInt64();
        int trainingCount = reader.ReadInt32();
        byte[] digest = reader.ReadBytes(32).ToArray();
        reader.EnsureEnd();

        var model = new MarkovModelData(costScale, otherAlphabetSize, costs, order4, order5, gridResolution, grid, (long)sampleCount, seed, trainingCount, digest);
        Validate(model);
        return model;
    }

    private static void WriteTable(PayloadWriter writer, MarkovContextTable table)
    {
        writer.WriteUInt32((uint)table.ContextCount);
        writer.WriteUInt32((uint)table.EntryCount);
        foreach (uint key in table.Keys)
        {
            writer.WriteUInt32(key);
        }

        ReadOnlySpan<int> start = table.EntryStart;
        for (int c = 0; c < table.ContextCount; c++)
        {
            writer.WriteByte(checked((byte)(start[c + 1] - start[c])));
        }

        writer.WriteBytes(table.Symbols);
        foreach (ushort count in table.Counts)
        {
            writer.WriteUInt16(count);
        }
    }

    private static MarkovContextTable ReadTable(ref SpanReader reader)
    {
        uint contexts = reader.ReadUInt32();
        uint entries = reader.ReadUInt32();
        if (contexts > MaxContexts || entries > (ulong)contexts * MarkovSymbols.Count)
        {
            throw new InvalidDataException("Unexpected Markov context table size.");
        }

        reader.EnsureAvailable(((ulong)contexts * (sizeof(uint) + sizeof(byte))) + ((ulong)entries * (sizeof(byte) + sizeof(ushort))));
        var keys = new uint[contexts];
        for (int c = 0; c < keys.Length; c++)
        {
            keys[c] = reader.ReadUInt32();
        }

        var entryStart = new int[contexts + 1];
        for (int c = 0; c < keys.Length; c++)
        {
            entryStart[c + 1] = entryStart[c] + reader.ReadByte();
        }

        if (entryStart[^1] != entries)
        {
            throw new InvalidDataException("Markov context table entry count mismatch.");
        }

        byte[] symbols = reader.ReadBytes((int)entries).ToArray();
        var counts = new ushort[entries];
        for (int e = 0; e < counts.Length; e++)
        {
            counts[e] = reader.ReadUInt16();
        }

        return new MarkovContextTable(keys, entryStart, symbols, counts);
    }

    private static void Validate(MarkovModelData model)
    {
        if (model.CostScale is <= 0 or > ushort.MaxValue
            || model.OtherAlphabetSize is < 2 or > ushort.MaxValue
            || model.Costs.Length != MarkovSymbols.DenseTableLength
            || model.GridResolution is <= 0 or > ushort.MaxValue
            || model.Log2Guesses.Length is 0 or > MaxGridLength
            || model.SampleCount <= 0
            || model.TrainingPasswordCount <= 0
            || model.CorpusDigest.Length != 32)
        {
            throw new InvalidDataException("Markov model parameters are out of range.");
        }

        float previous = 0;
        foreach (float value in model.Log2Guesses)
        {
            if (!float.IsFinite(value) || value < previous)
            {
                throw new InvalidDataException("Markov calibration must be finite and non-decreasing.");
            }

            previous = value;
        }

        foreach (ushort cost in model.Costs)
        {
            if (cost == 0)
            {
                throw new InvalidDataException("Markov transition costs must be strictly positive.");
            }
        }
    }
}
