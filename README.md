<p align="center">
  <img
    width="100%"
    alt="Passium"
    src="https://capsule-render.vercel.app/api?type=waving&height=220&color=0:312e81,50:6d28d9,100:c084fc&text=Passium&fontColor=ffffff&fontSize=60&fontAlign=50&fontAlignY=40&animation=fadeIn"
  />
</p>
<p align="center">
  <img alt=".NET" src="https://img.shields.io/badge/.NET_10-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" />
  <img alt="NuGet" src="https://img.shields.io/badge/NuGet-004880?style=for-the-badge&logo=nuget&logoColor=white" />
  <img alt="Zero dependencies" src="https://img.shields.io/badge/Zero_dependencies-2EA44F?style=for-the-badge" />
  <img alt="NIST SP 800-63B-4" src="https://img.shields.io/badge/NIST_SP_800--63B--4-1F4E79?style=for-the-badge" />
  <img alt="License" src="https://img.shields.io/badge/GPL--3.0-red?style=for-the-badge&logo=gnu&logoColor=white" />
</p>

<p align="center">
  <img alt="Release" src="https://img.shields.io/github/v/release/hidden-space-xyz/Passium?style=for-the-badge&label=Release&color=2EA44F&logo=github&logoColor=white" />
  <img alt="CI" src="https://img.shields.io/github/actions/workflow/status/hidden-space-xyz/Passium/ci.yml?style=for-the-badge&label=CI&logo=githubactions&logoColor=white" />
  <a href="https://github.com/hidden-space-xyz/Passium/actions/workflows/codeql.yml">
    <img alt="CodeQL" src="https://img.shields.io/github/actions/workflow/status/hidden-space-xyz/Passium/codeql.yml?branch=develop&style=for-the-badge&label=CodeQL&logo=github&logoColor=white" />
  </a>
</p>

# 🔑 Passium

**Passium estimates how many guesses an attacker needs to find a password and enforces a NIST SP 800-63B-4
password policy, for high-assurance .NET 10 systems.**

## 📋 What Passium Does For You

- **🛡️ Reject Weak Passwords** — Common passwords, dictionary words, names, keyboard walks, dates and l33t variants are caught before they are accepted
- **📏 Apply NIST SP 800-63B-4** — Length rules counted in code points, Unicode normalization, blocklists and no composition rules
- **💬 Tell Users Why** — Every rejection reason is reported, with warnings and suggestions in English and Spanish
- **🔍 Catch Breached Passwords** — An optional Have I Been Pwned check sends only 5 hexadecimal characters of the hash
- **🔒 Keep Secrets Secret** — Results, exceptions and `ToString()` never contain the password

## ⭐ Features

- **🧮 zxcvbn 4.4.2 Port** — Clean-room C# port with bit-for-bit parity against the reference implementation (62,187 test vectors)
- **🔗 Markov Model** — Order-5 character model with interpolated Witten-Bell smoothing and guess numbers calibrated by Monte Carlo sampling, the approach Microsoft Edge adopted in Edge 147
- **📉 Most Pessimistic Signal Wins** — The final estimate is the minimum of both models, and a breached password is always rated VeryWeak
- **🌐 Unicode Aware** — NFC normalization, an NFKC check against full-width look-alikes and QWERTY transliteration of Cyrillic and Greek keyboard walks
- **📚 Custom Word Lists** — Context words (user name, e-mail, organisation) and ranked lists for local languages and internal blocklists
- **🛡️ Verified Embedded Data** — Dictionaries and the Markov model are checked against SHA-256 digests compiled into the assembly
- **⏱️ Bounded Work** — Input size limits and no regular expressions on untrusted input
- **📦 Zero Dependencies** — No NuGet packages; trimmable, AOT-compatible, thread-safe and allocation-conscious
- **👁️ Zero Data Collection** — No telemetry, no logging and no network access unless a breach checker is configured
- **💯 Completely Free** — Open-source and free to use, forever

