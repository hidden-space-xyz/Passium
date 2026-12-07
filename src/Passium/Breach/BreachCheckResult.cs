namespace Passium.Breach;

/// <summary>Outcome of a breach corpus lookup.</summary>
public enum BreachCheckStatus
{
    /// <summary>No breach check was performed.</summary>
    NotChecked = 0,

    /// <summary>The password was not found in the breach corpus.</summary>
    NotFound = 1,

    /// <summary>The password was found in the breach corpus.</summary>
    Found = 2,

    /// <summary>The check could not be completed; the password's status is unknown.</summary>
    Unavailable = 3,
}

/// <summary>Reason why a breach check could not be completed.</summary>
public enum BreachCheckFailure
{
    /// <summary>The check completed.</summary>
    None = 0,

    /// <summary>The service did not answer in time.</summary>
    Timeout = 1,

    /// <summary>A network or TLS error occurred.</summary>
    Network = 2,

    /// <summary>The service answered with an unexpected HTTP status code.</summary>
    UnexpectedStatus = 3,

    /// <summary>The response exceeded the configured size limit.</summary>
    ResponseTooLarge = 4,

    /// <summary>The response did not follow the expected format.</summary>
    MalformedResponse = 5,

    /// <summary>The checker failed for another reason.</summary>
    Other = 6,
}

/// <summary>Result of a breach corpus lookup. It never contains password-derived data.</summary>
public sealed class BreachCheckResult
{
    private BreachCheckResult(BreachCheckStatus status, long prevalence, BreachCheckFailure failure, int? httpStatusCode)
    {
        Status = status;
        Prevalence = prevalence;
        Failure = failure;
        HttpStatusCode = httpStatusCode;
    }

    /// <summary>Gets a result for a check that was not performed.</summary>
    public static BreachCheckResult NotChecked { get; } = new(BreachCheckStatus.NotChecked, 0, BreachCheckFailure.None, null);

    /// <summary>Gets a result for a password absent from the corpus.</summary>
    public static BreachCheckResult NotFound { get; } = new(BreachCheckStatus.NotFound, 0, BreachCheckFailure.None, null);

    /// <summary>Gets the lookup status.</summary>
    public BreachCheckStatus Status { get; }

    /// <summary>Gets how many times the password appears in the corpus, when <see cref="Status"/> is <see cref="BreachCheckStatus.Found"/>.</summary>
    public long Prevalence { get; }

    /// <summary>Gets why the check failed, when <see cref="Status"/> is <see cref="BreachCheckStatus.Unavailable"/>.</summary>
    public BreachCheckFailure Failure { get; }

    /// <summary>Gets the HTTP status code for <see cref="BreachCheckFailure.UnexpectedStatus"/>.</summary>
    public int? HttpStatusCode { get; }

    /// <summary>Creates a result for a password found in the corpus.</summary>
    /// <param name="prevalence">How many times the password appears; must be positive.</param>
    /// <returns>The result.</returns>
    public static BreachCheckResult Found(long prevalence)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(prevalence);
        return new BreachCheckResult(BreachCheckStatus.Found, prevalence, BreachCheckFailure.None, null);
    }

    /// <summary>Creates a result for a check that could not be completed.</summary>
    /// <param name="failure">The failure reason.</param>
    /// <param name="httpStatusCode">The HTTP status code, if relevant.</param>
    /// <returns>The result.</returns>
    public static BreachCheckResult Unavailable(BreachCheckFailure failure, int? httpStatusCode = null)
    {
        if (failure == BreachCheckFailure.None || !Enum.IsDefined(failure))
        {
            throw new ArgumentOutOfRangeException(nameof(failure));
        }

        return new BreachCheckResult(BreachCheckStatus.Unavailable, 0, failure, httpStatusCode);
    }

    /// <inheritdoc />
    public override string ToString() => Status switch
    {
        BreachCheckStatus.Found => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Found ({Prevalence})"),
        BreachCheckStatus.Unavailable => $"Unavailable ({Failure})",
        _ => Status.ToString(),
    };
}
