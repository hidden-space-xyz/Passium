# GitHub Actions workflow

Passium ships through a single gated flow that ends in a NuGet package published to GitHub Packages and attached
to a GitHub Release:

```text
push to master
  -> Release build, tests, >= 95% library coverage and formatting
  -> Conventional Commits version resolution
  -> NuGet package and symbol package with build provenance
  -> GitHub Packages, tag and GitHub Release
```

The entry point is [`ci.yml`](ci.yml). It is the only workflow that publishes and calls
[`release.yml`](release.yml) as a reusable workflow, so a release cannot run when validation fails.
The chain deliberately does not cancel an in-progress run, so a release cannot be interrupted halfway
through by a newer push. [`codeql.yml`](codeql.yml) runs on its own and does not gate publishing.

## Quality gate

The `quality` job uses .NET 10 and the Release configuration. It restores the solution and local
tools, builds with the repository analyzers and warnings-as-errors settings, runs all tests (including
the zxcvbn parity vectors) with Microsoft Testing Platform, creates a Cobertura report and verifies
whitespace formatting. NuGet packages are cached by the hash of `Directory.Packages.props`, the project
files and the local tool manifest.

Coverage of the `Passium` library assembly is required to stay at or above 95% for lines, branches and
methods, enforced by [`scripts/check-coverage.cs`](../../scripts/check-coverage.cs). The
performance tests and the data builder are not measured. The exact filter lives in
[`tests/Passium.UnitTests/CodeCoverage.config`](../../tests/Passium.UnitTests/CodeCoverage.config).

## CodeQL

Pushes to `develop` or `master` that change a project, the solution, the shared build files,
`global.json` or the workflow itself start CodeQL, which is independent of CI and does not gate
publishing. A newer push to the same branch cancels the scan in progress. Findings never fail the run;
review them in the repository's code scanning alerts or in the `codeql-sarif-csharp` workflow
artifact, retained for 7 days. Only a broken build, analysis or upload fails it.

C# analysis uses the extended security and quality query suites over a full .NET 10 build under
CodeQL tracing, so the analyzed program is the same solution that ships. Results located in `obj/` or
`bin/` (generated code) are dropped before upload.

## Versioning

[`release-version.mjs`](../scripts/release-version.mjs) finds the highest stable `vMAJOR.MINOR.PATCH`
tag and inspects every commit after it. The highest applicable Conventional Commit change wins:

| Commit           | Version change |
| ---------------- | -------------- |
| `type!:`         | major          |
| `feat:`          | minor          |
| any other commit | patch          |

Scopes such as `feat(policy):` are supported. Every push that brings at least one commit after that tag
publishes a release, even when none of its commits follows Conventional Commits. Only when there is
nothing new since the tag, as in a rerun of the released commit, does the release workflow stop after
its short version job and succeed without creating a tag. The previous tag must be an
ancestor of the commit being built, which prevents an old workflow rerun from moving `latest`
backwards.

## Package publication

For a new version, [`release.yml`](release.yml) packs `src/Passium/Passium.csproj` with the calculated
version stamped into the assembly and the package:

| Asset                      | Content       |
| -------------------------- | ------------- |
| `Passium.<version>.nupkg`  | Library       |
| `Passium.<version>.snupkg` | Debug symbols |

The pack job signs a SLSA build provenance attestation for both files, which anyone can check with
`gh attestation verify <asset> --repo hidden-space-xyz/Passium`.

The final job re-runs version resolution to protect against concurrent publication, pushes the
`.nupkg` to the GitHub Packages NuGet feed of the repository owner (skipping a version that already
exists), verifies that both files exist, and creates the tag and GitHub Release with generated notes.
The packages are not pushed to nuget.org. Only this final job receives `contents: write` and
`packages: write`; the pack job gets `id-token: write` and `attestations: write` to sign provenance,
and validation is read-only.

## Dependency updates

Dependabot ([`dependabot.yml`](../dependabot.yml)) checks NuGet packages and GitHub Actions and opens
one grouped pull request against `develop` every Saturday at 00:00 (Europe/Madrid). Its commits use
the `bump` prefix, which publishes a patch release once it reaches `master`.

## Cutting a release

1. Merge normal work into `develop` using Conventional Commits.
2. Merge `develop` into `master`.
3. The workflow validates the exact `master` commit and publishes a new version for every merge or
   commit that reaches `master`.

There is no version file to raise. `Directory.Build.props` uses `0.0.0-local` for developer builds;
the release job supplies the calculated stable version to `dotnet pack`.
