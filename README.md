<p>
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/hidden-space-xyz/hidden-space-xyz/main/assets/dark/hero-passium.svg" />
    <img src="https://raw.githubusercontent.com/hidden-space-xyz/hidden-space-xyz/main/assets/light/hero-passium.svg" width="100%" alt="Passium. Measure, check and generate passwords." />
  </picture>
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

<p align="center">
  <a href="https://sonarcloud.io/summary/overall?id=hidden-space-xyz_Passium">
    <img alt="Security" src="https://img.shields.io/badge/dynamic/xml?url=https%3A%2F%2Fsonarcloud.io%2Fapi%2Fproject_badges%2Fmeasure%3Fproject%3Dhidden-space-xyz_Passium%26metric%3Dsecurity_rating&query=%2F%2F%2A%5Blocal-name%28%29%3D%27text%27%5D%5Blast%28%29%5D&label=Security&style=for-the-badge&logo=sonarqubecloud&logoColor=white&color=126ED3" />
  </a>
  <a href="https://sonarcloud.io/summary/overall?id=hidden-space-xyz_Passium">
    <img alt="Reliability" src="https://img.shields.io/badge/dynamic/xml?url=https%3A%2F%2Fsonarcloud.io%2Fapi%2Fproject_badges%2Fmeasure%3Fproject%3Dhidden-space-xyz_Passium%26metric%3Dreliability_rating&query=%2F%2F%2A%5Blocal-name%28%29%3D%27text%27%5D%5Blast%28%29%5D&label=Reliability&style=for-the-badge&logo=sonarqubecloud&logoColor=white&color=126ED3" />
  </a>
  <a href="https://sonarcloud.io/summary/overall?id=hidden-space-xyz_Passium">
    <img alt="Maintainability" src="https://img.shields.io/badge/dynamic/xml?url=https%3A%2F%2Fsonarcloud.io%2Fapi%2Fproject_badges%2Fmeasure%3Fproject%3Dhidden-space-xyz_Passium%26metric%3Dsqale_rating&query=%2F%2F%2A%5Blocal-name%28%29%3D%27text%27%5D%5Blast%28%29%5D&label=Maintainability&style=for-the-badge&logo=sonarqubecloud&logoColor=white&color=126ED3" />
  </a>
</p>

# 🔑 Passium

**Passium measures password strength, checks passwords against Have I Been Pwned and generates secure passwords,
with three methods built for critical .NET 10 systems.**

## 📋 What Passium Does For You

- **📏 Measure Strength** — A 5-level grade and the estimated entropy in bits, from zxcvbn
- **🔍 Catch Breached Passwords** — A Have I Been Pwned check that sends only 5 hexadecimal characters of the hash
- **🎲 Generate Passwords** — Random passwords from the operating system's cryptographically secure generator
- **🔒 Keep Secrets Secret** — Passwords never appear in results, exceptions or `ToString()`, and every copy is zeroed

## ⭐ Features

- **🧮 zxcvbn-ts 4.3.0 Port** — Clean-room C# port that reproduces the reference implementation's guess counts, scores and patterns (51,030 test vectors)
- **🌍 23 Languages** — The dictionaries of every zxcvbn-ts language package: 1.3 million common words, names and word sequences, so `desarrollador` or `Entwickler` are as weak as `developer`
- **🧑 Context Aware** — Pass the user's name, username, email address or the name of your service, and passwords built from them rate as weak
- **🌐 Unicode Aware** — NFC normalization, an NFKC check against full-width look-alikes, Latin diacritic folding (`contraseña` is also measured as `contrasena`) and QWERTY transliteration of Cyrillic and Greek keyboard walks
- **🚫 Fail Closed** — Any Have I Been Pwned failure is `Unavailable`, never `NotBreached`, and default results read as the weakest outcome
- **🧹 Zeroed Memory** — Internal copies and generated passwords live in pinned buffers that are wiped after use
- **🛡️ Verified Embedded Data** — The dictionaries are checked against a SHA-256 digest compiled into the assembly
- **⏱️ Bounded Work** — Every method accepts at most 256 characters, and no regular expressions run on untrusted input
- **📦 Zero Dependencies** — No NuGet packages; trimmable, AOT-compatible and thread-safe
- **👁️ Zero Data Collection** — No telemetry, no logging and no network access except the breach check you call
- **💯 Completely Free** — Open-source and free to use, forever

