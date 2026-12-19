using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Domain.Currency;

/// <summary>
/// Converts amounts to euros with the customs exchange rates of one reference day. Amounts in euros stay as they are; an
/// amount in a currency without a rate cannot be converted (the caller reports that, nothing is guessed).
/// </summary>
public sealed class EuroConverter
{
    /// <summary>The converter without foreign rates; it converts euros only.</summary>
    public static readonly EuroConverter EuroOnly = new([], default);

    private readonly Dictionary<string, ExchangeRate> _rates;

    /// <summary>Initializes a new instance of the <see cref="EuroConverter"/> class.</summary>
    /// <param name="rates">The rates that apply on the reference day.</param>
    /// <param name="referenceDay">The day the rates were chosen for.</param>
    public EuroConverter(IEnumerable<ExchangeRate> rates, DateOnly referenceDay)
    {
        ArgumentNullException.ThrowIfNull(rates);
        // A currency that appears more than once is taken once if the entries agree; if they contradict each other no rate is
        // chosen (nothing is guessed, the caller reports the missing rate).
        _rates = rates
            .Where(rate => rate.UnitsPerEuro > 0m)
            .GroupBy(rate => rate.Currency, StringComparer.Ordinal)
            .Where(group => group.Distinct().Count() == 1)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        ReferenceDay = referenceDay;
    }

    /// <summary>Gets the day the rates were chosen for.</summary>
    public DateOnly ReferenceDay { get; }

    /// <summary>Gets the rates that are in use.</summary>
    public IEnumerable<ExchangeRate> Rates => _rates.Values;

    /// <summary>Gets the rate for a currency.</summary>
    /// <param name="currency">The ISO 4217 code.</param>
    /// <returns>The rate, or <see langword="null"/> for euros and for a currency without a rate.</returns>
    public ExchangeRate? RateOf(string currency) =>
        currency is not null && _rates.TryGetValue(currency, out var rate) ? rate : null;

    /// <summary>Converts an amount to euros.</summary>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="amount">The amount.</param>
    /// <returns>The amount in euros (not rounded), or <see langword="null"/> if there is no rate for the currency.</returns>
    public decimal? TryToEuro(string? currency, decimal amount)
    {
        if (string.IsNullOrEmpty(currency) || string.Equals(currency, "EUR", StringComparison.Ordinal))
        {
            return amount;
        }

        return RateOf(currency) is { } rate ? amount / rate.UnitsPerEuro : null;
    }

    /// <summary>Converts a money value to euros.</summary>
    /// <param name="money">The amount.</param>
    /// <returns>The amount in euros (not rounded), or <see langword="null"/> if there is no rate for the currency.</returns>
    public decimal? TryToEuro(Money money)
    {
        ArgumentNullException.ThrowIfNull(money);
        return TryToEuro(money.Currency, money.Amount);
    }
}
