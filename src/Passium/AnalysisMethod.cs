namespace Passium;

/// <summary>Selects the estimator used by <see cref="PasswordToolkit.MeasureStrength(ReadOnlySpan{char}, AnalysisMethod)"/>.</summary>
public enum AnalysisMethod
{
    /// <summary>
    /// Runs both estimators and keeps the lower guess estimate, so the password is rated as weak as the more effective
    /// of the two modelled attackers finds it. This is the default and the recommended method.
    /// </summary>
    Both = 0,

    /// <summary>
    /// The zxcvbn-ts 4.3.0 estimator with every language package: dictionary words and names of 23 languages, keyboard
    /// walks, repeats, sequences, dates, separators, word sequences and l33t.
    /// </summary>
    Zxcvbn = 1,

    /// <summary>The order-5 character-level Markov model trained on leaked passwords.</summary>
    Markov = 2,
}