[docs/how-it-works.md](docs/how-it-works.md) explains how the strength is computed, the parity with zxcvbn, the
breach check, the generator, the standards mapping and the benchmark figures.

## 🚀 Usage

The whole API is the static class `PasswordToolkit`:

| Method                                  | Takes                                                         | Returns                                                                                        |
| --------------------------------------- | ------------------------------------------------------------- | ---------------------------------------------------------------------------------------------- |
| `MeasureStrength(password, userInputs)` | The password and, optionally, up to 16 context-specific words | `PasswordStrengthResult`: `Strength` (`VeryWeak` to `VeryStrong`) and `EntropyBits`            |
| `CheckBreachAsync(password)`            | The password                                                  | `BreachStatus.Breached`, `NotBreached` or `Unavailable` (the service did not answer correctly) |
| `Generate(length, characterSets)`       | 8 to 256 characters and `CharacterSets` flags (default `All`) | A `SecurePassword`, zeroed when disposed                                                       |

```csharp
using Passium;

PasswordStrengthResult strength = PasswordToolkit.MeasureStrength(password, userName, email, "Contoso");
if (strength.Strength < PasswordStrength.VeryStrong)
{
    // Ask for a stronger password.
}

BreachStatus breach = await PasswordToolkit.CheckBreachAsync(password, cancellationToken);
if (breach != BreachStatus.NotBreached)
{
    // Breached: reject it. Unavailable: fail closed and ask the user to try again later.
}

using SecurePassword generated = PasswordToolkit.Generate(20, CharacterSets.All);
ReadOnlySpan<char> characters = generated.AsSpan();
```

Passwords are taken as `ReadOnlySpan<char>`, so a `string`, a `char[]` you clear after use or
`SecurePassword.AsSpan()` can be passed without another copy. Passwords longer than `PasswordToolkit.MaxLength`
(256 UTF-16 code units) or with unpaired surrogates throw `ArgumentException`. User inputs are the context-specific
words an attacker would try first: the user's name, username and email address, the name of the service. They are
compared without regard to case and through the same Unicode and keyboard forms as the password; at most
`PasswordToolkit.MaxUserInputs` (16) of them, each at most `MaxLength` characters, are accepted.

| `PasswordStrength` | Estimated guesses | Entropy     | Protects against                      |
| ------------------ | ----------------- | ----------- | ------------------------------------- |
| `VeryWeak`         | < 10^3            | < 10 bits   | Nothing                               |
| `Weak`             | < 10^6            | < 20 bits   | Throttled online attacks              |
| `Fair`             | < 10^8            | < 26.6 bits | Unthrottled online attacks            |
| `Strong`           | < 10^10           | < 33.2 bits | Offline slow-hash attacks, moderately |
| `VeryStrong`       | ≥ 10^10           | ≥ 33.2 bits | Offline slow-hash attacks, strongly   |

`EntropyBits` is the base-2 logarithm of the number of guesses zxcvbn expects an attacker to need.

> [!NOTE]
> `SecurePassword` plays the role of `SecureString`, which Microsoft no longer recommends for new .NET code: its
> characters live in a pinned array that is overwritten with zeros on `Dispose` (or finalization), and they can be
> read as a span without creating a `string` that cannot be erased.

## ⬇️ Download

