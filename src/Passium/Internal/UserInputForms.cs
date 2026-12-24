using System.Text;
using Passium.Internal.Text;
using Passium.Internal.Zxcvbn;

namespace Passium.Internal;

internal sealed class UserInputForms : IDisposable
{
    private readonly SensitiveBuffer<char> _text;
    private readonly int[] _lengths;

    private UserInputForms(SensitiveBuffer<char> text, int[] lengths)
    {
        _text = text;
        _lengths = lengths;
    }

    public int Count => _lengths.Length;

    public static UserInputForms Normalize(ReadOnlySpan<string> inputs, NormalizationForm form)
    {
        var parts = new SensitiveBuffer<char>[inputs.Length];
        try
        {
            for (var k = 0; k < inputs.Length; k++)
            {
                parts[k] = PasswordText.Normalize(inputs[k], form);
            }

            return Join(parts);
        }
        finally
        {
            DisposeAll(parts);
        }
    }

    public bool IsNormalized(NormalizationForm form)
    {
        for (var k = 0; k < Count; k++)
        {
            if (!Get(k).IsNormalized(form))
            {
                return false;
            }
        }

        return true;
    }

    public UserInputForms Normalize(NormalizationForm form) => Transform(input => PasswordText.Normalize(input, form));

    public UserInputForms? Fold()
    {
        var changed = false;
        var folded = Transform(input =>
        {
            var result = LatinFolding.Fold(input);
            changed |= result is not null;
            return result ?? Copy(input);
        });
        if (changed)
        {
            return folded;
        }

        folded.Dispose();
        return null;
    }

    public bool ContainsMappableCharacters() => KeyboardLayouts.ContainsMappableCharacters(_text.Span);

    public UserInputForms MapToQwerty()
    {
        var mapped = new SensitiveBuffer<char>(_text.Length);
        KeyboardLayouts.MapToQwerty(_text.Span, mapped.Span);
        return new UserInputForms(mapped, [.. _lengths]);
    }

    public UserInputIndex CreateIndex()
    {
        var lengths = new int[Count];
        using var text = new SensitiveBuffer<char>(_text.Length);
        var written = 0;
        for (var k = 0; k < Count; k++)
        {
            var input = Get(k);
            lengths[k] = PasswordText.AnalysisLength(input, PasswordToolkit.MaxLength);
            input[..lengths[k]].CopyTo(text.Span[written..]);
            written += lengths[k];
        }

        return UserInputIndex.Create(text.Span[..written], lengths);
    }

    public void Dispose() => _text.Dispose();

    private static UserInputForms Join(SensitiveBuffer<char>[] parts)
    {
        var total = 0;
        foreach (var part in parts)
        {
            total += part.Length;
        }

        var text = new SensitiveBuffer<char>(total);
        var lengths = new int[parts.Length];
        var written = 0;
        for (var k = 0; k < parts.Length; k++)
        {
            parts[k].Span.CopyTo(text.Span[written..]);
            lengths[k] = parts[k].Length;
            written += lengths[k];
        }

        return new UserInputForms(text, lengths);
    }

    private static SensitiveBuffer<char> Copy(ReadOnlySpan<char> source)
    {
        var buffer = new SensitiveBuffer<char>(source.Length);
        source.CopyTo(buffer.Span);
        return buffer;
    }

    private static void DisposeAll(SensitiveBuffer<char>?[] parts)
    {
        foreach (var part in parts)
        {
            part?.Dispose();
        }
    }

    private ReadOnlySpan<char> Get(int k)
    {
        var start = 0;
        for (var previous = 0; previous < k; previous++)
        {
            start += _lengths[previous];
        }

        return _text.Span.Slice(start, _lengths[k]);
    }

    private UserInputForms Transform(TransformInput transform)
    {
        var parts = new SensitiveBuffer<char>[Count];
        try
        {
            for (var k = 0; k < Count; k++)
            {
                parts[k] = transform(Get(k));
            }

            return Join(parts);
        }
        finally
        {
            DisposeAll(parts);
        }
    }

    private delegate SensitiveBuffer<char> TransformInput(ReadOnlySpan<char> input);
}
