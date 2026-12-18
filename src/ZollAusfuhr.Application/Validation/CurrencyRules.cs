using ZollAusfuhr.Application.Currency;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Domain.Currency;
using ZollAusfuhr.Domain.Invoices;

namespace ZollAusfuhr.Application.Validation;

/// <summary>Checks that every foreign currency of an invoice has a customs exchange rate, so that values in euros can be determined.</summary>
internal static class CurrencyRules
{
    public static void Check(Invoice invoice, int index, EuroConverter converter, Findings findings)
    {
        foreach (var currency in CurrencyConversionService.CurrenciesOf(invoice).Distinct(StringComparer.Ordinal))
        {
            if (converter.TryToEuro(currency, 0m) is null)
            {
                findings.Add(InvoiceIssues.ExchangeRateMissing, index, InvoiceFieldNames.TotalValue, currency, converter.ReferenceDay);
            }
        }
    }
}
