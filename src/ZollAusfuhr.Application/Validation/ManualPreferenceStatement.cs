using ZollAusfuhr.Application.Extraction;

namespace ZollAusfuhr.Application.Validation;

/// <summary>
/// Puts the preference statements chosen by hand on the invoices (<c>PreferenceStatementOverride</c>). The correction of the invoice then
/// prints them in place of the default text of the destination country; the planner keeps the default above the value limit.
/// </summary>
public static class ManualPreferenceStatement
{
    /// <summary>The longest statement accepted; the registered texts of the tenants are far shorter.</summary>
    public const int MaxLength = 400;

    /// <summary>Returns the document with the statements given by hand, or the document itself if there are none.</summary>
    /// <param name="document">The invoices as read.</param>
    /// <param name="manual">What the user gave by hand.</param>
    /// <returns>The document; each invoice carries the statement of its own entry or, failing that, the entry without an invoice number.</returns>
    public static ExtractedDocument Apply(ExtractedDocument document, ManualEntries manual)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(manual);
        if (manual.PreferenceStatements.Count == 0)
        {
            return document;
        }

        var general = manual.PreferenceStatements.LastOrDefault(entry => entry.Invoice is null && IsUsable(entry.Text));
        var invoices = document.Invoices.ToList();
        var changed = false;
        for (var index = 0; index < invoices.Count; index++)
        {
            var number = invoices[index].Invoice.Number.Value;
            var own = manual.PreferenceStatements.LastOrDefault(entry => string.Equals(entry.Invoice, number, StringComparison.Ordinal) && IsUsable(entry.Text));
            var chosen = own ?? general;
            if (chosen is null)
            {
                continue;
            }

            invoices[index] = invoices[index] with { Invoice = invoices[index].Invoice with { PreferenceStatementOverride = Normalize(chosen.Text) } };
            changed = true;
        }

        return changed ? document with { Invoices = invoices } : document;
    }

    /// <summary>Tells whether a text may be printed as a preference statement: not blank, no control characters, not too long.</summary>
    /// <param name="text">The text the user typed.</param>
    /// <returns><see langword="true"/> if <see cref="Apply"/> takes the text.</returns>
    public static bool IsUsable(string? text) =>
        !string.IsNullOrWhiteSpace(text) && Normalize(text).Length <= MaxLength && !text.Any(char.IsControl);

    /// <summary>Trims the text and joins its words with single spaces.</summary>
    /// <param name="text">The text the user typed.</param>
    /// <returns>The text as it is printed.</returns>
    public static string Normalize(string? text) => string.Join(' ', (text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