## 🚀 Usage

```csharp
using Passium;

var evaluator = new PasswordStrengthEvaluator();

PasswordStrengthResult result = evaluator.Evaluate(password, contextWords: [userName, email, "Contoso Bank"]);
if (result.Score < PasswordScore.VeryStrong)
{
    Console.WriteLine(result.Feedback.GetWarningText());
    foreach (string suggestion in result.Feedback.GetSuggestionTexts())
    {
        Console.WriteLine(suggestion);
    }
}
```

Policy validation with every rejection reason (NIST SP 800-63B-4 requires telling the user why):

```csharp
using Passium.Policy;

PasswordValidationResult validation = evaluator.Validate(password, PasswordPolicy.Default, [userName, email]);
if (!validation.IsValid)
{
    foreach (PasswordPolicyViolation violation in validation.Violations)
    {
        // TooShort, TooLong, InvalidCharacters, CommonPassword, ContextSpecificWord,
        // Breached, BreachCheckUnavailable, BreachCheckNotPerformed, InsufficientStrength
    }
}
```

Online breach checking (only 5 hexadecimal characters of the SHA-1 hash leave the process):

```csharp
using Passium.Breach;

using var pwned = new PwnedPasswordsClient();
var evaluator = new PasswordStrengthEvaluator(new PassiumOptions(), pwned);

PasswordValidationResult validation = await evaluator.ValidateAsync(
    password.AsMemory(),
    PasswordPolicy.Default,
    [userName, email],
    cancellationToken);
```

The public API lives in four namespaces: `Passium` (evaluator, options and results), `Passium.Policy`,
`Passium.Breach` and `Passium.Feedback`.

> [!NOTE]
> Register a single evaluator for the lifetime of the application, for example `services.AddSingleton(evaluator)`.
> When using `IHttpClientFactory`, pass the factory's `HttpClient` to `new PwnedPasswordsClient(httpClient)`; its
> TLS, proxy and redirect configuration is then your responsibility.

## ⬇️ Download

