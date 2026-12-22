using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.Calendar;

/// <summary>A German federal state as ISO 3166-2 subdivision code (e.g. <c>DE-BW</c>), used for public holidays.</summary>
public sealed record HolidayRegion
{
    /// <summary>Resource key of the message for an unknown region.</summary>
    public const string InvalidMessageKey = "Value_HolidayRegionInvalid";

    private static readonly HashSet<string> KnownCodes = new(StringComparer.Ordinal)
    {
        "DE-BW", "DE-BY", "DE-BE", "DE-BB", "DE-HB", "DE-HH", "DE-HE", "DE-MV",
        "DE-NI", "DE-NW", "DE-RP", "DE-SL", "DE-SN", "DE-ST", "DE-SH", "DE-TH",
    };

    private HolidayRegion(string code) => Code = code;

    /// <summary>Gets the codes of all German federal states, ordered by code.</summary>
    public static IReadOnlyList<string> Codes { get; } = [.. KnownCodes.Order(StringComparer.Ordinal)];

    /// <summary>Gets the ISO 3166-2 code in upper case.</summary>
    public string Code { get; }

    /// <summary>Gets the two-letter state part of the code, e.g. <c>BW</c>.</summary>
    public string State => Code[3..];

    /// <summary>Creates a region from an ISO 3166-2 code of a German federal state.</summary>
    /// <param name="input">The code, case-insensitive.</param>
    /// <returns>The region, or an <see cref="ErrorKind.Invalid"/> error for an unknown code.</returns>
    public static Result<HolidayRegion> TryCreate(string? input)
    {
        var code = (input ?? string.Empty).Trim().ToUpperInvariant();
        return KnownCodes.Contains(code)
            ? new HolidayRegion(code)
            : OperationError.Create(ErrorKind.Invalid, InvalidMessageKey, input ?? string.Empty);
    }

    /// <inheritdoc/>
    public override string ToString() => Code;
}
