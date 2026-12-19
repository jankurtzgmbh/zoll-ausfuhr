namespace ZollAusfuhr.Domain.Common;

/// <summary>
/// The clock of the application: the local time is always the time of Germany (Europe/Berlin), whatever zone the computer is set to.
/// Cut-off times, working days, the presentation date, the customs exchange rate month and the file names refer to German time.
/// </summary>
public sealed class BerlinTimeProvider : TimeProvider
{
    // IANA name first (.NET maps it on Windows with ICU), the Windows name as a fallback.
    private static readonly TimeZoneInfo Berlin = Find();

    /// <summary>Gets the shared instance.</summary>
    public static BerlinTimeProvider Instance { get; } = new();

    /// <inheritdoc/>
    public override TimeZoneInfo LocalTimeZone => Berlin;

    private static TimeZoneInfo Find()
    {
        foreach (var id in new[] { "Europe/Berlin", "W. Europe Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (Exception exception) when (exception is TimeZoneNotFoundException or InvalidTimeZoneException)
            {
                // Try the next name.
            }
        }

        throw new InvalidOperationException("The time zone of Germany (Europe/Berlin, W. Europe Standard Time) is not available on this computer.");
    }
}