Packages are published to the GitHub Packages NuGet feed, not to nuget.org. GitHub Packages asks for credentials
even for public packages: a [personal access token (classic)](https://github.com/settings/tokens) with the
`read:packages` scope, or `GITHUB_TOKEN` in GitHub Actions. Map Passium to the feed in your `nuget.config`:

```xml
<configuration>
  <packageSources>
    <add key="github" value="https://nuget.pkg.github.com/hidden-space-xyz/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
    <packageSource key="github">
      <package pattern="Passium" />
    </packageSource>
  </packageSourceMapping>
</configuration>
```

Keep the token out of the repository: store it in your user-level NuGet configuration, or set the
`NuGetPackageSourceCredentials_github` environment variable to `Username=<user>;Password=<token>`. Then:

```bash
dotnet add package Passium --version <version>
```

The [releases](https://github.com/hidden-space-xyz/Passium/releases/latest) also attach the package and its debug
symbols (`Passium.<version>.nupkg` and `Passium.<version>.snupkg`), each with a signed build provenance attestation:
`gh attestation verify <asset> --repo hidden-space-xyz/Passium`.

## 🔒 Security

### How passwords are protected

| Layer                       | What Passium does                                                                                                                                                                           |
| --------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **No secrets in results**   | Results, exceptions and `ToString()` never contain the password; `PasswordStrengthResult.ToString()` shows the grade only                                                                   |
| **Memory hygiene**          | Internal copies of the password and the user inputs (normalized forms, UTF-8 bytes, SHA-1 digests, random bytes) live in pinned arrays zeroed with `CryptographicOperations.ZeroMemory`     |
| **Generated passwords**     | `RandomNumberGenerator` (the operating system CSPRNG), rejection sampling without modulo bias, delivered in a `SecurePassword` that is zeroed on `Dispose` or finalization                  |
| **Embedded data integrity** | The dictionaries are checked in constant time against a SHA-256 digest compiled into the assembly; a mismatch throws `InvalidDataException`                                                 |
| **Bounded work**            | Inputs above 256 UTF-16 code units and more than 16 user inputs are rejected, forms that NFKC or diacritic folding expand are cut at 256, and no regular expressions run on untrusted input |
| **Fail closed**             | Any breach check failure is `BreachStatus.Unavailable`, which is also the default value; a default `PasswordStrengthResult` is `VeryWeak` with 0 bits                                       |
| **Breach check transport**  | Padded k-anonymity requests over HTTPS with TLS 1.2/1.3 and revocation checks, without redirects, cookies or trace headers, limited to 1 MiB and 5 seconds                                  |

Even the entropy estimate is password-derived, so do not log results. Pass passwords as a `ReadOnlySpan<char>` over
an array you clear yourself or a `SecurePassword`; a `string` cannot be erased. The limits and choices follow NIST
SP 800-63B-4 and OWASP ASVS 5.0, mapped requirement by requirement in
[docs/how-it-works.md](docs/how-it-works.md#standards-mapping). [SECURITY.md](SECURITY.md) has the hardening
checklist for integrators and explains how to report a vulnerability.

### Before you start

> [!WARNING]
> Strength estimates model attackers; they are not proofs. A random-looking password that has already leaked can
> only be caught by the breach check.

- 🧹 Managed memory cannot be guaranteed to be erased: your own buffers and strings and copies made by the runtime are outside Passium's control
- ⏱️ Measurement time depends on the password content. Do not expose it to untrusted parties at a granularity that matters to you
- 📦 The first measurement loads and verifies the dictionaries (about 0.25 s and 32 MiB kept in memory); call `MeasureStrength` once at startup to keep that out of the first request
- 🔍 The breach service learns 20 bits of the SHA-1 hash. Check once on submission, never on every keystroke
- 🌐 `CheckBreachAsync` needs outbound HTTPS to `api.pwnedpasswords.com`; behind a proxy it uses the system proxy settings, and in isolated networks it always returns `Unavailable`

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
locale. `dotnet run -c Release --project benchmarks/Passium.Benchmarks` runs the benchmarks, and
`pwsh tools/build-data.ps1` regenerates the embedded data byte for byte from the sources pinned in
[data/SOURCES.md](data/SOURCES.md).

## 📁 Repository

```text
Passium/
├── src/Passium/                    Library: PasswordToolkit, its parameter and result types and Internal
├── src/Passium/Data/               Embedded zxcvbn dictionaries, verified by SHA-256
├── tests/Passium.Tests/            xUnit suite: strength, breach check, generator, internals and zxcvbn parity
├── benchmarks/Passium.Benchmarks/  BenchmarkDotNet measurements
├── tools/                          Data builder, zxcvbn parity scripts and the reproducible data pipeline
├── data/                           Pinned inputs and the hashes of every generated artifact
├── docs/                           How Passium works
├── scripts/                        Coverage gate
└── .github/workflows/              CI, CodeQL and release pipelines
```

See [AGENTS.md](AGENTS.md) for the full layout and coding conventions.

## 💡 How to Contribute

Contributions are welcome from everyone, regardless of technical background. Community suggestions are what
guide where this project goes next.

### For non-developers

- **🐛 Report Bugs** — Found a password that is rated wrongly? Open an issue with the .NET version and Passium version, never with a real password
- **💡 Suggest Features** — Ideas for new features or improvements are welcome as issues
- **📝 Documentation** — Improve or clarify the documentation
- **📣 Spread the Word** — Share the project, blog about it or tell your friends

### For developers

1. Fork the repository.
2. Create a feature branch from `develop`.
3. Implement your changes, with XML documentation and tests.
4. Open a pull request against `develop`; `master` only receives release merges.

Commit messages follow [Conventional Commits](https://www.conventionalcommits.org/). Every merge or commit
that reaches `master` publishes a release, whose version derives from every commit since the latest stable
tag: a breaking `!` bumps the major version, `feat:` bumps minor, and any other commit bumps patch.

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

Security and estimator accuracy improvements are especially welcome. Changes to the estimator need a recognised
source (NIST, OWASP, peer-reviewed work or official API documentation).

### For maintainers

Every merge or commit that reaches `master` runs build, tests, the 95% library coverage gate and
formatting before packing the NuGet package and its symbols with signed build provenance, publishing the package to
GitHub Packages and attaching both files to a GitHub Release. The workflow calculates
the tag from the latest stable tag and stamps that exact version into the package, so no source version needs to
be edited. CodeQL scans `develop` and `master` independently and does not block releases, and Dependabot opens one
grouped `bump:` pull request against `develop` every Saturday.
[`.github/workflows/README.md`](.github/workflows/README.md) documents the pipeline in full.

## 📚 References

- NIST SP 800-63B-4, *Digital Identity Guidelines: Authentication and Authenticator Management*, 2025. <https://pages.nist.gov/800-63-4/sp800-63b.html>
- OWASP Application Security Verification Standard 5.0, V6 Authentication. <https://github.com/OWASP/ASVS/tree/master/5.0/en>
- D. L. Wheeler, *zxcvbn: Low-Budget Password Strength Estimation*, USENIX Security 2016. <https://github.com/dropbox/zxcvbn>
- zxcvbn-ts, *zxcvbn for TypeScript and its language packages*, version 4.3.0. <https://github.com/zxcvbn-ts/zxcvbn>
- Unicode CLDR 49, *Latin-ASCII transform*. <https://github.com/unicode-org/cldr/blob/release-49/common/transforms/Latin-ASCII.xml>
- Have I Been Pwned API v3, Pwned Passwords. <https://haveibeenpwned.com/API/v3#PwnedPasswords>

## 📜 License

Passium is released under the [GNU General Public License v3.0](LICENSE). You are free to use, study, modify and
redistribute it, and any derivative work must carry the same license. The embedded zxcvbn-ts data remains under its
own licenses and attributions; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

<p>
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/hidden-space-xyz/hidden-space-xyz/main/assets/dark/tide-passium.svg" />
    <img src="https://raw.githubusercontent.com/hidden-space-xyz/hidden-space-xyz/main/assets/light/tide-passium.svg" width="100%" alt="" />
  </picture>
</p>
