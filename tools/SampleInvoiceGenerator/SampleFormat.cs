using System.Globalization;

namespace ZollAusfuhr.Tools.SampleInvoiceGenerator;

/// <summary>Number and date formats as printed on the invoices.</summary>
internal static class SampleFormat
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>Amounts use German separators: 1.192,00 EUR.</summary>
    public static string Money(decimal value, string currency) => value.ToString("N2", German) + " " + currency;

    public static string Price(decimal value, string currency) => Money(value, currency) + " Pro 1";

    public static string Quantity(decimal value) => value.ToString("0.###", German) + " Stk";

    /// <summary>Item weights are printed with a decimal point: 26.40 kg.</summary>
    public static string ItemWeight(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture) + " kg";

    /// <summary>Weight totals use German separators: 1.293,92 kg.</summary>
    public static string TotalWeight(decimal value) => value.ToString("N2", German) + " kg";

    public static string Date(DateOnly value) => value.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
}
