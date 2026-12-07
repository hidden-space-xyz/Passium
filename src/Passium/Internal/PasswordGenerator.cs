using System.Security.Cryptography;

namespace Passium.Internal;

internal static class PasswordGenerator
{
    public const string LowercaseCharacters = "abcdefghijklmnopqrstuvwxyz";
    public const string UppercaseCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    public const string DigitCharacters = "0123456789";
    public const string SymbolCharacters = "!\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~";

    private const int MaxAlphabetLength = 94;
    private const int RandomBlockLength = 256;

    public static SecurePassword Generate(int length, CharacterSets characterSets)
    {
        Span<char> alphabetBuffer = stackalloc char[MaxAlphabetLength];
        ReadOnlySpan<char> alphabet = BuildAlphabet(characterSets, alphabetBuffer);
        var password = new SecurePassword(length);
        try
        {
            using var random = new SensitiveBuffer<byte>(RandomBlockLength);
            do
            {
                Fill(password.Characters, alphabet, random.Span);
            }
            while (!ContainsEverySet(password.Characters, characterSets));

            return password;
        }
        catch
        {
            password.Dispose();
            throw;
        }
    }

    internal static ReadOnlySpan<char> BuildAlphabet(CharacterSets characterSets, Span<char> destination)
    {
        int length = 0;
        length += Append(characterSets, CharacterSets.Lowercase, LowercaseCharacters, destination[length..]);
        length += Append(characterSets, CharacterSets.Uppercase, UppercaseCharacters, destination[length..]);
        length += Append(characterSets, CharacterSets.Digits, DigitCharacters, destination[length..]);
        length += Append(characterSets, CharacterSets.Symbols, SymbolCharacters, destination[length..]);
        return destination[..length];
    }

    internal static void Fill(Span<char> destination, ReadOnlySpan<char> alphabet, Span<byte> random)
    {
        int acceptedLimit = 256 - (256 % alphabet.Length);
        int position = random.Length;
        for (int k = 0; k < destination.Length; k++)
        {
            int value;
            do
            {
                if (position == random.Length)
                {
                    RandomNumberGenerator.Fill(random);
                    position = 0;
                }

                value = random[position++];
            }
            while (value >= acceptedLimit);

            destination[k] = alphabet[value % alphabet.Length];
        }
    }

    internal static bool ContainsEverySet(ReadOnlySpan<char> password, CharacterSets characterSets)
    {
        CharacterSets found = CharacterSets.None;
        foreach (char c in password)
        {
            found |= Classify(c);
        }

        return (found & characterSets) == characterSets;
    }

    private static int Append(CharacterSets selected, CharacterSets set, string characters, Span<char> destination)
    {
        if ((selected & set) == 0)
        {
            return 0;
        }

        characters.CopyTo(destination);
        return characters.Length;
    }

    private static CharacterSets Classify(char c)
    {
        if (char.IsAsciiLetterLower(c))
        {
            return CharacterSets.Lowercase;
        }

        if (char.IsAsciiLetterUpper(c))
        {
            return CharacterSets.Uppercase;
        }

        return char.IsAsciiDigit(c) ? CharacterSets.Digits : CharacterSets.Symbols;
    }
}
