using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Passium.DataBuilder;

internal static class DigestWriter
{
    public static void Write(string zxcvbnPath, string markovPath, string outPath)
    {
        var builder = new StringBuilder();
        builder.Append("namespace Passium.Internal.Data;\n\n");
        builder.Append("internal static class EmbeddedResourceDigests\n{\n");
        AppendDigest(builder, "Zxcvbn", zxcvbnPath);
        builder.Append('\n');
        AppendDigest(builder, "Markov", markovPath);
        builder.Append("}\n");
        File.WriteAllText(outPath, builder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        Console.WriteLine($"digests -> {outPath}");
    }

    private static void AppendDigest(StringBuilder builder, string name, string path)
    {
        byte[] digest = SHA256.HashData(File.ReadAllBytes(path));
        builder.Append(CultureInfo.InvariantCulture, $"    public static ReadOnlySpan<byte> {name} =>\n    [\n");
        for (int row = 0; row < digest.Length; row += 8)
        {
            builder.Append("        ");
            for (int k = row; k < row + 8; k++)
            {
                builder.Append(CultureInfo.InvariantCulture, $"0x{digest[k]:x2},");
                if (k < row + 7)
                {
                    builder.Append(' ');
                }
            }

            builder.Append('\n');
        }

        builder.Append("    ];\n");
        Console.WriteLine($"{name}: sha256 {Convert.ToHexStringLower(digest)}");
    }
}
