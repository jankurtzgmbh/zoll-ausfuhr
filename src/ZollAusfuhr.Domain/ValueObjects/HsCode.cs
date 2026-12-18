using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.ValueObjects;

/// <summary>Commodity code of the combined nomenclature, 8 digits (KN8).</summary>
public sealed record HsCode
{
    /// <summary>Resource key of the message for an invalid value.</summary>
    public const string InvalidMessageKey = "Value_HsCodeInvalid";

    private HsCode(string value) => Value = value;

    /// <summary>Gets the normalised value.</summary>
    public string Value { get; }

    /// <summary>Creates the value object if <paramref name="input"/> is valid (exactly 8 digits; spaces are removed).</summary>
    /// <param name="input">The raw input; surrounding white space is ignored.</param>
    /// <returns>The value object, or an <see cref="ErrorKind.Invalid"/> error.</returns>
    public static Result<HsCode> TryCreate(string? input)
    {
        var value = AsciiText.Normalize(input).Replace(" ", string.Empty, StringComparison.Ordinal);
        return value.Length == 8 && AsciiText.AreDigits(value)
            ? new HsCode(value)
            : OperationError.Create(ErrorKind.Invalid, InvalidMessageKey, input ?? string.Empty);
    }

    /// <summary>Gets the first six digits (harmonised system subheading).</summary>
    public string Subheading => Value[..6];

    /// <summary>Gets the last two digits (combined nomenclature subdivision).</summary>
    public string Subdivision => Value[6..];

    /// <inheritdoc/>
    public override string ToString() => Value;
}
