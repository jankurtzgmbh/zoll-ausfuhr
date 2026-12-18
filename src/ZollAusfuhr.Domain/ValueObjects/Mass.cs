using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.ValueObjects;

/// <summary>A mass in kilograms; never negative.</summary>
public sealed record Mass
{
    /// <summary>Resource key of the message for a negative mass.</summary>
    public const string InvalidMessageKey = "Value_MassNegative";

    private Mass(decimal kilograms) => Kilograms = kilograms;

    /// <summary>Gets the zero mass.</summary>
    public static Mass Zero { get; } = new(0m);

    /// <summary>Gets the mass in kilograms.</summary>
    public decimal Kilograms { get; }

    /// <summary>Creates a mass.</summary>
    /// <param name="kilograms">The mass in kilograms.</param>
    /// <returns>The mass, or an <see cref="ErrorKind.Invalid"/> error if it is negative.</returns>
    public static Result<Mass> TryCreate(decimal kilograms) =>
        kilograms >= 0m
            ? new Mass(kilograms)
            : OperationError.Create(ErrorKind.Invalid, InvalidMessageKey);

    /// <summary>Adds two masses.</summary>
    /// <param name="other">The mass to add.</param>
    /// <returns>The sum.</returns>
    public Mass Add(Mass other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return new Mass(Kilograms + other.Kilograms);
    }
}
