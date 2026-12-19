using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Currency;

namespace ZollAusfuhr.Rates.Zoll;

/// <summary>
/// Reads the XML export of the customs exchange rates (zoll.de, "Aktuelle Wechselkurse"): one <c>kurs</c> element per currency with
/// <c>iso3</c>, <c>kurswert</c> (German decimal, units of the currency per euro), <c>startdatum</c> and <c>enddatum</c> (dd.MM.yyyy).
/// A currency without a rate (empty <c>kurswert</c>, e.g. when the ECB suspends its reference rate) is left out.
/// </summary>
internal static partial class ZollRateXml
{
    private static readonly string[] DateFormats = ["dd.MM.yyyy"];

    public static Result<IReadOnlyList<ExchangeRate>> Parse(Stream stream, string failureKey)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 4_000_000 };
        XDocument document;
        try
        {
            using var reader = XmlReader.Create(stream, settings);
            document = XDocument.Load(reader);
        }
        catch (XmlException exception)
        {
            return Fail(failureKey, exception.Message);
        }

        if (document.Root is not { Name.LocalName: "kurse" } root)
        {
            return Fail(failureKey, "root element is not 'kurse'");
        }

        var rates = new List<ExchangeRate>();
        foreach (var element in root.Elements("kurs"))
        {
            var value = (string?)element.Element("kurswert") ?? string.Empty;
            if (value.Trim().Length == 0)
            {
                // No rate published for this currency (e.g. the ECB suspended its reference rate).
                continue;
            }

            var code = ((string?)element.Element("iso3"))?.Trim();
            if (code is not { Length: 3 }
                || !DecimalComma().IsMatch(value.Trim())
                || !TryDate(((string?)element.Element("startdatum"))?.Trim(), out var start)
                || !TryDate(((string?)element.Element("enddatum"))?.Trim(), out var end)
                || end < start)
            {
                return Fail(failureKey, "a 'kurs' element is not in the expected form");
            }

            if (!decimal.TryParse(value.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var units))
            {
                return Fail(failureKey, "a rate is not a number");
            }

            if (units <= 0m)
            {
                return Fail(failureKey, "a rate is not positive");
            }

            rates.Add(new ExchangeRate(code.ToUpperInvariant(), units, start, end));
        }

        return rates;
    }

    private static bool TryDate(string? text, out DateOnly date) =>
        DateOnly.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    private static OperationError Error(string key, string detail) =>
        OperationError.Create(ErrorKind.StorageFailure, key) with { Detail = detail };

    private static Result<IReadOnlyList<ExchangeRate>> Fail(string key, string detail) => Error(key, detail);

    [GeneratedRegex("^[0-9]{1,9}(,[0-9]{1,8})?$")]
    private static partial Regex DecimalComma();
}
