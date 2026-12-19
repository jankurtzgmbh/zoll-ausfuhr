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

    private const string DocumentEntry = "/ExpDatUnterlagenListe/im86ExpDatUnterlagen[";

    /// <summary>Finds the deviation that explains a difference.</summary>
    /// <param name="difference">The difference.</param>
    /// <param name="actual">The values of the file of this application, by path (to read the document type of an entry).</param>
    /// <returns>The code of the deviation, or <see langword="null"/> if none explains it.</returns>
    public static string? Explain(ExpDatDifference difference, IReadOnlyDictionary<string, string> actual)
    {
        ArgumentNullException.ThrowIfNull(difference);
        ArgumentNullException.ThrowIfNull(actual);
        return IsFurtherInvoiceNumber(difference, actual) ? AllInvoiceNumbers
            : IsGrossMassFallback(difference) ? GrossMassFallback
            : null;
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
