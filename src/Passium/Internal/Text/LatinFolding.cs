using System.Globalization;
using System.Text;

namespace Passium.Internal.Text;

internal static class LatinFolding
{
    private const int MaxExpansion = 2;

    private static readonly Dictionary<int, string> Replacements = new()
    {
        ['Æ'] = "AE",
        ['Ð'] = "D",
        ['Ø'] = "O",
        ['Þ'] = "TH",
        ['ß'] = "ss",
        ['æ'] = "ae",
        ['ð'] = "d",
        ['ø'] = "o",
        ['þ'] = "th",
        ['Đ'] = "D",
        ['đ'] = "d",
        ['Ħ'] = "H",
        ['ħ'] = "h",
        ['ı'] = "i",
        ['ĸ'] = "q",
        ['Ł'] = "L",
        ['ł'] = "l",
        ['Ŋ'] = "N",
        ['ŋ'] = "n",
        ['Œ'] = "OE",
        ['œ'] = "oe",
        ['Ŧ'] = "T",
        ['ŧ'] = "t",
        ['ẞ'] = "SS",
    };

    public static SensitiveBuffer<char>? Fold(ReadOnlySpan<char> wellFormed)
    {
        if (Ascii.IsValid(wellFormed))
        {
            return null;
        }

        SensitiveBuffer<char> folded;
        using (SensitiveBuffer<char> decomposed = PasswordText.Normalize(wellFormed, NormalizationForm.FormD))
        using (var stripped = new SensitiveBuffer<char>(decomposed.Length * MaxExpansion))
        {
            stripped.Length = StripMarksAndReplace(decomposed.Span, stripped.FullSpan);
            folded = PasswordText.Normalize(stripped.Span, NormalizationForm.FormC);
        }

        if (!folded.Span.SequenceEqual(wellFormed))
        {
            return folded;
        }

        using (folded)
        {
            return null;
        }
    }

    private static int StripMarksAndReplace(ReadOnlySpan<char> decomposed, Span<char> destination)
    {
        int written = 0;
        bool afterLatin = false;
        foreach (Rune rune in decomposed.EnumerateRunes())
        {
            if (afterLatin && Rune.GetUnicodeCategory(rune) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            afterLatin = IsLatinLetterOrDigit(rune);
            if (Replacements.TryGetValue(rune.Value, out string? replacement))
            {
                replacement.CopyTo(destination[written..]);
                written += replacement.Length;
            }
            else
            {
                written += rune.EncodeToUtf16(destination[written..]);
            }
        }

        return written;
    }

    private static bool IsLatinLetterOrDigit(Rune rune)
    {
        int value = rune.Value;
        if (rune.IsAscii)
        {
            return char.IsAsciiLetterOrDigit((char)value);
        }

        return Rune.IsLetter(rune)
            && value is <= 0x02AF or (>= 0x1E00 and <= 0x1EFF) or (>= 0x2C60 and <= 0x2C7F) or (>= 0xA720 and <= 0xA7FF) or (>= 0xAB30 and <= 0xAB6F);
    }
}
