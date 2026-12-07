namespace Passium;

/// <summary>
/// Estimated time, in seconds, to guess the password under the four zxcvbn attack scenarios. These figures are
/// indicative only; modern offline attacks against fast hashes can be several orders of magnitude faster.
/// </summary>
public sealed class CrackTimeEstimates
{
    internal CrackTimeEstimates(double guesses)
    {
        OnlineThrottling100PerHourSeconds = guesses / (100.0 / 3600.0);
        OnlineNoThrottling10PerSecondSeconds = guesses / 10;
        OfflineSlowHashing1e4PerSecondSeconds = guesses / 1e4;
        OfflineFastHashing1e10PerSecondSeconds = guesses / 1e10;
    }

    /// <summary>Gets the time for a throttled online attack at 100 guesses per hour.</summary>
    public double OnlineThrottling100PerHourSeconds { get; }

    /// <summary>Gets the time for an unthrottled online attack at 10 guesses per second.</summary>
    public double OnlineNoThrottling10PerSecondSeconds { get; }

    /// <summary>Gets the time for an offline attack against a slow hash at 10^4 guesses per second.</summary>
    public double OfflineSlowHashing1e4PerSecondSeconds { get; }

    /// <summary>Gets the time for an offline attack against a fast hash at 10^10 guesses per second.</summary>
    public double OfflineFastHashing1e10PerSecondSeconds { get; }
}
