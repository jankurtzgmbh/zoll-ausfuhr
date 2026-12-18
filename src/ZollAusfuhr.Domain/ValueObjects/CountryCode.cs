using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.ValueObjects;

/// <summary>ISO 3166-1 alpha-2 country code in upper case.</summary>
public sealed record CountryCode
{
    /// <summary>Resource key of the message for an invalid value.</summary>
    public const string InvalidMessageKey = "Value_CountryCodeInvalid";

    private CountryCode(string value) => Value = value;

    /// <summary>Gets the normalised value.</summary>
    public string Value { get; }

    /// <summary>Creates the value object if <paramref name="input"/> is valid (two letters A-Z, case-insensitive).</summary>
    /// <param name="input">The raw input; surrounding white space is ignored.</param>
    /// <returns>The value object, or an <see cref="ErrorKind.Invalid"/> error.</returns>
    public static Result<CountryCode> TryCreate(string? input)
    {
        var value = AsciiText.Normalize(input).ToUpperInvariant();
        return value.Length == 2 && AsciiText.AreUpperLetters(value)
            ? new CountryCode(value)
            : OperationError.Create(ErrorKind.Invalid, InvalidMessageKey, input ?? string.Empty);
    }

    /// <inheritdoc/>
    public override string ToString() => Value;
}
