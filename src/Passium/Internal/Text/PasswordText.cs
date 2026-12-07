using System.Text;

namespace Passium.Internal.Text;

internal static class PasswordText
{
    public static bool IsWellFormedUtf16(ReadOnlySpan<char> text)
    {
        for (int k = 0; k < text.Length; k++)
        {
            char c = text[k];
            if (char.IsHighSurrogate(c))
            {
                if (k + 1 >= text.Length || !char.IsLowSurrogate(text[k + 1]))
                {
                    return false;
                }

                k++;
            }
            else if (char.IsLowSurrogate(c))
            {
                return false;
            }
        }

        return true;
    }

    public static int CountCodePoints(ReadOnlySpan<char> wellFormed)
    {
        int count = 0;
        foreach (char c in wellFormed)
        {
            if (!char.IsLowSurrogate(c))
            {
                count++;
            }
        }

        return count;
    }

    public static bool ContainsControlCharacters(ReadOnlySpan<char> text)
    {
        foreach (char c in text)
        {
            if (char.IsControl(c))
            {
                return true;
            }
        }

        return false;
    }

    public static SensitiveBuffer<char> Normalize(ReadOnlySpan<char> wellFormed, PasswordNormalization normalization)
    {
        if (normalization == PasswordNormalization.None)
        {
            return Copy(wellFormed);
        }

        NormalizationForm form = normalization == PasswordNormalization.Nfkc ? NormalizationForm.FormKC : NormalizationForm.FormC;
        if (wellFormed.IsNormalized(form))
        {
            return Copy(wellFormed);
        }

        int length = wellFormed.GetNormalizedLength(form);
        var buffer = new SensitiveBuffer<char>(length);
        try
        {
            if (!wellFormed.TryNormalize(buffer.Span, out int written, form))
            {
                throw new InvalidOperationException("Unicode normalization failed.");
            }

            buffer.Length = written;
            return buffer;
        }
        catch
        {
            buffer.Dispose();
            throw;
        }
    }

    public static int AnalysisLength(ReadOnlySpan<char> text, int maxLength)
    {
        if (text.Length <= maxLength)
        {
            return text.Length;
        }

        return char.IsHighSurrogate(text[maxLength - 1]) ? maxLength - 1 : maxLength;
    }

    private static SensitiveBuffer<char> Copy(ReadOnlySpan<char> source)
    {
        var buffer = new SensitiveBuffer<char>(source.Length);
        source.CopyTo(buffer.Span);
        return buffer;
    }
}
