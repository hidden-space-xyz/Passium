namespace Passium;

/// <summary>Result of <see cref="PasswordToolkit.CheckBreachAsync(ReadOnlySpan{char}, CancellationToken)"/>.</summary>
public enum BreachStatus
{
    /// <summary>
    /// Have I Been Pwned did not answer correctly (network or TLS error, timeout, unexpected status code, oversized or
    /// malformed response), so the password's status is unknown. Treat it as a failure, never as
    /// <see cref="NotBreached"/>. This is the default value.
    /// </summary>
    Unavailable = 0,

    /// <summary>The password does not appear in the Pwned Passwords corpus.</summary>
    NotBreached = 1,

    /// <summary>The password appears in the Pwned Passwords corpus and must not be used.</summary>
    Breached = 2,
}
