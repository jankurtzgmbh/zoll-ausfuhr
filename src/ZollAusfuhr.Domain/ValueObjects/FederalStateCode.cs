using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.ValueObjects;

/// <summary>German federal state code used for the region of origin, 01 to 16.</summary>
public sealed record FederalStateCode
{
    /// <summary>Resource key of the message for an invalid value.</summary>
    public const string InvalidMessageKey = "Value_FederalStateCodeInvalid";

    private FederalStateCode(string value) => Value = value;

    /// <summary>Gets the normalised value.</summary>
    public string Value { get; }

    /// <summary>Creates the value object if <paramref name="input"/> is valid (two digits from 01 to 16).</summary>
    /// <param name="input">The raw input; surrounding white space is ignored.</param>
    /// <returns>The value object, or an <see cref="ErrorKind.Invalid"/> error.</returns>
    public static Result<FederalStateCode> TryCreate(string? input)
    {
        var value = AsciiText.Normalize(input);
        return value.Length == 2 && AsciiText.AreDigits(value) && value is not "00" && string.CompareOrdinal(value, "16") <= 0
            ? new FederalStateCode(value)
            : OperationError.Create(ErrorKind.Invalid, InvalidMessageKey, input ?? string.Empty);
    }

    /// <inheritdoc/>
    public override string ToString() => Value;
}
