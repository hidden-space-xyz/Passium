using System.Text;

namespace Passium.Internal.Markov;

internal static class MarkovSymbols
{
    public const int Count = 97;
    public const int Boundary = 0;
    public const int Other = Count - 1;
    public const int FirstPrintable = 0x20;
    public const int LastPrintable = 0x7E;
    public const int DenseTableLength = Count * Count * Count;

    public static int FromRune(Rune rune) =>
        rune.Value is >= FirstPrintable and <= LastPrintable ? rune.Value - FirstPrintable + 1 : Other;

    public static int DenseIndex(int h2, int h1, int w) => (((h2 * Count) + h1) * Count) + w;

    public static uint Key3(int h3, int h2, int h1) => (uint)((h3 << 14) | (h2 << 7) | h1);

    public static uint Key4(int h4, int h3, int h2, int h1) => ((uint)h4 << 21) | Key3(h3, h2, h1);
}
