using System.Text;

namespace Passium.Internal.Zxcvbn;

internal static class JsText
{
    private const char CapitalIWithDot = (char)0x0130;
    private const char CombiningDotAbove = (char)0x0307;

    public static void ToLowerSameLength(ReadOnlySpan<char> source, Span<char> destination)
    {
        int k = 0;
        while (k < source.Length)
        {
            if (IsPairAt(source, k))
            {
                var rune = new Rune(source[k], source[k + 1]);
                Rune lower = Rune.ToLowerInvariant(rune);
                if (lower.Utf16SequenceLength == 2)
                {
                    _ = lower.EncodeToUtf16(destination[k..]);
                }
                else
                {
                    destination[k] = source[k];
                    destination[k + 1] = source[k + 1];
                }

                k += 2;
            }
            else
            {
                destination[k] = ToLowerSameLength(source[k]);
                k++;
            }
        }
    }

    public static char ToLowerSameLength(char c) =>
        c == CapitalIWithDot ? 'i' : char.IsSurrogate(c) ? c : char.ToLowerInvariant(c);

    public static int FullLowerLength(ReadOnlySpan<char> source)
    {
        int length = source.Length;
        foreach (char c in source)
        {
            if (c == CapitalIWithDot)
            {
                length++;
            }
        }

        return length;
    }

    public static int ToLowerFull(ReadOnlySpan<char> source, Span<char> destination)
    {
        ToLowerSameLength(source, destination);
        int extra = FullLowerLength(source) - source.Length;
        if (extra == 0)
        {
            return source.Length;
        }

        int write = source.Length + extra - 1;
        for (int read = source.Length - 1; read >= 0; read--)
        {
            if (source[read] == CapitalIWithDot)
            {
                destination[write--] = CombiningDotAbove;
                destination[write--] = 'i';
            }
            else
            {
                destination[write--] = destination[read];
            }
        }

        return source.Length + extra;
    }

    public static int CountCodePoints(ReadOnlySpan<char> text)
    {
        int count = text.Length;
        for (int k = 0; k + 1 < text.Length; k++)
        {
            if (char.IsHighSurrogate(text[k]) && char.IsLowSurrogate(text[k + 1]))
            {
                count--;
                k++;
            }
        }

        return count;
    }

    public static int CodePointLength(ReadOnlySpan<char> text, int index) => IsPairAt(text, index) ? 2 : 1;

    public static bool IsPairAt(ReadOnlySpan<char> text, int index) =>
        index + 1 < text.Length && char.IsHighSurrogate(text[index]) && char.IsLowSurrogate(text[index + 1]);

    public static int CodePointAt(ReadOnlySpan<char> text, int index) =>
        IsPairAt(text, index) ? char.ConvertToUtf32(text[index], text[index + 1]) : text[index];

    public static bool IsSingleUppercase(ReadOnlySpan<char> text)
    {
        if (text.Length != 1)
        {
            return false;
        }

        char c = text[0];
        if (char.IsSurrogate(c) || HasMultiCharacterUppercase(c))
        {
            return false;
        }

        return char.ToUpperInvariant(c) == c && ToLowerSameLength(c) != c;
    }

    public static bool IsJavaScriptLineTerminator(int codePoint) => codePoint is 0x0A or 0x0D or 0x2028 or 0x2029;

    private static bool HasMultiCharacterUppercase(char c) =>
        c is (>= (char)0x1F88 and <= (char)0x1F8F) or (>= (char)0x1F98 and <= (char)0x1F9F) or (>= (char)0x1FA8 and <= (char)0x1FAF) or (char)0x1FBC or (char)0x1FCC or (char)0x1FFC;
}
