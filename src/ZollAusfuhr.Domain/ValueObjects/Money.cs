using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.ValueObjects;

/// <summary>An amount of money in a currency (ISO 4217 code).</summary>
public sealed record Money
{
    /// <summary>Resource key of the message for an invalid currency code.</summary>
    public const string InvalidCurrencyMessageKey = "Value_CurrencyInvalid";

    private Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    /// <summary>Gets the amount; negative amounts are allowed (credits, discounts).</summary>
    public decimal Amount { get; }

    /// <summary>Gets the three-letter currency code in upper case.</summary>
    public string Currency { get; }

    /// <summary>Creates an amount in euros.</summary>
    /// <param name="amount">The amount.</param>
    /// <returns>The money value.</returns>
    public static Money Euro(decimal amount) => new(amount, "EUR");

    /// <summary>Creates an amount in the given currency.</summary>
    /// <param name="amount">The amount.</param>
    /// <param name="currency">The ISO 4217 code, case-insensitive.</param>
    /// <returns>The money value, or an <see cref="ErrorKind.Invalid"/> error for a malformed currency code.</returns>
    public static Result<Money> TryCreate(decimal amount, string? currency)
    {
        var code = AsciiText.Normalize(currency).ToUpperInvariant();
        return code.Length == 3 && AsciiText.AreUpperLetters(code)
            ? new Money(amount, code)
            : OperationError.Create(ErrorKind.Invalid, InvalidCurrencyMessageKey, currency ?? string.Empty);
    }

    /// <summary>Adds two amounts of the same currency.</summary>
    /// <param name="other">The amount to add.</param>
    /// <returns>The sum.</returns>
    /// <exception cref="InvalidOperationException">The currencies differ.</exception>
    public Money Add(Money other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (!string.Equals(Currency, other.Currency, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Amounts in different currencies cannot be added.");
        }

        return new Money(Amount + other.Amount, Currency);
    }

    /// <summary>Rounds to whole currency units, halves away from zero (commercial rounding).</summary>
    /// <returns>The rounded amount.</returns>
    public decimal RoundToWholeUnits() => Math.Round(Amount, 0, MidpointRounding.AwayFromZero);
}
