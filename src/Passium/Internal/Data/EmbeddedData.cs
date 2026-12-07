using System.Reflection;
using System.Security.Cryptography;

namespace Passium.Internal.Data;

internal static class EmbeddedData
{
    public const string ZxcvbnResourceName = "Passium.Data.zxcvbn.bin";
    public const string MarkovResourceName = "Passium.Data.markov.bin";

    private const int MaxResourceLength = 32 * 1024 * 1024;

    public static byte[] LoadVerifiedPayload(string resourceName, ReadOnlySpan<byte> expectedSha256, ReadOnlySpan<byte> kind)
    {
        byte[] container = ReadResource(resourceName);
        Span<byte> actual = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(container, actual);
        if (expectedSha256.Length != SHA256.HashSizeInBytes || !CryptographicOperations.FixedTimeEquals(actual, expectedSha256))
        {
            throw new InvalidDataException($"Integrity check failed for embedded resource '{resourceName}'.");
        }

        return DataContainer.Unpack(container, kind);
    }

    private static byte[] ReadResource(string resourceName)
    {
        Assembly assembly = typeof(EmbeddedData).Assembly;
        using Stream stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidDataException($"Embedded resource '{resourceName}' is missing.");
        if (stream.Length is <= 0 or > MaxResourceLength)
        {
            throw new InvalidDataException($"Embedded resource '{resourceName}' has an invalid size.");
        }

        byte[] buffer = new byte[stream.Length];
        stream.ReadExactly(buffer);
        return buffer;
    }
}
