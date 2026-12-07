# Security policy

## Reporting a vulnerability

Report suspected vulnerabilities privately to the maintainers through the repository's private vulnerability
reporting channel. Do not open public issues for security problems and do not include real user passwords in
reports. Please describe the affected version, the impact and a minimal reproduction.

## Scope

Passium measures password strength, checks passwords against the Have I Been Pwned breach corpus and generates
random passwords. It does not hash, store or transmit passwords other than the k-anonymity breach lookup.
Applications remain responsible for:

- transporting passwords over authenticated, encrypted channels;
- enforcing a minimum length (NIST SP 800-63B-4 section 3.1.1.2);
- storing passwords with a salted, memory-hard password hashing function and a high cost factor;
- rate limiting and throttling authentication attempts (NIST SP 800-63B-4 section 3.2.2);
- never logging passwords, request bodies that contain them, or strength results;
- clearing their own password buffers and disposing `SecurePassword` instances after use.

## Hardening checklist for integrators

1. Warm up `PasswordToolkit.MeasureStrength` once at startup; the first call verifies the embedded data integrity
   and throws `InvalidDataException` if it has been altered.
2. Pass passwords as a `ReadOnlySpan<char>` over an array you zero afterwards, or a `SecurePassword`, rather than a
   `string`.
3. Pass the context-specific words you know to `MeasureStrength` as user inputs: the user's name, username and email
   address and the name of your service.
4. Call `CheckBreachAsync` only when the password is submitted, and treat `BreachStatus.Unavailable` as a failure:
   accept only `NotBreached`.
5. Apply NFC normalization before hashing the password for storage, so that the checked and the stored strings match.
6. Generate passwords with at least 15 characters when they are the only factor, and dispose the `SecurePassword` as
   soon as the password has been delivered.
7. Treat strength estimates as one control among several: enforce MFA where required by your assurance level.

## Design assurances

- No network access except `CheckBreachAsync`; no telemetry; no logging.
- No password text in exception messages, results or `ToString()` output; `PasswordStrengthResult.ToString()` omits
  the entropy estimate and `SecurePassword.ToString()` returns the type name.
- No trace context or baggage forwarded to the breach service.
- Embedded data verified with SHA-256 against digests compiled into the assembly (constant-time comparison).
- Bounded CPU and memory per call (at most 256 UTF-16 code units per analysed form and 16 user inputs, no regular expressions on
  input).
- Fail-closed results: any breach check failure and the default `BreachStatus` are `Unavailable`; the default
  `PasswordStrengthResult` is `VeryWeak`.
- Generated passwords come from `RandomNumberGenerator` with unbiased rejection sampling and are zeroed on disposal.
- Built with the recommended .NET code analyzers and every security analyzer (`AnalysisLevel=10-recommended`,
  `AnalysisLevelSecurity=10-all`), warnings as errors, nullable reference types and no unsafe code.
- Scanned by CodeQL with the extended security and quality queries on every push to `develop` and `master` that
  changes the code or the build.
- Released packages carry a signed SLSA build provenance attestation (`gh attestation verify`).
