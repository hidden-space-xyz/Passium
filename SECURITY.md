# Security policy

## Reporting a vulnerability

Report suspected vulnerabilities privately to the maintainers through the repository's private vulnerability
reporting channel. Do not open public issues for security problems and do not include real user passwords in
reports. Please describe the affected version, the impact and a minimal reproduction.

## Scope

Passium estimates password strength and enforces password acceptance rules. It does not hash, store or transmit
passwords other than the k-anonymity breach lookup. Applications remain responsible for:

- transporting passwords over authenticated, encrypted channels;
- storing them with a salted, memory-hard password hashing function and a high cost factor;
- rate limiting and throttling authentication attempts (NIST SP 800-63B-4 section 3.2.2);
- never logging passwords, request bodies that contain them, or `MatchDetailLevel.Full` results;
- clearing their own password buffers after use.

## Hardening checklist for integrators

1. Create one `PasswordStrengthEvaluator` at startup and reuse it; construction verifies the embedded data integrity
   and fails if it has been altered.
2. Pass passwords as `ReadOnlySpan<char>` or `ReadOnlyMemory<char>` backed by an array you zero afterwards, rather
   than `string`.
3. Keep `MatchDetails` at `None` in production.
4. Provide context words (user name, e-mail, real name, organisation and service names) on every evaluation.
5. Add `RankedWordList`s for the languages and organisation-specific vocabulary of your users.
6. Use `ValidateAsync` with a breach checker, keep `AllowBreachCheckFailure = false`, and check only when the
   password is submitted. In isolated networks implement `IBreachedPasswordChecker` over a local corpus mirror.
7. Apply the same Unicode normalization (`PassiumOptions.Normalization`, NFC by default) before hashing the password
   for storage, so that evaluation and verification see the same string.
8. Treat strength estimates as one control among several: enforce MFA where required by your assurance level.

## Design assurances

- No network access unless a breach checker is configured; no telemetry; no logging.
- No password text in exception messages, `ToString()` output or default results; guess estimates are omitted from
  `ToString()` and per-pattern estimates are only exposed with `MatchDetailLevel.Full`.
- No trace context or baggage forwarded to the breach service.
- Embedded data verified with SHA-256 against digests compiled into the assembly (constant-time comparison).
- Bounded CPU and memory per evaluation (`MaxInputLength`, `MaxAnalyzedLength`, no regular expressions on input).
- Fail-closed defaults for breach checks.
- Built with the recommended .NET code analyzers and every security analyzer (`AnalysisLevel=10-recommended`,
  `AnalysisLevelSecurity=10-all`), warnings as errors, nullable reference types and no unsafe code.
- Scanned by CodeQL with the extended security and quality queries on every push to `develop` and `master`.
- Released packages carry a signed SLSA build provenance attestation (`gh attestation verify`).
