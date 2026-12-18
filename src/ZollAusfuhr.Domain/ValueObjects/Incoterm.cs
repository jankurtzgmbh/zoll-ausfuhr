using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.ValueObjects;

/// <summary>Incoterms delivery term code, e.g. DAP.</summary>
public sealed record Incoterm
{
    /// <summary>Resource key of the message for an invalid value.</summary>
    public const string InvalidMessageKey = "Value_IncotermInvalid";

    private Incoterm(string value) => Value = value;

    /// <summary>Gets the normalised value.</summary>
    public string Value { get; }

    /// <summary>Creates the value object if <paramref name="input"/> is valid (three letters).</summary>
    /// <param name="input">The raw input; surrounding white space is ignored.</param>
    /// <returns>The value object, or an <see cref="ErrorKind.Invalid"/> error.</returns>
    public static Result<Incoterm> TryCreate(string? input)
    {
        var value = AsciiText.Normalize(input).ToUpperInvariant();
        return value.Length == 3 && AsciiText.AreUpperLetters(value)
            ? new Incoterm(value)
            : OperationError.Create(ErrorKind.Invalid, InvalidMessageKey, input ?? string.Empty);
    }

    /// <inheritdoc/>
    public override string ToString() => Value;
}
