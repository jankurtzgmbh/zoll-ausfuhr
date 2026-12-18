using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.ValueObjects;

/// <summary>A quantity of goods in a unit as printed on the invoice; never negative.</summary>
public sealed record Quantity
{
    /// <summary>Resource key of the message for a negative quantity.</summary>
    public const string InvalidMessageKey = "Value_QuantityNegative";

    private Quantity(decimal amount, string unit)
    {
        Amount = amount;
        Unit = unit;
    }

    /// <summary>Gets the amount.</summary>
    public decimal Amount { get; }

    /// <summary>Gets the unit as printed, e.g. <c>Stk</c>; may be empty.</summary>
    public string Unit { get; }

    /// <summary>Creates a quantity.</summary>
    /// <param name="amount">The amount.</param>
    /// <param name="unit">The unit; <see langword="null"/> is treated as empty.</param>
    /// <returns>The quantity, or an <see cref="ErrorKind.Invalid"/> error if it is negative.</returns>
    public static Result<Quantity> TryCreate(decimal amount, string? unit) =>
        amount >= 0m
            ? new Quantity(amount, AsciiText.Normalize(unit))
            : OperationError.Create(ErrorKind.Invalid, InvalidMessageKey);
}
