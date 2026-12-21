namespace ZollAusfuhr.Cli.Tests;

/// <summary>A clock that moves on by a second each time it is read, so that files named after the time never meet by chance.</summary>
internal sealed class SteppingTimeProvider(DateTimeOffset start) : TimeProvider
{
    private long reads;

    public override DateTimeOffset GetUtcNow() => start.AddSeconds(Interlocked.Increment(ref reads));
}
