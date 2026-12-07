namespace Passium.Breach;

/// <summary>
/// Checks whether a password appears in a corpus of compromised passwords, for example the Have I Been Pwned
/// Pwned Passwords service or a local mirror of it.
/// </summary>
/// <remarks>
/// Implementations must be thread-safe, must not retain, log or copy the password beyond the call, and should
/// report failures through <see cref="BreachCheckResult.Unavailable(BreachCheckFailure, int?)"/> rather than exceptions.
/// Only cancellation requested through the supplied token may be surfaced as an <see cref="OperationCanceledException"/>.
/// </remarks>
public interface IBreachedPasswordChecker
{
    /// <summary>Checks a password, already normalized by the caller.</summary>
    /// <param name="password">The password. The memory is cleared by the caller after the returned task completes.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The lookup result.</returns>
    ValueTask<BreachCheckResult> CheckAsync(ReadOnlyMemory<char> password, CancellationToken cancellationToken = default);
}
