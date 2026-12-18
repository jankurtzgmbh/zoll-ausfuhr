using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Currency;
using ZollAusfuhr.Domain.Invoices;

namespace ZollAusfuhr.Application.Currency;

/// <summary>
/// Prepares the conversion of foreign currencies to euros with the customs exchange rates of the day of the export. The rates are
/// asked for only if an invoice is in a foreign currency. If they cannot be obtained, the converter has no rates and the
/// checks report the missing rate; nothing is guessed (the previous solution declared the amount in the invoice currency as euros).
/// </summary>
/// <param name="provider">Gives the rates; <see langword="null"/> if the application has none.</param>
/// <param name="time">The clock; the local date is the day of the export unless a day is given.</param>
public sealed class CurrencyConversionService(IExchangeRateProvider? provider, TimeProvider time)
{
    private const string Euro = "EUR";

    /// <summary>Lists the currencies in which an invoice states values (items, freight, total).</summary>
    /// <param name="invoice">The invoice.</param>
    /// <returns>The ISO 4217 codes, possibly repeated.</returns>
    public static IEnumerable<string> CurrenciesOf(Invoice invoice)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        return invoice.Items.Select(item => item.Value?.Currency)
            .Append(invoice.Freight?.Currency)
            .Append(invoice.TotalValue?.Currency)
            .OfType<string>();
    }

    /// <summary>Gets the converter for the currencies of a document.</summary>
    /// <param name="currencies">The currencies in use (euros are ignored).</param>
    /// <param name="day">The day whose rate applies; <see langword="null"/> takes today.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A converter that has a rate for every foreign currency that was published; without foreign currencies the euro-only converter.</returns>
    public async Task<EuroConverter> PrepareAsync(IEnumerable<string> currencies, DateOnly? day, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(currencies);
        var foreign = currencies.Where(code => !string.Equals(code, Euro, StringComparison.Ordinal)).Distinct(StringComparer.Ordinal).ToList();
        var reference = day ?? DateOnly.FromDateTime(time.GetLocalNow().DateTime);
        if (foreign.Count == 0)
        {
            return new EuroConverter([], reference);
        }

        if (provider is null)
        {
            return new EuroConverter([], reference);
        }

        var rates = await provider.GetRatesAsync(reference, cancellationToken).ConfigureAwait(false);
        return rates.IsSuccess
            ? new EuroConverter(rates.Value.Where(rate => rate.AppliesOn(reference) && foreign.Contains(rate.Currency, StringComparer.Ordinal)), reference)
            : new EuroConverter([], reference);
    }
}
