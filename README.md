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

Rules such as "one uppercase letter and one symbol" let `P@ssw0rd2024!` through. Passium estimates how many
guesses an attacker would really need, tells you whether the password has already leaked and, when it is not good
enough, generates one that nobody can predict.

## Features

- **Measure strength** — A 5-level grade and the entropy in bits, from a zxcvbn port that matches the reference implementation on 51,030 test vectors
- **Catch breached passwords** — A Have I Been Pwned check that sends only 5 hexadecimal characters of the hash
- **Generate passwords** — Random passwords from the operating system's cryptographically secure generator
- **23 languages** — 1.3 million common words, names and word sequences, so `desarrollador` or `Entwickler` are as weak as `developer`
- **Context aware** — Pass the user's name, email address or the name of your service, and passwords built from them rate as weak
- **Zero dependencies** — No NuGet packages; trimmable, AOT-compatible and thread-safe
- **Free and open source** — Forever

[docs/how-it-works.md](docs/how-it-works.md) explains how the strength is computed, the parity with zxcvbn, the
breach check, the generator, the standards mapping and the benchmark figures.

## Getting started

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

## Usage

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

> [!WARNING]
> Strength estimates model attackers; they are not proofs. A random-looking password that has already leaked can
> only be caught by the breach check.

## Security

- **No secrets in results** — Passwords never appear in results, exceptions or `ToString()`, and there is no telemetry or logging
- **Zeroed memory** — Internal copies and generated passwords live in pinned buffers that are wiped after use
- **Fail closed** — Any Have I Been Pwned failure is `Unavailable`, never `NotBreached`, and default results read as the weakest outcome
- **Bounded work** — Every method accepts at most 256 characters, and no regular expressions run on untrusted input

[SECURITY.md](SECURITY.md) explains every measure in detail and has a hardening checklist for integrators.

## Technology

| Area         | Built with                                                                                       |
| ------------ | ------------------------------------------------------------------------------------------------ |
| Library      | .NET 10, with no NuGet dependencies                                                              |
| Strength     | Clean-room C# port of zxcvbn-ts 4.3.0 with all its language packages                             |
| Breach check | Have I Been Pwned range API with k-anonymity and response padding                                |
| Cryptography | The operating system's secure random generator; dictionaries verified with SHA-256               |
| Standards    | NIST SP 800-63B-4 and OWASP ASVS 5.0                                                             |
| Quality      | At least 95% test coverage, benchmarks with BenchmarkDotNet, CodeQL and SonarQube Cloud analysis |
| Distribution | NuGet package on GitHub Packages, with signed build provenance                                   |

## Get involved

- **Improve it** — Report bugs (never with a real password), suggest features or, to work on the code, start with [CONTRIBUTING.md](CONTRIBUTING.md)
- **Keep it safe** — Report vulnerabilities privately, as [SECURITY.md](SECURITY.md#reporting-a-vulnerability) describes

## License

Free software, released under the [GNU General Public License v3.0](LICENSE). The embedded zxcvbn-ts data remains
under its own licenses and attributions; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

<p>
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/hidden-space-xyz/hidden-space-xyz/main/assets/dark/tide-passium.svg" />
    <img src="https://raw.githubusercontent.com/hidden-space-xyz/hidden-space-xyz/main/assets/light/tide-passium.svg" width="100%" alt="" />
  </picture>
</p>
