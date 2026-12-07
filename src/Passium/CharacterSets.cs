namespace Passium;

/// <summary>
/// Character sets allowed in a password created by <see cref="PasswordToolkit.Generate(int, CharacterSets)"/>.
/// Every selected set appears at least once in the generated password.
/// </summary>
[Flags]
public enum CharacterSets
{
    /// <summary>No characters. Not accepted by the generator.</summary>
    None = 0,

    /// <summary>The 26 ASCII lowercase letters <c>a</c> to <c>z</c>.</summary>
    Lowercase = 1,

    /// <summary>The 26 ASCII uppercase letters <c>A</c> to <c>Z</c>.</summary>
    Uppercase = 2,

    /// <summary>The 10 ASCII digits <c>0</c> to <c>9</c>.</summary>
    Digits = 4,

    /// <summary>The 32 ASCII special characters listed by OWASP: <c>!"#$%&amp;'()*+,-./:;&lt;=&gt;?@[\]^_`{|}~</c>.</summary>
    Symbols = 8,

    /// <summary>All 94 printable ASCII characters other than the space.</summary>
    All = Lowercase | Uppercase | Digits | Symbols,
}
