using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.ValueObjects;

/// <summary>Number of a commercial invoice as printed on the document.</summary>
public sealed record InvoiceNumber
{
    /// <summary>Resource key of the message for an invalid value.</summary>
    public const string InvalidMessageKey = "Value_InvoiceNumberInvalid";

    private InvoiceNumber(string value) => Value = value;

    /// <summary>Gets the normalised value.</summary>
    public string Value { get; }

    /// <summary>Creates the value object if <paramref name="input"/> is valid (not empty, no control characters; length limits of the target format are checked by validation).</summary>
    /// <param name="input">The raw input; surrounding white space is ignored.</param>
    /// <returns>The value object, or an <see cref="ErrorKind.Invalid"/> error.</returns>
    public static Result<InvoiceNumber> TryCreate(string? input)
    {
        var value = AsciiText.Normalize(input);
        return value.Length > 0 && !value.Any(char.IsControl)
            ? new InvoiceNumber(value)
            : OperationError.Create(ErrorKind.Invalid, InvalidMessageKey, input ?? string.Empty);
    }

    /// <inheritdoc/>
    public override string ToString() => Value;
}
