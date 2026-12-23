# Security Policy

## Reporting a vulnerability

Report security issues privately through **Security → Advisories → Report a vulnerability** in the GitHub
repository. Do not open a public issue. Include the affected version or commit, impact, reproduction steps
and any suggested mitigation, but never a real password. Fixes are published in a new release, so only the
[latest one](https://github.com/hidden-space-xyz/Passium/releases/latest) is supported.

## Security model

### Scope

Passium measures password strength, checks passwords against the Have I Been Pwned breach corpus and generates
random passwords. It does not hash, store or transmit passwords other than the k-anonymity breach lookup.
Applications remain responsible for:

- transporting passwords over authenticated, encrypted channels;
- enforcing a minimum length (NIST SP 800-63B-4 section 3.1.1.2);
- storing passwords with a salted, memory-hard password hashing function and a high cost factor;
- rate limiting and throttling authentication attempts (NIST SP 800-63B-4 section 3.2.2);
- never logging passwords, request bodies that contain them, or strength results;
- clearing their own password buffers and disposing `SecurePassword` instances after use.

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
[docs/how-it-works.md](docs/how-it-works.md#standards-mapping).

### Limits

- Strength estimates model attackers; they are not proofs. A random-looking password that has already leaked can
  only be caught by the breach check
- Managed memory cannot be guaranteed to be erased: your own buffers and strings and copies made by the runtime are outside Passium's control
- Measurement time depends on the password content. Do not expose it to untrusted parties at a granularity that matters to you
- The first measurement loads and verifies the dictionaries (about 0.25 s and 32 MiB kept in memory); call `MeasureStrength` once at startup to keep that out of the first request
- The breach service learns 20 bits of the SHA-1 hash. Check once on submission, never on every keystroke
- `CheckBreachAsync` needs outbound HTTPS to `api.pwnedpasswords.com`; behind a proxy it uses the system proxy settings, and in isolated networks it always returns `Unavailable`

### Hardening checklist for integrators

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

### Design assurances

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

### Release integrity

Every package carries a signed SLSA build provenance attestation, which proves that this repository's release
workflow built it. The [releases](https://github.com/hidden-space-xyz/Passium/releases/latest) attach the package
and its debug symbols (`Passium.<version>.nupkg` and `Passium.<version>.snupkg`). Check them with the
[GitHub CLI](https://cli.github.com/):

```bash
gh attestation verify <asset> --repo hidden-space-xyz/Passium
```
