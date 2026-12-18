namespace ZollAusfuhr.Domain.Currency;

/// <summary>The customs exchange rate of a foreign currency for a period (in practice one calendar month).</summary>
/// <param name="Currency">The ISO 4217 code in upper case.</param>
/// <param name="UnitsPerEuro">How many units of the currency one euro buys, as published (for example 1.1234 for USD).</param>
/// <param name="ValidFrom">The first day the rate applies.</param>
/// <param name="ValidTo">The last day the rate applies.</param>
public sealed record ExchangeRate(string Currency, decimal UnitsPerEuro, DateOnly ValidFrom, DateOnly ValidTo)
{
    /// <summary>Gets a value indicating whether the rate applies on a day.</summary>
    /// <param name="day">The day.</param>
    /// <returns><see langword="true"/> if the day lies within the period.</returns>
    public bool AppliesOn(DateOnly day) => day >= ValidFrom && day <= ValidTo;
}
