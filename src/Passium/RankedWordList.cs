namespace Passium;

/// <summary>
/// A custom blocklist or word list ordered from most to least likely, used in addition to the built-in zxcvbn
/// dictionaries (for example organisation names, product names, local-language words or an internal list of
/// compromised passwords).
/// </summary>
/// <remarks>
/// Words are compared case-insensitively using invariant lowercasing. The first occurrence of a word defines its
/// rank, consistent with zxcvbn ranked dictionaries where a lower rank means fewer guesses.
/// </remarks>
public sealed class RankedWordList
{
    /// <summary>Maximum number of characters accepted for a single word.</summary>
    public const int MaxWordLength = 255;

    /// <summary>Maximum number of words accepted in a single dictionary.</summary>
    public const int MaxWordCount = 5_000_000;

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "passwords", "english_wikipedia", "female_names", "surnames", "us_tv_and_film", "male_names", "user_inputs",
    };

    /// <summary>
    /// Creates a ranked word list.
    /// </summary>
    /// <param name="name">A unique, non-empty name, reported as the dictionary name of matches, made of ASCII letters, digits, '-' or '_' (at most 64 characters).</param>
    /// <param name="wordsByFrequency">Words ordered from most to least common. Empty entries are ignored.</param>
    /// <exception cref="ArgumentException">The name is invalid or reserved, or a word is too long.</exception>
    public RankedWordList(string name, IEnumerable<string> wordsByFrequency)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(wordsByFrequency);
        if (name.Length > 64 || !IsValidName(name))
        {
            throw new ArgumentException("Dictionary names must contain 1 to 64 ASCII letters, digits, '-' or '_'.", nameof(name));
        }

        if (ReservedNames.Contains(name))
        {
            throw new ArgumentException("The dictionary name is reserved by a built-in dictionary.", nameof(name));
        }

        var words = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string word in wordsByFrequency)
        {
            if (string.IsNullOrEmpty(word))
            {
                continue;
            }

            if (word.Length > MaxWordLength || !Internal.Text.PasswordText.IsWellFormedUtf16(word))
            {
                throw new ArgumentException($"Dictionary words must be well-formed UTF-16 and must not exceed {MaxWordLength} characters.", nameof(wordsByFrequency));
            }

            string lower = word.ToLowerInvariant();
            if (seen.Add(lower))
            {
                words.Add(lower);
                if (words.Count > MaxWordCount)
                {
                    throw new ArgumentException($"Dictionaries must not exceed {MaxWordCount} words.", nameof(wordsByFrequency));
                }
            }
        }

        Name = name;
        Words = words.AsReadOnly();
    }

    /// <summary>Gets the dictionary name reported in pattern matches.</summary>
    public string Name { get; }

    /// <summary>Gets the distinct lowercase words in rank order (index 0 has rank 1).</summary>
    public IReadOnlyList<string> Words { get; }

    private static bool IsValidName(string name)
    {
        foreach (char c in name)
        {
            if (!char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_')
            {
                return false;
            }
        }

        return true;
    }
}
