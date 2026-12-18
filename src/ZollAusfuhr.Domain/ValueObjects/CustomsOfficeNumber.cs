using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.ValueObjects;

/// <summary>Customs office reference number: country code and six digits, e.g. DE004055.</summary>
public sealed record CustomsOfficeNumber
{
    /// <summary>Resource key of the message for an invalid value.</summary>
    public const string InvalidMessageKey = "Value_CustomsOfficeNumberInvalid";

    private CustomsOfficeNumber(string value) => Value = value;

    /// <summary>Gets the normalised value.</summary>
    public string Value { get; }

    /// <summary>Creates the value object if <paramref name="input"/> is valid (two letters followed by six digits).</summary>
    /// <param name="input">The raw input; surrounding white space is ignored.</param>
    /// <returns>The value object, or an <see cref="ErrorKind.Invalid"/> error.</returns>
    public static Result<CustomsOfficeNumber> TryCreate(string? input)
    {
        var value = AsciiText.Normalize(input).ToUpperInvariant();
        return value.Length == 8 && AsciiText.AreUpperLetters(value[..2]) && AsciiText.AreDigits(value[2..])
            ? new CustomsOfficeNumber(value)
            : OperationError.Create(ErrorKind.Invalid, InvalidMessageKey, input ?? string.Empty);
    }

    /// <inheritdoc/>
    public override string ToString() => Value;
}
