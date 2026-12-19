using System.Globalization;

namespace ZollAusfuhr.Export.ZAtlas.ExpDat;

/// <summary>
/// The differences from the files of the previous solution (1.0.3) that were decided on purpose. Each has a code; the reasons
/// are in <c>docs/xml-deviations.md</c>. A difference that none of them explains has to be looked at.
/// </summary>
public static class ExpDatDeviations
{
    /// <summary>The invoice number of every further invoice is entered as document N380 at item 1 (1.0.3 entered only the first).</summary>
    public const string AllInvoiceNumbers = "DEV001";

    /// <summary>Without a printed gross mass including load carriers, the gross mass of the goods counts (1.0.3 declared 0).</summary>
    public const string GrossMassFallback = "DEV002";

    private const string HeaderGrossMass = "ExpDatDataSet/ExpDatKopfListe/im80ExpDatKopf[1]/ja10GesamtRohmasse";

    private const string DocumentEntry = "/ExpDatUnterlagenListe/im86ExpDatUnterlagen[";

    /// <summary>Finds the deviation that explains a difference.</summary>
    /// <param name="difference">The difference.</param>
    /// <param name="actual">The values of the file of this application, by path (to read the document type of an entry).</param>
    /// <returns>The code of the deviation, or <see langword="null"/> if none explains it.</returns>
    public static string? Explain(ExpDatDifference difference, IReadOnlyDictionary<string, string> actual)
    {
        ArgumentNullException.ThrowIfNull(difference);
        ArgumentNullException.ThrowIfNull(actual);
        return IsFurtherInvoiceNumber(difference, actual) && InvoiceNumbersPlausible(actual) ? AllInvoiceNumbers
            : IsGrossMassFallback(difference) && GrossMassPlausible(actual) ? GrossMassFallback
            : null;
    }

    // The code says that the KIND of difference was decided. It does not say that the new value is right for the invoice: the
    // tools only check that the value is plausible within the new file (below). The user spot-checks the values against the invoice.
    // DEV001: the further invoice numbers must be present and differ from each other and from the first one.
    private static bool InvoiceNumbersPlausible(IReadOnlyDictionary<string, string> actual)
    {
        // Start from the invoice documents (N380) at item 1, not from their references: the comparer drops empty elements, so a
        // document without a reference would otherwise vanish before this check. Each one needs a non-empty reference.
        var numbers = new List<string>();
        foreach (var entry in actual)
        {
            if (!entry.Key.Contains("/im81ExpDatPos[1]/", StringComparison.Ordinal)
                || !entry.Key.Contains(DocumentEntry, StringComparison.Ordinal)
                || !entry.Key.EndsWith("/ja16Typ", StringComparison.Ordinal)
                || entry.Value != ExpDatConstants.InvoiceDocumentType)
            {
                continue;
            }

            if (!actual.TryGetValue(entry.Key[..^"ja16Typ".Length] + "ja16Referenz", out var number) || string.IsNullOrWhiteSpace(number))
            {
                return false;
            }

            numbers.Add(number.Trim());
        }

        return numbers.Count > 0 && numbers.Distinct(StringComparer.Ordinal).Count() == numbers.Count;
    }

    // DEV002: the new gross mass of the declaration (header) is the mass of item 1 and is not below the net masses of all items.
    private static bool GrossMassPlausible(IReadOnlyDictionary<string, string> actual)
    {
        if (!TryDecimal(actual, HeaderGrossMass, out var total))
        {
            return false;
        }

        var itemOne = actual.Where(entry => entry.Key.EndsWith("/im81ExpDatPos[1]/ja12Rohmasse", StringComparison.Ordinal)).ToList();
        if (itemOne.Count != 1 || !decimal.TryParse(itemOne[0].Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var first) || first != total)
        {
            return false;
        }

        // A net mass that cannot be read must not count as 0: then the plausibility is not confirmed.
        var net = 0m;
        foreach (var entry in actual.Where(entry => entry.Key.EndsWith("/ja12Eigenmasse", StringComparison.Ordinal)))
        {
            if (!decimal.TryParse(entry.Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var mass))
            {
                return false;
            }

            net += mass;
        }

        return total >= net;
    }

    private static bool TryDecimal(IReadOnlyDictionary<string, string> values, string path, out decimal value)
    {
        value = 0m;
        return values.TryGetValue(path, out var text) && decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
    }

    // Only the further documents of type N380 (invoice) are explained; any other further document is a difference to look at.
    private static bool IsFurtherInvoiceNumber(ExpDatDifference difference, IReadOnlyDictionary<string, string> actual)
    {
        if (difference.Kind != ExpDatDifferenceKind.OnlyInActual)
        {
            return false;
        }

        var start = difference.Path.IndexOf(DocumentEntry, StringComparison.Ordinal);
        if (start < 0 || !difference.Path.Contains("/im81ExpDatPos[1]/", StringComparison.Ordinal))
        {
            return false;
        }

        var digits = difference.Path.AsSpan(start + DocumentEntry.Length);
        var end = digits.IndexOf(']');
        if (end <= 0 || !int.TryParse(digits[..end], NumberStyles.None, CultureInfo.InvariantCulture, out var index) || index < 2)
        {
            return false;
        }

        var entry = difference.Path[..(start + DocumentEntry.Length + end + 1)];
        return actual.TryGetValue(entry + "/ja16Typ", out var type) && type == ExpDatConstants.InvoiceDocumentType;
    }

    private static bool IsGrossMassFallback(ExpDatDifference difference) =>
        difference.Kind is ExpDatDifferenceKind.Changed or ExpDatDifferenceKind.OnlyInActual
        && (difference.Path.EndsWith("/im80ExpDatKopf[1]/ja10GesamtRohmasse", StringComparison.Ordinal)
            || difference.Path.EndsWith("/im81ExpDatPos[1]/ja12Rohmasse", StringComparison.Ordinal))
        && (difference.Expected is null || IsZero(difference.Expected))
        && decimal.TryParse(difference.Actual, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var actual)
        && actual > 0m;

    private static bool IsZero(string text) =>
        decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) && value == 0m;
}
