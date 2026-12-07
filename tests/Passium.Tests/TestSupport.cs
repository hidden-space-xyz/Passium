namespace Passium.Tests;

internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;

    public static FixedTimeProvider ForYear(int year) => new(new DateTimeOffset(year, 6, 15, 12, 0, 0, TimeSpan.Zero));
}
