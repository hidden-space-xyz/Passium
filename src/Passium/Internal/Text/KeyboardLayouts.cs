namespace Passium.Internal.Text;

internal static class KeyboardLayouts
{
    private const string NonLatinKeys =
        "йцукенгшщзхъфывапролджэячсмитьбюё" +
        "ЙЦУКЕНГШЩЗХЪФЫВАПРОЛДЖЭЯЧСМИТЬБЮЁ" +
        "іїєІЇЄ" +
        "ςερτυθιοπασδφγηξκλζχψωβνμ" +
        "ΕΡΤΥΘΙΟΠΑΣΔΦΓΗΞΚΛΖΧΨΩΒΝΜ";

    private const string QwertyKeys =
        "qwertyuiop[]asdfghjkl;'zxcvbnm,.`" +
        "QWERTYUIOP{}ASDFGHJKL:\"ZXCVBNM<>~" +
        "s]'S}\"" +
        "wertyuiopasdfghjklzxcvbnm" +
        "ERTYUIOPASDFGHJKLZXCVBNM";

    private static readonly Dictionary<char, char> Map = BuildMap();

    public static bool ContainsMappableCharacters(ReadOnlySpan<char> text)
    {
        foreach (char c in text)
        {
            if (Map.ContainsKey(c))
            {
                return true;
            }
        }

        return false;
    }

    public static void MapToQwerty(ReadOnlySpan<char> source, Span<char> destination)
    {
        for (int k = 0; k < source.Length; k++)
        {
            destination[k] = Map.TryGetValue(source[k], out char mapped) ? mapped : source[k];
        }
    }

    private static Dictionary<char, char> BuildMap()
    {
        if (NonLatinKeys.Length != QwertyKeys.Length)
        {
            throw new InvalidOperationException("Keyboard layout tables are inconsistent.");
        }

        var map = new Dictionary<char, char>(NonLatinKeys.Length);
        for (int k = 0; k < NonLatinKeys.Length; k++)
        {
            map.Add(NonLatinKeys[k], QwertyKeys[k]);
        }

        return map;
    }
}
