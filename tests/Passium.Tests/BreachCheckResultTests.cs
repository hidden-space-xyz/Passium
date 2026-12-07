using Passium.Breach;

namespace Passium.Tests;

/// <summary>
/// Unit tests for <see cref="BreachCheckResult"/>: factory validation, the fields each outcome carries and the
/// string form used in logs.
/// </summary>
public sealed class BreachCheckResultTests
{
    [Fact]
    internal void ResultsRenderOnlyTheirOutcome()
    {
        Assert.Equal("NotChecked", BreachCheckResult.NotChecked.ToString());
        Assert.Equal("NotFound", BreachCheckResult.NotFound.ToString());
        Assert.Equal("Found (1234567)", BreachCheckResult.Found(1_234_567).ToString());
        Assert.Equal("Unavailable (Timeout)", BreachCheckResult.Unavailable(BreachCheckFailure.Timeout).ToString());
        Assert.Equal("Unavailable (UnexpectedStatus)", BreachCheckResult.Unavailable(BreachCheckFailure.UnexpectedStatus, 503).ToString());
    }

    [Fact]
    internal void FactoriesPopulateOnlyTheRelevantFields()
    {
        BreachCheckResult found = BreachCheckResult.Found(5);
        Assert.Equal(BreachCheckStatus.Found, found.Status);
        Assert.Equal(5, found.Prevalence);
        Assert.Equal(BreachCheckFailure.None, found.Failure);
        Assert.Null(found.HttpStatusCode);

        BreachCheckResult status = BreachCheckResult.Unavailable(BreachCheckFailure.UnexpectedStatus, 429);
        Assert.Equal(BreachCheckStatus.Unavailable, status.Status);
        Assert.Equal(0, status.Prevalence);
        Assert.Equal(429, status.HttpStatusCode);

        Assert.Equal(BreachCheckStatus.NotChecked, BreachCheckResult.NotChecked.Status);
        Assert.Equal(BreachCheckFailure.None, BreachCheckResult.NotFound.Failure);
        Assert.Equal(0, BreachCheckResult.NotFound.Prevalence);
    }

    [Fact]
    internal void FactoriesRejectContradictoryValues()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BreachCheckResult.Found(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => BreachCheckResult.Found(-3));
        Assert.Throws<ArgumentOutOfRangeException>(() => BreachCheckResult.Unavailable(BreachCheckFailure.None));
        Assert.Throws<ArgumentOutOfRangeException>(() => BreachCheckResult.Unavailable((BreachCheckFailure)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => BreachCheckResult.Unavailable((BreachCheckFailure)(-1), 500));
    }
}
