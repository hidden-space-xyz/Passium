# Repository Guidelines

## Project Structure & Module Organization

`Passium.slnx` contains four .NET 10 projects. `src/Passium` is the shipped library and has no NuGet dependencies. Its whole public API lives at the project root in the `Passium` namespace: the static `PasswordToolkit` with its three methods (`MeasureStrength`, `CheckBreachAsync`, `Generate`) and limits, their parameter and result types (`PasswordStrength`, `PasswordStrengthResult`, `BreachStatus`, `CharacterSets`) and `SecurePassword`. Keep it that small. Everything under `Internal` is implementation: `StrengthAnalyzer` (the normalized forms measured and the weakest result kept), `UserInputForms` (the user inputs in each of those forms), `PwnedPasswordsClient` (the Have I Been Pwned range client), `PasswordGenerator` (CSPRNG rejection sampling), `SensitiveBuffer`, `Data` (the embedded resource container, its SHA-256 digests and the binary readers and writers), `Zxcvbn` (the zxcvbn-ts 4.3.0 port: the sorted word index, the per-call user inputs index, the matchers and the optimal-sequence search) and `Text` (normalization, Latin diacritic folding and keyboard-layout transliteration). The embedded resource is `src/Passium/Data/zxcvbn.bin`. `tools/Passium.DataBuilder` rebuilds it from the pinned sources and compiles its digest into `EmbeddedResourceDigests.cs`; it links the data-format sources from the library instead of referencing it, so both always read and write the same format. `tools/build-data.ps1` and `tools/fetch-sources.ps1` drive the pipeline, `tools/parity` holds the Node.js scripts that export the zxcvbn-ts language packages and run the reference `@zxcvbn-ts/core`, and `data/SOURCES.md` pins every input and output by SHA-256. `benchmarks/Passium.Benchmarks` measures strength measurement and generation with BenchmarkDotNet. Tests live in `tests/Passium.Tests`, with the zxcvbn parity vectors in `tests/Passium.Tests/Vectors`. Treat `bin`, `obj`, `artifacts`, `data/sources` and `data/generated` as generated output.

## Build, Test, and Development Commands

- `dotnet restore Passium.slnx` restores centrally versioned NuGet packages.
- `dotnet build Passium.slnx` compiles every project; analyzers, code style, nullable checks, and warnings-as-errors are enabled.
- `dotnet test Passium.slnx` runs the complete xUnit v3 suite, including the zxcvbn parity vectors.
- `dotnet test --project tests/Passium.Tests/Passium.Tests.csproj --filter-class Passium.Tests.StrengthTests` runs one test class.
- Set `PASSIUM_PARITY_VECTORS` to a larger vector file (`node tools/parity/generate-vectors.mjs data/sources/zxcvbn-ts/node_modules <out> <count> <seed>` after `pwsh tools/fetch-sources.ps1`) to run an extended parity check. The parity scripts only read and write inside the repository, so put `<out>` under `artifacts/`.
- `dotnet run -c Release --project benchmarks/Passium.Benchmarks` runs the benchmarks.
- `pwsh tools/build-data.ps1` downloads and verifies the pinned sources and regenerates the embedded resource, its digest and the parity vectors; it needs PowerShell 7 and Node.js.
- `dotnet format whitespace Passium.slnx --verify-no-changes` verifies formatting before review.

Use the .NET 10 SDK or newer. Packaging is handled by the release workflow, not normal builds.

## Coding Style & Naming Conventions

Follow standard C# formatting with four-space indentation, file-scoped namespaces that match the folder, nullable annotations, and implicit usings. Use PascalCase for types, methods, properties, and public members; camelCase for parameters and locals; `_camelCase` for private instance fields; prefix interfaces with `I`. Keep filenames aligned with their primary type and split large types into partial files named `Type.Part.cs` (`ZxcvbnEngine.Scoring.cs`). Add XML documentation to every public API. Keep new types `internal` unless integrators need them. Do not suppress analyzer findings without a narrow, documented reason.

The library must stay dependency-free, trimmable and AOT-compatible. Never put password text in exceptions, `ToString()` output or results, never log, and clear internal copies of password text with `SensitiveBuffer`. Unknown or failed checks must fail closed, and the default value of every result type must be the failing one. Every public method rejects passwords longer than `PasswordToolkit.MaxLength` (256), and `MeasureStrength` rejects more than `PasswordToolkit.MaxUserInputs` (16) user inputs or any longer than `MaxLength`; treat user inputs as personal data, like passwords. Every estimate or limit needs a recognised source (NIST SP 800-63B-4, OWASP ASVS 5.0, peer-reviewed work or official API documentation), cited in `docs/how-it-works.md`.

## Testing Guidelines

Use xUnit v3. Name test classes `TypeNameTests` or after the area they cover, document each class with an XML summary, make test methods `internal`, and name them after observable behavior. Tests must be deterministic, locale-independent, never touch the network (the breach client is tested through a fake `HttpMessageHandler`), and own and clean up temporary files. CI requires at least 95% line, branch, and method coverage of the `Passium` assembly, enforced by `scripts/check-coverage.cs` (see `tests/Passium.Tests/CodeCoverage.config` and the local gate in `CONTRIBUTING.md`); cover new behavior, failure paths, and security-sensitive edge cases. Measure through the internal `referenceYear` overloads of `PasswordToolkit.MeasureStrength`, never the clock. Any change to the zxcvbn port must keep every zxcvbn-ts parity vector passing; regenerate the vectors only with `tools/parity/generate-vectors.mjs` and review the diff. The vectors record the year they were generated, so regenerating them in another year changes them even when the sources do not.

## Commit & Pull Request Guidelines

Use Conventional Commits: `feat:`, `fix:`, `perf:`, `refactor:`, `chore:`, `ci:`, or `bump:` for dependency updates, the prefix Dependabot uses for its weekly grouped pull request against `develop`. Mark breaking changes with `!` in the subject; the release workflow reads only commit subjects, so a `BREAKING CHANGE:` footer alone does not bump the major version. Every merge or commit that reaches `master` publishes a release: breaking commits bump major, `feat:` minor, and any other commit patch. Branch from `develop` and open pull requests against `develop`; `master` is reserved for releases. PRs should explain intent and risk, link relevant issues, and list verification commands. Run build, tests, and the whitespace check before requesting review.

## Security & Configuration

Never commit real user passwords, downloaded corpora, or secrets. Ask before adding any NuGet package, and never add one to the library. Update shared package versions only in `Directory.Packages.props`. Data sources stay pinned to immutable versions and verified by SHA-256: when the embedded data changes, regenerate it with `tools/build-data.ps1` and update `data/SOURCES.md`, the figures in `docs/how-it-works.md` and `README.md`, and `THIRD-PARTY-NOTICES.md` in the same change.
