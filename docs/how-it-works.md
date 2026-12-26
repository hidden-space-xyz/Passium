# How Passium works

Passium exposes three operations through `PasswordToolkit`:

| Operation          | What it models or does                                                                                                                                            | Implementation                                                                                                                            |
| ------------------ | ----------------------------------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------- |
| `MeasureStrength`  | An attacker who tries the user's own details, dictionary words of 23 languages, names, keyboard walks, repeats, sequences, dates and l33t variants first (zxcvbn) | Clean-room C# port of zxcvbn-ts 4.3.0 with every language package and **parity** with the reference implementation on 51,030 test vectors |
| `CheckBreachAsync` | An attacker holding the passwords already exposed in data breaches                                                                                                | Have I Been Pwned Pwned Passwords range API with k-anonymity and response padding                                                         |
| `Generate`         | A password nobody can predict                                                                                                                                     | `RandomNumberGenerator` with rejection sampling, returned in a zeroable `SecurePassword`                                                  |

Every operation accepts at most `PasswordToolkit.MaxLength` = 256 UTF-16 code units (`string.Length`). NIST SP
800-63B-4 section 3.1.1.2 asks verifiers to permit at least 64 characters; 256 code units are at least 128 code
points, and the limit, the default `maxLength` of zxcvbn-ts, bounds CPU and memory per call.
`MeasureStrength` also accepts up to `PasswordToolkit.MaxUserInputs` = 16 user inputs of up to 256 code units each. No
standard sets that number: it bounds the work a single measurement does with them.

## How the strength is computed