Grab the package from the [latest release](https://github.com/hidden-space-xyz/Passium/releases/latest).
Packages are not published to nuget.org:

| Asset                      | Content       |
| -------------------------- | ------------- |
| `Passium.<version>.nupkg`  | Library       |
| `Passium.<version>.snupkg` | Debug symbols |

Put both files in a folder and add it as a package source:

```bash
dotnet add package Passium --version <version> --source <folder>
```

Every asset carries a signed build provenance attestation:
`gh attestation verify <asset> --repo hidden-space-xyz/Passium`.

## 🧠 How It Works

Passium combines three independent signals and always keeps the most pessimistic one:

| Estimator                    | What it models                                                                                                   | Implementation                                                                                                |
| ---------------------------- | ---------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------- |
| **zxcvbn 4.4.2**             | An attacker who tries dictionary words, names, keyboard walks, repeats, sequences, dates and l33t variants first | Clean-room C# port with **bit-for-bit parity** against the reference implementation (62,187 test vectors)     |
| **Markov model**             | An attacker who enumerates character strings in the order real users choose them                                 | Order-5 character model, interpolated Witten-Bell smoothing, guess numbers calibrated by Monte Carlo sampling |
| **Breach corpus** (optional) | An attacker holding the passwords already exposed in data breaches                                               | Have I Been Pwned Pwned Passwords range API with k-anonymity and response padding, or any local mirror        |

### How the score is computed

1. The password is checked for well-formed UTF-16 and the input size limit, then normalized to **NFC** (NIST SP 800-63B-4 section 3.1.1.2). Alternative forms are evaluated as well and the weakest result wins: the **NFKC** form (defeats full-width and other look-alike characters), the NFC form when NFKC normalization is configured, and the **QWERTY transliteration** of Cyrillic and Greek letters (detects keyboard walks and common passwords typed with a Russian, Ukrainian or Greek layout, such as `пароль` = `gfhjkm`). Policy length rules use the shortest of the evaluated forms, so compatibility expansions can never satisfy a minimum length.
2. **zxcvbn** finds the minimum-guess decomposition of the password into patterns and estimates the number of guesses.
3. The **Markov model** computes the probability of the password character by character (`-log2 P` bits) and converts it into a guess number with the Monte Carlo estimator of Dell'Amico and Filippone: the rank a password would have if an attacker enumerated the model's output in decreasing probability. The conversion is monotonic and never exceeds `1/P`.
4. The final guess estimate is the **minimum** of both. The score uses the zxcvbn thresholds: `< 10^3` VeryWeak, `< 10^6` Weak, `< 10^8` Fair, `< 10^10` Strong, otherwise VeryStrong.
5. If the breach checker finds the password, the score is forced to **VeryWeak** regardless of the models. The normalized password is checked and, when normalization changed it, the raw input too.

`PasswordStrengthResult.LimitingEstimator` reports which signal decided the result; `Zxcvbn` and `Markov` expose each estimate separately.

### Parity with zxcvbn

The port reproduces zxcvbn 4.4.2 exactly: matchers, l33t enumeration, DP search, guess formulas, floating point evaluation order and feedback texts. `tools/parity/generate-vectors.mjs` runs the official npm package (integrity verified with its published SHA-512) on 4,128 curated and generated passwords that are versioned in `tests/Passium.Tests/Vectors`; a further 58,059 vectors from a different seed were verified during development. Every guess count, score, pattern, matched word, substitution, date and feedback string matches.

Deliberate differences, all of which only make Passium more conservative or more correct:

- zxcvbn uses JavaScript objects as dictionaries, so substrings such as `constructor` or `__proto__` collide with `Object.prototype` and produce `NaN` guesses. Passium treats them as the ordinary dictionary words they are. These inputs are excluded from the parity vectors.
- `RecognizeRecentYearsAfter2019` (default `true`) extends the recent-year pattern, which zxcvbn 4.4.2 stops at 2019. Set it to `false` for strict parity.
- The reference year comes from `PassiumOptions.TimeProvider` instead of being frozen when the module loads.
- Lowercasing is done per UTF-16 code unit with invariant rules, so positions never shift (JavaScript's `toLowerCase` can change the string length for characters such as `U+0130`).
- A `NaN` guess estimate yields `VeryWeak` instead of `VeryStrong`.

### The Markov model

Microsoft has described its Edge estimator only at a conceptual level and has not published the model, so Passium implements the published method instead:

- Character-level Markov chain of order 5 (four characters of context) over printable ASCII plus a boundary symbol and an `OTHER` symbol for any other code point, which emits one of 32 equiprobable characters (5 extra bits, a deliberately conservative choice).
- Interpolated Witten-Bell smoothing at every order down to a uniform distribution, so the model is a proper probability distribution and no transition has zero probability (verified by tests).
- Trained on the union of the SecLists `Pwdb_top-1000000` and `xato-net-10-million-passwords-1000000` lists: 1.64 million distinct passwords after NFC normalization, of which about 10 % are held out for evaluation and 1.48 million are used for training. Both lists are ordered by frequency, so passwords are weighted with a Zipf-like law (`rank^-0.8`) to approximate how often users choose them.
- Guess numbers are calibrated with 2,000,000 samples drawn exactly from the model.
- Only n-gram statistics are embedded, never the passwords.

The full build report, with corpus hashes and score distributions, is in [docs/markov-model-report.md](docs/markov-model-report.md). On held-out leaked passwords the Markov estimate lowers the zxcvbn score for about 1.4 % of them. Its value is on password-like strings that the zxcvbn dictionaries do not contain: for example `ichliebedich` drops from VeryStrong (10^12 guesses according to zxcvbn) to Strong (10^9.5), the direction the Edge team reports for this example.

## 🔒 Security

### How passwords are protected

| Layer                       | What Passium does                                                                                                                                                                                                                                                                                                                                                                                       |
| --------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **No secrets in results**   | Results, exceptions and `ToString()` never contain the password; `ToString()` reports only the score and the limiting estimator. Pattern details are hidden by default (`MatchDetailLevel.None`); `Patterns` exposes pattern kinds and positions only; `Full` adds fragments, ranks, dates and per-pattern guesses and must be treated as sensitive                                                     |
| **Memory hygiene**          | Internal copies of the password text (normalized and alternative forms, lowercase and reversed buffers, l33t translations, UTF-8 bytes, SHA-1 digest and hex) live in pinned arrays that are zeroed with `CryptographicOperations.ZeroMemory` after use. Derived metadata (match positions, dictionary ranks, dates) lives in ordinary managed objects until collected                                  |
| **Embedded data integrity** | Dictionaries and the Markov model are Brotli-compressed resources whose SHA-256 digests are compiled into the assembly and checked, in constant time, before use. A mismatch throws `InvalidDataException`; the evaluator never runs on partial or altered data                                                                                                                                         |
| **Bounded work**            | Inputs above `MaxInputLength` (4,096 UTF-16 code units by default) are rejected before any processing, the pattern search analyses at most `MaxAnalyzedLength` (128) code units, and no regular expressions are evaluated on untrusted input                                                                                                                                                            |
| **Fail closed**             | Unknown breach status (timeout, network error, unexpected status, malformed, corrupt or oversized response, throwing custom checker) is reported as `Unavailable`, which `PasswordPolicy` treats as a violation unless `AllowBreachCheckFailure` is set. Synchronous `Validate` on an evaluator that has a breach checker reports `BreachCheckNotPerformed`, so the check cannot be skipped by accident |
| **Breach check transport**  | `PwnedPasswordsClient` always sends `Add-Padding: true`, accepts only absolute HTTPS endpoints without credentials, pins TLS 1.2/1.3, checks certificate revocation online, disables redirects and cookies, limits response size (1 MiB) and total time (5 s), validates every response line and ignores padding entries. It detaches the ambient `Activity` and does not propagate trace headers       |

Even the overall guess estimate is password-derived (for a single dictionary word it reveals the rank), so do not
log results. Pass passwords as `ReadOnlySpan<char>` or `ReadOnlyMemory<char>` backed by arrays you clear yourself;
a `string` cannot be erased. The caller's trace identifiers and baggage, which often carry user or tenant
identifiers, are never sent with the hash prefix. If you supply an `IHttpClientFactory` client, disable its request
logging: logged URIs contain the prefix.

### Standards mapping

Default policy and limits follow NIST SP 800-63B-4 and OWASP ASVS 5.0. Composition rules are intentionally not
supported.

| Requirement                                                                                           | Source                                             | Passium                                                                                                                                                          |
| ----------------------------------------------------------------------------------------------------- | -------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Minimum 15 characters for single-factor passwords, 8 with MFA                                         | NIST 800-63B-4 3.1.1.2                             | `PasswordPolicy.MinimumLength` defaults to 15; values below 8 are rejected                                                                                       |
| Permit at least 64 characters                                                                         | NIST 800-63B-4 3.1.1.2, ASVS 6.2.9                 | `MaximumLength` defaults to 128; values below 64 are rejected                                                                                                    |
| Count each Unicode code point as one character                                                        | NIST 800-63B-4 3.1.1.2                             | Lengths are counted in code points after normalization                                                                                                           |
| Apply NFC normalization                                                                               | NIST 800-63B-4 3.1.1.2                             | `Normalization = Nfc` by default                                                                                                                                 |
| No composition rules                                                                                  | NIST 800-63B-4 3.1.1.2, ASVS 6.2.5                 | Not supported by design                                                                                                                                          |
| Compare against common, expected or compromised passwords and context-specific words; give the reason | NIST 800-63B-4 3.1.1.2, ASVS 6.2.4, 6.2.11, 6.2.12 | 93,855 built-in words (30,000 common passwords), custom `RankedWordList`s, context words, breach checker; every violation is reported                            |
| Offer guidance to choose a stronger password                                                          | NIST 800-63B-4 3.1.1.2                             | `PasswordFeedback` warnings and suggestions (English and Spanish)                                                                                                |
| Verify the entire password, no truncation                                                             | NIST 800-63B-4 3.1.1.2, ASVS 6.2.8                 | Policy lengths, normalization and breach check use the whole password; only the strength analysis is limited to a prefix, which can only under-estimate strength |

Rate limiting, salted hashing with a memory-hard function, MFA and secure transport of the password remain the
responsibility of the application. [SECURITY.md](SECURITY.md) has the hardening checklist for integrators and
explains how to report a vulnerability.

### Before you start

> [!WARNING]
> Strength estimates model attackers; they are not proofs. A random-looking password that has already leaked can
> only be caught by a breach corpus.

- 🧹 Managed memory cannot be guaranteed to be erased: the caller's own buffers or strings, the runtime's Unicode normalization internals and copies made by the garbage collector before a buffer was pinned are outside Passium's control
- ⏱️ Evaluation time depends on the password content. Do not expose timing to untrusted parties at a granularity that matters to you
- 🔍 The k-anonymity prefix reveals 20 bits of the SHA-1 hash to the breach service. Check once on submission, never on every keystroke. For air-gapped environments implement `IBreachedPasswordChecker` over a local copy of the Pwned Passwords corpus

## ⚙️ Configuration

`PassiumOptions` (all optional):

| Option                          | Default               | Purpose                                                                                                                          |
| ------------------------------- | --------------------- | -------------------------------------------------------------------------------------------------------------------------------- |
| `Normalization`                 | `Nfc`                 | Use the same normalization you apply before hashing                                                                              |
| `EvaluateCompatibilityForm`     | `true`                | Also evaluate the NFKC form and keep the weaker result                                                                           |
| `MaxAnalyzedLength`             | 128                   | Code units analysed by the estimators (16 to 256)                                                                                |
| `MaxInputLength`                | 4096                  | Hard input limit                                                                                                                 |
| `EvaluateKeyboardLayoutForms`   | `true`                | Also evaluate Cyrillic and Greek text as the QWERTY keys it occupies                                                             |
| `MatchDetails`                  | `None`                | `Patterns` or `Full` for diagnostics                                                                                             |
| `AdditionalWordLists`           | empty                 | Organisation names, local-language words, internal blocklists                                                                    |
| `ExpandContextWords`            | `true`                | Also match the alphanumeric parts of context words such as e-mail addresses (at most 256 words of up to 256 characters are used) |
| `RecognizeRecentYearsAfter2019` | `true`                | Treat 2020-2099 as recent years                                                                                                  |
| `TimeProvider`                  | `TimeProvider.System` | Source of the reference year                                                                                                     |

`PasswordPolicy` presets: `Default` (15 to 128 code points, score 4), `NistSingleFactor` (15, score 3) and
`NistMultiFactor` (8, score 3). Set `RequireBreachCheck = true` to make the breach check mandatory.

The built-in dictionaries are English-centric. For other languages add a `RankedWordList` with common local words,
names and passwords, ordered from most to least frequent. Scripts other than Latin, Cyrillic and Greek (for example
CJK, Arabic or Hebrew) are only modelled as generic non-ASCII characters (5 bits each plus the transition cost), so
their estimates are less reliable without local word lists.

## ⚡ Performance

Indicative single-thread figures measured with BenchmarkDotNet on .NET 10 (x64); absolute values depend on the
hardware:

| Password                                    |    Mean | Allocated |
| ------------------------------------------- | ------: | --------: |
| `password`                                  |  3.8 µs |    9.1 KB |
| `P@ssw0rd2024!`                             |  8.4 µs |   18.2 KB |
| `Gx7$Mq2!Zr9@Lk4#`                          |  7.1 µs |   13.9 KB |
| 34-character passphrase                     | 26.2 µs |   34.9 KB |
| 128 random characters                       |  119 µs |   68.9 KB |
| 128 characters of `ab` (adversarial repeat) |  348 µs |    132 KB |
| 128 dense dictionary words (adversarial)    |  847 µs |    379 KB |
| 128 l33t symbols (adversarial worst case)   |  2.4 ms |    1.3 MB |

The first evaluation loads and verifies the embedded data (about 165 ms, 14 MiB retained).

## 🛠️ Building from Source

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) or later
- [PowerShell 7](https://learn.microsoft.com/powershell/scripting/install/installing-powershell) and [Node.js](https://nodejs.org/), only to regenerate the embedded data

### Build and pack

```bash
git clone https://github.com/hidden-space-xyz/Passium.git
cd Passium
dotnet build Passium.slnx
dotnet pack src/Passium/Passium.csproj --configuration Release --output artifacts
```

> [!NOTE]
> Local packages are versioned `0.0.0-local`. Release packages come only from the release workflow.

### Running the tests

```bash
dotnet test Passium.slnx
```

The suite is designed to run unattended on CI: no test depends on wall-clock timing, the network or a specific
locale. Set `PASSIUM_PARITY_VECTORS` to the path of a larger vector file produced by
`tools/parity/generate-vectors.mjs` to run an extended parity check.

### Running the benchmarks

```bash
dotnet run -c Release --project benchmarks/Passium.Benchmarks
```

### Regenerating the embedded data

The data pipeline is reproducible: [`tools/build-data.ps1`](tools/build-data.ps1) downloads the pinned sources,
verifies their SHA-256 hashes (see [data/SOURCES.md](data/SOURCES.md)), rebuilds both resources and the compiled
digests, and regenerates the parity vectors. Running it on the pinned inputs yields byte-identical files.

```bash
pwsh tools/build-data.ps1
```

## 📁 Repository

```text
Passium/
├── src/Passium/                    Library: evaluator, options and results, Breach, Feedback, Policy and Internal
├── src/Passium/Data/               Embedded zxcvbn dictionaries and Markov model, verified by SHA-256
├── tests/Passium.Tests/            xUnit suite: evaluator, policy, breach client, internals and zxcvbn parity
├── benchmarks/Passium.Benchmarks/  BenchmarkDotNet measurements
├── tools/Passium.DataBuilder/      Builds the embedded data and its compiled digests
├── tools/parity/                   Node.js scripts that export zxcvbn data and generate parity vectors
├── tools/                          Pinned source download and the reproducible data pipeline (PowerShell)
├── data/                           Pinned inputs and the hashes of every generated artifact
├── docs/                           Markov model build report
├── scripts/                        Coverage gate
└── .github/workflows/              CI, CodeQL and release pipelines
```

The library has no NuGet dependencies. The data builder compiles the library's data-format sources directly, so
the embedded data is always written in exactly the format the library reads. See [AGENTS.md](AGENTS.md) for the
full layout and coding conventions.

## 💡 How to Contribute

Contributions are welcome from everyone, regardless of technical background. Community suggestions are what
guide where this project goes next.

### For non-developers

- **🐛 Report Bugs** — Found a password that is rated wrongly? Open an issue with the .NET version and Passium version, never with a real password
- **💡 Suggest Features** — Ideas for new features or improvements are welcome as issues
- **🌍 Translations** — Help translate the feedback texts into your language
- **📚 Word Lists** — Suggest openly licensed lists of common passwords and words for other languages
- **📝 Documentation** — Improve or clarify the documentation
- **📣 Spread the Word** — Share the project, blog about it or tell your friends

### For developers

1. Fork the repository.
2. Create a feature branch from `develop`.
3. Implement your changes, with XML documentation and tests.
4. Open a pull request against `develop`; `master` only receives release merges.

Commit messages follow [Conventional Commits](https://www.conventionalcommits.org/). The release workflow
derives the next version from every commit since the latest stable tag: a breaking `!` bumps the major
version, `feat:` bumps minor, and `fix:` or `perf:` bumps patch. Other commit types do not publish a release
by themselves.

The complete gate runs when changes land on `master`, immediately before any release. Run its local
equivalents before opening a pull request:

```bash
dotnet restore Passium.slnx
dotnet tool restore
dotnet build Passium.slnx --configuration Release --no-restore
dotnet test tests/Passium.Tests/Passium.Tests.csproj --configuration Release --no-build --no-restore --coverage --coverage-output-format cobertura --coverage-output coverage.cobertura.xml --coverage-settings tests/Passium.Tests/CodeCoverage.config --results-directory TestResults/coverage
dotnet reportgenerator "-reports:TestResults/coverage/*.cobertura.xml" -targetdir:TestResults/coverage/report "-reporttypes:JsonSummary;Html"
dotnet run --file scripts/check-coverage.cs -- TestResults/coverage/report/Summary.json 95
dotnet format whitespace Passium.slnx --verify-no-changes
```

Security and estimator accuracy improvements are especially welcome. Changes to the estimators need a recognised
source (NIST, OWASP, peer-reviewed work or official API documentation).

### For maintainers

Landing a releasable Conventional Commit on `master` runs build, tests, the 95% library coverage gate and
formatting before packing the NuGet package and its symbols with signed build provenance. The workflow calculates
the tag from the latest stable tag and stamps that exact version into the package, so no source version needs to
be edited. CodeQL scans `develop` and `master` independently and does not block releases, and Dependabot opens one
grouped `bump:` pull request against `develop` every Saturday.
[`.github/workflows/README.md`](.github/workflows/README.md) documents the pipeline in full.

## 📚 References

- NIST SP 800-63B-4, *Digital Identity Guidelines: Authentication and Authenticator Management*, 2025. <https://pages.nist.gov/800-63-4/sp800-63b.html>
- OWASP Application Security Verification Standard 5.0, V6 Authentication. <https://github.com/OWASP/ASVS/tree/master/5.0/en>
- D. L. Wheeler, *zxcvbn: Low-Budget Password Strength Estimation*, USENIX Security 2016. <https://github.com/dropbox/zxcvbn>
- Microsoft Edge team, *Using Markov models for password complexity estimation in Microsoft Edge*, 2026. <https://microsoftedge.github.io/edgevr/posts/Using-Markov-model-for-password-complexity-estimation-in-microsoft-edge/>
- C. Castelluccia, M. Dürmuth, D. Perito, *Adaptive Password-Strength Meters from Markov Models*, NDSS 2012.
- J. Ma, W. Yang, M. Luo, N. Li, *A Study of Probabilistic Password Models*, IEEE S&P 2014.
- M. Dell'Amico, M. Filippone, *Monte Carlo Strength Evaluation: Fast and Reliable Password Checking*, ACM CCS 2015.
- I. H. Witten, T. C. Bell, *The Zero-Frequency Problem*, IEEE Transactions on Information Theory, 1991.
- D. Wang et al., *Zipf's Law in Passwords*, IEEE TIFS 2017.
- Have I Been Pwned API v3, Pwned Passwords. <https://haveibeenpwned.com/API/v3#PwnedPasswords>

## 📜 License

Passium is released under the [GNU General Public License v3.0](LICENSE). You are free to use, study, modify and
redistribute it, and any derivative work must carry the same license. The embedded zxcvbn and SecLists data remain
under their MIT licenses; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

<p align="center">
  <img
    width="100%"
    alt=""
    src="https://capsule-render.vercel.app/api?type=waving&section=footer&height=140&color=0:c084fc,50:6d28d9,100:312e81&animation=twinkling"
  />
</p>
