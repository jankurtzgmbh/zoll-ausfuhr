using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Validation;

/// <summary>
/// Puts net masses given by hand on the item rows that print none. The rest of the program then sees them like a printed net mass.
/// A row that prints a net mass keeps it; the validator reports an entry that contradicts it.
/// </summary>
internal static class ManualItemNetMass
{
    /// <summary>Returns the document with the net masses given by hand, or the document itself if there is nothing to add.</summary>
    /// <param name="document">The invoices as read.</param>
    /// <param name="manual">What the user gave by hand.</param>
    /// <returns>The document; rows without a printed net mass carry the entry that names them.</returns>
    public static ExtractedDocument Apply(ExtractedDocument document, ManualEntries manual)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(manual);
        if (manual.ItemNetMasses.Count == 0)
        {
            return document;
        }

        var invoices = document.Invoices.ToList();
        for (var index = 0; index < invoices.Count; index++)
        {
            var invoice = invoices[index].Invoice;
            var items = invoice.Items.ToList();
            var changed = false;
            for (var item = 0; item < items.Count; item++)
            {
                var entry = Find(document, index, items[item].Position, manual);
                if (entry is null || items[item].NetMass is { Kilograms: > 0m })
                {
                    continue;
                }

                var mass = Mass.TryCreate(entry.Kilograms);
                if (mass.IsSuccess)
                {
                    items[item] = items[item] with { NetMass = mass.Value };
                    changed = true;
                }
            }

            if (changed)
            {
                invoices[index] = invoices[index] with { Invoice = invoice with { Items = items } };
            }
        }

        return document with { Invoices = invoices };
    }

    /// <summary>Reports entries that contradict a printed net mass and entries that name no row.</summary>
    /// <param name="document">The invoices, with the entries applied.</param>
    /// <param name="manual">What the user gave by hand.</param>
    /// <param name="findings">Receives the findings.</param>
    public static void Check(ExtractedDocument document, ManualEntries manual, Findings findings)
    {
        foreach (var entry in manual.ItemNetMasses)
        {
            var named = false;
            for (var index = 0; index < document.Invoices.Count; index++)
            {
                if (!Names(document, index, entry))
                {
                    continue;
                }

                var items = document.Invoices[index].Invoice.Items;
                for (var item = 0; item < items.Count; item++)
                {
                    if (!string.Equals(items[item].Position, entry.Position, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    named = true;
                    if (items[item].NetMass is { } printed && printed.Kilograms != entry.Kilograms)
                    {
                        findings.Add(InvoiceIssues.NetMassDiffersFromEntry, index, InvoiceFieldNames.Item(item, InvoiceFieldNames.NetMass), entry.Position, entry.Kilograms, printed.Kilograms);
                    }
                }
            }

            if (!named)
            {
                findings.Add(InvoiceIssues.NetMassEntryWithoutItem, 0, InvoiceFieldNames.Items, entry.Position);
            }
        }
    }

    /// <summary>Finds the entry that names a row.</summary>
    /// <param name="document">The invoices.</param>
    /// <param name="invoiceIndex">The index of the invoice that holds the row.</param>
    /// <param name="position">The position of the row.</param>
    /// <param name="manual">What the user gave by hand.</param>
    /// <returns>The entry, or <see langword="null"/> if none names the row.</returns>
    public static ItemNetMassEntry? Find(ExtractedDocument document, int invoiceIndex, string position, ManualEntries manual) =>
        manual.ItemNetMasses.FirstOrDefault(entry => Names(document, invoiceIndex, entry) && string.Equals(entry.Position, position, StringComparison.Ordinal));

    /// <summary>Tells whether an entry names the invoice at an index; an entry without an invoice number names the only invoice.</summary>
    /// <param name="document">The invoices.</param>
    /// <param name="invoiceIndex">The index of the invoice.</param>
    /// <param name="entry">The entry.</param>
    /// <returns><see langword="true"/> if the entry belongs to the invoice.</returns>
    public static bool Names(ExtractedDocument document, int invoiceIndex, ItemNetMassEntry entry) =>
        entry.Invoice is null
            ? document.Invoices.Count == 1
            : string.Equals(document.Invoices[invoiceIndex].Invoice.Number.Value, entry.Invoice, StringComparison.Ordinal);
}