1. The password is checked for well-formed UTF-16 and the length limit, then normalized to **NFC** (NIST SP 800-63B-4 section 3.1.1.2). Alternative forms are measured as well and the weakest result wins: the **NFKC** form (defeats full-width and other look-alike characters), the NFKC form **without Latin diacritics** (the Unicode CLDR `Latin-ASCII` rule: nonspacing marks after Latin letters and digits are removed and letters such as `ß`, `æ`, `ø` or `ł` become `ss`, `ae`, `o` or `l`, so `contraseña` is also measured as `contrasena`) and the **QWERTY transliteration** of Cyrillic and Greek letters (detects keyboard walks and common passwords typed with a Russian, Ukrainian or Greek layout, such as `пароль` = `gfhjkm`). User inputs go through the same forms, so the user input `Zórbaxian` also catches the password `zorbaxian`.
2. **zxcvbn** finds the minimum-guess decomposition of the whole password into patterns (dictionary words, reversed and l33t words, keyboard walks, repeats, sequences, years, dates, separators and word sequences such as `oneTwoThree`) and estimates the number of guesses. User inputs form one more dictionary, ranked in the order they are given. Its search grows roughly with the square of the length, so 256 adversarial characters take up to about 12 milliseconds rather than microseconds (see [Performance](#performance)). A form that NFKC or diacritic folding expands beyond 256 code units (a single ligature such as `U+FDFA` becomes 18 characters) is analysed on its first 256 code units, as zxcvbn-ts does with its default `maxLength`; the other forms are always measured whole.
3. The grade uses the zxcvbn thresholds: `< 10^3` VeryWeak, `< 10^6` Weak, `< 10^8` Fair, `< 10^10` Strong, otherwise VeryStrong. `EntropyBits` is `log2` of the same guess estimate, so the two always agree.

An unknown estimate (`NaN`) is reported as `VeryWeak` with 0 bits, and so is a default `PasswordStrengthResult`.

## Parity with zxcvbn-ts

The port reproduces `@zxcvbn-ts/core` 4.3.0 exactly, configured with the dictionaries of all 24 language packages and the `common` keyboard graphs: matchers, the bounded l33t walk (100,000 index searches per password), user inputs, word sequences, separators, the optimal-sequence search with its bruteforce bounds, guess formulas and floating point evaluation order. `scripts/parity/generate-vectors.mjs` runs the npm packages (integrity verified with their published SHA-512) on 4,270 curated, generated and adversarial passwords that are versioned in `tests/Passium.Tests/Vectors`; a further 46,760 vectors from a different seed were verified during development. Every guess count, score, pattern, matched word, dictionary name and rank, substitution, keyboard graph, date and word sequence matches, and the tests also check that the embedded dictionaries, keyboard graphs and l33t table are the reference ones. Guess counts must agree to a relative 1e-9 and are in practice bit-for-bit identical; only the derived `guessesLog10` of zxcvbn-ts, which Passium does not expose, can differ in its last bit because .NET and JavaScript compute logarithms differently. Set `PASSIUM_PARITY_VECTORS` to the path of a larger vector file to run an extended parity check.

The dictionaries hold 1,324,923 distinct words: common words, Wikipedia words, first names and last names of Arabic, Chinese, Croatian, Czech, Danish, Dutch (Belgium), English, Finnish, French, German, Indonesian, Italian, Japanese, Korean, Kurdish, Persian, Polish, Portuguese (Brazil), Romanian, Russian, Spanish (Spain), Thai and Turkish, the 49,233 most common passwords, the EFF diceware list and, for most languages, numbers, weekdays, months, colors, planets and other word sequences. They are stored sorted, so a dictionary lookup narrows a range of words one character at a time. The Arabic, Chinese, Japanese, Persian and Russian packages store their words transliterated to the Latin alphabet (`razrabotchik`, not `разработчик`), so words typed in those scripts are only caught by the keyboard transliteration; the Korean and Thai packages use their own scripts.

Accented words also match the dictionaries through their unaccented spelling (`corazón` as `corazon`). Words of languages without a zxcvbn-ts package and words typed with the wrong keyboard layout, such as `nhfycajhvth` (the Russian `трансформер` typed on a QWERTY layout), match no dictionary, so zxcvbn rates them like random characters.

Deliberate differences from a default zxcvbn-ts setup:

- The reference year for dates and years is the current UTC year at each call instead of the local year when the module loads.
- The optional Levenshtein matching of zxcvbn-ts (off by default) is not ported.
- At most 16 user inputs of at most 256 characters each are accepted, and only as strings; zxcvbn-ts sets no limit and also converts numbers and booleans.
- Lowercasing maps each code point with the invariant simple case mapping, `U+0130` to `i` and a capital sigma that ends a word to `ς`, as zxcvbn-ts does; characters added in recent Unicode versions follow the platform's casing tables and character categories.
- Malformed UTF-16 is rejected by the public API, so the vectors only contain well-formed passwords.
- A `NaN` guess estimate yields `VeryWeak` instead of `VeryStrong`.

## The breach check

`CheckBreachAsync` hashes the UTF-8 password with SHA-1, as the Pwned Passwords range API requires, and sends only the first 5 hexadecimal characters to `https://api.pwnedpasswords.com/range/{prefix}` with `Add-Padding: true`, so the response size does not reveal the prefix. The returned suffixes are compared locally. When NFC normalization changes the password, the NFC form and the raw input are both checked and the password counts as breached if either form is.

The request goes through one process-wide `HttpClient` with a hardened `SocketsHttpHandler` and a 5-minute connection lifetime, as Microsoft recommends for long-lived clients: TLS 1.2 or 1.3 only, online certificate revocation checks, no redirects, no cookies and no trace headers. Each lookup has 5 seconds and the response at most 1 MiB. A non-200 status, a timeout, a network or TLS error, an oversized or malformed body or a body without entries yields `BreachStatus.Unavailable`, never `NotBreached`; only cancellation through the caller's token throws. The full hash lives in a pinned buffer that is zeroed when the check ends.

## The generator

`Generate` fills a pinned buffer with bytes from `RandomNumberGenerator`, the operating system's cryptographically secure generator, as OWASP ASVS 5.0 requires for values that must not be guessable. Each character is chosen by rejection sampling: bytes at or above the largest multiple of the alphabet size are discarded, so every character is equally likely and there is no modulo bias. A password that misses one of the selected sets is discarded and drawn again, which keeps the result uniform over all passwords that contain every selected set. The random bytes are zeroed afterwards and the password is returned in a `SecurePassword`.

| `CharacterSets` | Characters                                          | Bits per character |
| --------------- | --------------------------------------------------- | -----------------: |
| `Lowercase`     | `a` to `z`                                          |               4.70 |
| `Uppercase`     | `A` to `Z`                                          |               4.70 |
| `Digits`        | `0` to `9`                                          |               3.32 |
| `Symbols`       | The 32 OWASP password special characters (no space) |               5.00 |
| `All`           | The 94 printable ASCII characters other than space  |               6.55 |

Lengths from 8 (the shortest password NIST SP 800-63B-4 permits) to 256 are accepted. A 20-character password over
`All` carries about 131 bits, above the 128 bits ASVS asks of random secrets; NIST requires at least 15 characters
for passwords used as a single factor.

`SecurePassword` replaces `SecureString`, which Microsoft no longer recommends for new .NET code because its plain text
is still exposed when used and it is not encrypted outside Windows. `SecurePassword` keeps its characters in a pinned
array that is overwritten with zeros on `Dispose` or, if it is never disposed, by its finalizer, and lets them be read
as a span instead of a `string` that cannot be erased.

## Standards mapping

| Requirement                                                             | Source                                     | Passium                                                                                             |
| ----------------------------------------------------------------------- | ------------------------------------------ | --------------------------------------------------------------------------------------------------- |
| Permit at least 64 characters                                           | NIST 800-63B-4 3.1.1.2, ASVS 6.2.9         | Every method accepts up to 256 UTF-16 code units                                                    |
| Passwords of at least 15 characters (single factor) or 8 (multi-factor) | NIST 800-63B-4 3.1.1.2                     | `Generate` accepts 8 or more characters                                                             |
| Apply NFC normalization                                                 | NIST 800-63B-4 3.1.1.2                     | Strength and breach checks use the NFC form                                                         |
| No composition rules                                                    | NIST 800-63B-4 3.1.1.2, ASVS 6.2.5         | Strength is estimated from guesses, never from character classes                                    |
| Compare against context-specific words (username, service name)         | NIST 800-63B-4 3.1.1.2, ASVS 6.2.11        | Up to 16 user inputs per measurement                                                                |
| Compare against common, expected or compromised passwords               | NIST 800-63B-4 3.1.1.2, ASVS 6.2.4, 6.2.12 | 1.3 million words of 23 languages (49,233 common passwords) and the Have I Been Pwned breach check  |
| Generate non-guessable values with a CSPRNG                             | ASVS 5.0 (Cryptography, Random Values)     | `Generate` uses `RandomNumberGenerator` with unbiased rejection sampling                            |
| Verify the entire password, no truncation                               | NIST 800-63B-4 3.1.1.2, ASVS 6.2.8         | zxcvbn and the breach check use the whole password; only forms expanded past 256 code units are cut |

Minimum length rules, rate limiting, salted hashing with a memory-hard function, MFA and secure transport of the
password remain the responsibility of the application.

## Performance

Indicative single-thread figures measured with BenchmarkDotNet on .NET 10 (x64); absolute values depend on the
hardware:

| `MeasureStrength` password                              |     Time | Allocated |
| ------------------------------------------------------- | -------: | --------: |
| `password`                                              |  31.9 µs |  117.1 KB |
| `P@ssw0rd2024!`                                         | 114.9 µs |  202.5 KB |
| `Gx7$Mq2!Zr9@Lk4#`                                      |  87.2 µs |  130.7 KB |
| 34-character passphrase                                 | 133.2 µs |  389.9 KB |
| 256 characters repeating a random 16-block              |   1.8 ms |    2.4 MB |
| 256 dense dictionary words                              |   5.6 ms |    4.6 MB |
| 256 l33t symbols (adversarial)                          |   6.8 ms |    6.5 MB |
| 256 characters of `ab` (adversarial repeat, worst case) |  12.4 ms |    8.5 MB |

zxcvbn's cost grows roughly with the square of the length, so long adversarial inputs dominate. With 388
dictionaries a common substring matches dozens of them, so each measurement weighs hundreds of dictionary matches;
the times are in line with the reference zxcvbn-ts on the same data. A password whose NFKC form, form without
diacritics or keyboard transliteration differs, or whose user inputs do, is measured once per form, up to four times in
total.

`Generate` takes 0.6 µs for 16 characters and 2.1 µs for 256 over `CharacterSets.All`, allocating only the
`SecurePassword` and its pinned buffers.

The first measurement loads and verifies the embedded dictionaries (about 250 ms; 32 MiB retained for the 1.3 million
words). `CheckBreachAsync` and `Generate` do not load them.

## References

- NIST SP 800-63B-4, *Digital Identity Guidelines: Authentication and Authenticator Management*, 2025. <https://pages.nist.gov/800-63-4/sp800-63b.html>
- OWASP Application Security Verification Standard 5.0, V6 Authentication. <https://github.com/OWASP/ASVS/tree/master/5.0/en>
- D. L. Wheeler, *zxcvbn: Low-Budget Password Strength Estimation*, USENIX Security 2016. <https://github.com/dropbox/zxcvbn>
- zxcvbn-ts, *zxcvbn for TypeScript and its language packages*, version 4.3.0. <https://github.com/zxcvbn-ts/zxcvbn>
- Unicode CLDR 49, *Latin-ASCII transform*. <https://github.com/unicode-org/cldr/blob/release-49/common/transforms/Latin-ASCII.xml>
- Have I Been Pwned API v3, Pwned Passwords. <https://haveibeenpwned.com/API/v3#PwnedPasswords>
