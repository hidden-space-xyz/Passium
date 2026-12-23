# Contributing

This guide covers the repository layout, local setup, commands, tests, pull requests and the
[architecture](#architecture); read the latter before changing the public API or the estimator. Coding
conventions live in [AGENTS.md](AGENTS.md), the release pipeline in
[.github/workflows/README.md](.github/workflows/README.md), and the design of each operation in
[docs/how-it-works.md](docs/how-it-works.md).

## Repository layout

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

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) or later
- [PowerShell 7](https://learn.microsoft.com/powershell/scripting/install/installing-powershell) and [Node.js](https://nodejs.org/), only to regenerate the embedded data

- The local .NET tools (ReportGenerator): `dotnet tool restore` installs the version pinned in
  `.config/dotnet-tools.json`

## Local setup

```bash
git clone https://github.com/hidden-space-xyz/Passium.git
cd Passium
dotnet build Passium.slnx
```

Local packages are versioned `0.0.0-local`. Release packages come only from the
[release workflow](.github/workflows/README.md#package-publication).

## Commands

| Command                                                                             | Purpose                                                       |
| ----------------------------------------------------------------------------------- | ------------------------------------------------------------- |
| `dotnet build Passium.slnx`                                                         | Build every project with the analyzers and warnings as errors |
| `dotnet test Passium.slnx`                                                          | Run the complete test suite                                   |
| `dotnet pack src/Passium/Passium.csproj --configuration Release --output artifacts` | Create a local package                                        |
| `dotnet format whitespace Passium.slnx`                                             | Format the code                                               |
| `pwsh tools/build-data.ps1`                                                         | Regenerate the embedded data                                  |

## Tests

`dotnet test Passium.slnx` runs the complete suite, including the zxcvbn parity vectors. It is designed to run
unattended on CI: no test depends on wall-clock timing, the network or a specific locale. Coverage of the
`Passium` assembly must reach 95% of lines, branches and methods; the [local gate](#local-gate) measures it.

### Performance tests

`dotnet run -c Release --project benchmarks/Passium.Benchmarks` runs the benchmarks whose figures
[docs/how-it-works.md](docs/how-it-works.md#performance) shows.

## Regenerating the embedded data

`pwsh tools/build-data.ps1` regenerates the embedded data byte for byte from the sources pinned in
[data/SOURCES.md](data/SOURCES.md), along with its digest and the parity vectors. When the data changes, update
`data/SOURCES.md`, the figures in `docs/how-it-works.md` and `README.md`, and `THIRD-PARTY-NOTICES.md` in the same
change.

## Pull requests

Branch from `develop` and open the pull request against it; `master` only receives release merges. CI runs only
on pushes to `master`, so pull requests and `develop` are checked locally (only CodeQL also scans pushes to
`develop`); see [.github/workflows/README.md](.github/workflows/README.md). Security and estimator accuracy
improvements are especially welcome.

Before opening a pull request:

1. Implement the change with XML documentation and tests. Changes to the estimator need a recognised source (NIST,
   OWASP, peer-reviewed work or official API documentation).
2. Run the [local gate](#local-gate).
3. Update the owning document when behavior, architecture or security changes.
4. Use [Conventional Commits](https://www.conventionalcommits.org/) (`feat:`, `fix:`, `chore:`, and so on); the
   commit types decide the [next release version](.github/workflows/README.md#versioning).

### Local gate

These are the local equivalents of the gate that runs on `master` before every release:

```bash
dotnet restore Passium.slnx
dotnet tool restore
dotnet build Passium.slnx --configuration Release --no-restore
dotnet test tests/Passium.Tests/Passium.Tests.csproj --configuration Release --no-build --no-restore --coverage --coverage-output-format cobertura --coverage-output coverage.cobertura.xml --coverage-settings tests/Passium.Tests/CodeCoverage.config --results-directory TestResults/coverage
dotnet reportgenerator "-reports:TestResults/coverage/*.cobertura.xml" -targetdir:TestResults/coverage/report "-reporttypes:JsonSummary;Html"
dotnet run --file scripts/check-coverage.cs -- TestResults/coverage/report/Summary.json 95
dotnet format whitespace Passium.slnx --verify-no-changes
```

## Architecture

The public API is deliberately small: the static class `PasswordToolkit`, with its three methods and limits, their
parameter and result types, and `SecurePassword`, all at the root of `src/Passium`. Everything under `Internal` is
implementation:

| Component              | Responsibility                                                                          |
| ---------------------- | --------------------------------------------------------------------------------------- |
| `StrengthAnalyzer`     | Measures every normalized form of the password and keeps the weakest result             |
| `UserInputForms`       | Puts the user inputs in each of those forms                                             |
| `Zxcvbn`               | The zxcvbn-ts port: word index, matchers and optimal-sequence search                    |
| `Text`                 | Normalization, Latin diacritic folding and keyboard-layout transliteration              |
| `Data`                 | The embedded resource container, its SHA-256 digests and the binary readers and writers |
| `PwnedPasswordsClient` | The Have I Been Pwned range client                                                      |
| `PasswordGenerator`    | Random generation with rejection sampling                                               |
| `SensitiveBuffer`      | Pinned memory that is zeroed after use                                                  |

`tools/Passium.DataBuilder` rebuilds the embedded dictionaries. It links the data-format sources from the library
instead of referencing it, so both always read and write the same format.
