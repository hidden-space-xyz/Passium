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

[docs/how-it-works.md](docs/how-it-works.md) explains how the score is computed, the parity with zxcvbn, the
Markov model, the standards mapping, every option and the benchmark figures.

## 🚀 Usage

```csharp
using Passium;
using Passium.Policy;

var evaluator = new PasswordStrengthEvaluator();

PasswordStrengthResult result = evaluator.Evaluate(password, contextWords: [userName, email, "Contoso Bank"]);
if (result.Score < PasswordScore.VeryStrong)
{
    Console.WriteLine(result.Feedback.GetWarningText());
}

PasswordValidationResult validation = evaluator.Validate(password, PasswordPolicy.Default, [userName, email]);
foreach (PasswordPolicyViolation violation in validation.Violations)
{
    Console.WriteLine(violation);
}
```

To catch breached passwords, give the evaluator a `PwnedPasswordsClient` from `Passium.Breach` and call
`ValidateAsync`; only 5 hexadecimal characters of the SHA-1 hash leave the process:

```csharp
using var pwned = new PwnedPasswordsClient();
var evaluator = new PasswordStrengthEvaluator(new PassiumOptions(), pwned);

PasswordValidationResult validation = await evaluator.ValidateAsync(
    password.AsMemory(), PasswordPolicy.Default, [userName, email], cancellationToken);
```

> [!NOTE]
> Register a single evaluator for the lifetime of the application, for example `services.AddSingleton(evaluator)`.
> When using `IHttpClientFactory`, pass its `HttpClient` to `new PwnedPasswordsClient(httpClient)`; its TLS, proxy,
> redirect and request logging configuration is then your responsibility, and logged URIs contain the hash prefix.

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

## 🔒 Security

### How passwords are protected

| Layer                       | What Passium does                                                                                                                                                       |
| --------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **No secrets in results**   | Results, exceptions and `ToString()` never contain the password. Pattern details are hidden by default; `MatchDetailLevel.Full` exposes fragments and is sensitive      |
| **Memory hygiene**          | Internal copies of the password (normalized forms, UTF-8 bytes, SHA-1 digest) live in pinned arrays that are zeroed with `CryptographicOperations.ZeroMemory` after use |
| **Embedded data integrity** | Dictionaries and the Markov model are checked in constant time against SHA-256 digests compiled into the assembly; a mismatch throws `InvalidDataException`             |
| **Bounded work**            | Inputs above 4,096 UTF-16 code units are rejected, the pattern search analyses at most 128, and no regular expressions run on untrusted input                           |
| **Fail closed**             | An unknown breach status is a policy violation unless `AllowBreachCheckFailure` is set; synchronous `Validate` with a breach checker reports `BreachCheckNotPerformed`  |
| **Breach check transport**  | Padded k-anonymity requests over HTTPS with TLS 1.2/1.3 and revocation checks, without redirects, cookies or trace headers, limited to 1 MiB and 5 seconds              |

Even the guess estimate is password-derived, so do not log results. Pass passwords as `ReadOnlySpan<char>` or
`ReadOnlyMemory<char>` backed by arrays you clear yourself; a `string` cannot be erased. The default policy follows
NIST SP 800-63B-4 and OWASP ASVS 5.0, mapped requirement by requirement in
[docs/how-it-works.md](docs/how-it-works.md#standards-mapping). [SECURITY.md](SECURITY.md) has the hardening
checklist for integrators and explains how to report a vulnerability.

### Before you start

> [!WARNING]
> Strength estimates model attackers; they are not proofs. A random-looking password that has already leaked can
> only be caught by a breach corpus.

- 🧹 Managed memory cannot be guaranteed to be erased: your own buffers and strings and copies made by the runtime are outside Passium's control
- ⏱️ Evaluation time depends on the password content. Do not expose it to untrusted parties at a granularity that matters to you
- 🔍 The breach service learns 20 bits of the SHA-1 hash. Check once on submission, never on every keystroke, or implement `IBreachedPasswordChecker` over a local copy of the corpus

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
├── src/Passium/                    Library: evaluator, options and results, Breach, Feedback, Policy and Internal
├── src/Passium/Data/               Embedded zxcvbn dictionaries and Markov model, verified by SHA-256
├── tests/Passium.Tests/            xUnit suite: evaluator, policy, breach client, internals and zxcvbn parity
├── benchmarks/Passium.Benchmarks/  BenchmarkDotNet measurements
├── tools/                          Data builder, zxcvbn parity scripts and the reproducible data pipeline
├── data/                           Pinned inputs and the hashes of every generated artifact
├── docs/                           How Passium works and the Markov model build report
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
