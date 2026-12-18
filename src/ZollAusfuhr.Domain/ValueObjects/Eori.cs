using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.ValueObjects;

/// <summary>Economic Operators Registration and Identification number.</summary>
public sealed record Eori
{
    /// <summary>Resource key of the message for an invalid value.</summary>
    public const string InvalidMessageKey = "Value_EoriInvalid";

    private Eori(string value) => Value = value;

    /// <summary>Gets the normalised value.</summary>
    public string Value { get; }

    /// <summary>Creates the value object if <paramref name="input"/> is valid (country code followed by 1 to 15 letters or digits).</summary>
    /// <param name="input">The raw input; surrounding white space is ignored.</param>
    /// <returns>The value object, or an <see cref="ErrorKind.Invalid"/> error.</returns>
    public static Result<Eori> TryCreate(string? input)
    {
        var value = AsciiText.Normalize(input).ToUpperInvariant();
        return value.Length is >= 3 and <= 17 && AsciiText.AreUpperLetters(value[..2]) && AsciiText.AreLettersOrDigits(value[2..])
            ? new Eori(value)
            : OperationError.Create(ErrorKind.Invalid, InvalidMessageKey, input ?? string.Empty);
    }

    /// <inheritdoc/>
    public override string ToString() => Value;
}
