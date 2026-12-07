namespace Passium.Internal.Zxcvbn;

internal static class ZxcvbnMath
{
    private static readonly double LogTen = Math.Log(10);

    public static double Log10(double value) => value == 0 ? 0 : Math.Log(value) / LogTen;

    public static double NCk(double n, double k)
    {
        if (k > n)
        {
            return 0;
        }

        if (k == 0)
        {
            return 1;
        }

        double r = 1;
        for (double d = 1; d <= k; d++)
        {
            r *= n;
            r /= d;
            n -= 1;
        }

        return r;
    }

    public static double Factorial(int n)
    {
        if (n < 2)
        {
            return 1;
        }

        double f = 1;
        for (int i = 2; i <= n; i++)
        {
            f *= i;
        }

        return f;
    }

    public static PasswordStrength GuessesToScore(double guesses)
    {
        const double Delta = 5;
        if (double.IsNaN(guesses))
        {
            return PasswordStrength.VeryWeak;
        }

        if (guesses < 1e3 + Delta)
        {
            return PasswordStrength.VeryWeak;
        }

        if (guesses < 1e6 + Delta)
        {
            return PasswordStrength.Weak;
        }

        if (guesses < 1e8 + Delta)
        {
            return PasswordStrength.Fair;
        }

        if (guesses < 1e10 + Delta)
        {
            return PasswordStrength.Strong;
        }

        return PasswordStrength.VeryStrong;
    }
}
