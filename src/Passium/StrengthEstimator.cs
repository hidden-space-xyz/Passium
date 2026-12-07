namespace Passium;

/// <summary>
/// Identifies the estimator that produced the lowest guess estimate and therefore the final score.
/// </summary>
public enum StrengthEstimator
{
    /// <summary>The zxcvbn pattern-matching estimator.</summary>
    Zxcvbn = 0,

    /// <summary>The character-level Markov model estimator.</summary>
    Markov = 1,

    /// <summary>The password was found in a breach corpus.</summary>
    BreachCorpus = 2,
}
