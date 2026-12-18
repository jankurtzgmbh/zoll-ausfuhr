using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Items;

namespace ZollAusfuhr.Application.Items;

/// <summary>Decides which items of a document are remembered.</summary>
public static class ItemLearning
{
    /// <summary>
    /// Adds the items of a document to the memory. Only invoices with the status <see cref="InvoiceStatus.Ready"/> are used,
    /// because findings that need a look (<see cref="InvoiceStatus.Review"/>) could hide a wrong commodity code or
    /// origin; this changes once findings can be confirmed. Only items that print a commodity code and a country of
    /// origin are used. If a document prints different data for the same item number, none of it is used and the
    /// item is counted as skipped.
    /// </summary>
    /// <param name="memory">The current memory.</param>
    /// <param name="document">The invoices of the document.</param>
    /// <param name="check">The result of validating the document.</param>
    /// <param name="today">The date stored with new and changed entries.</param>
    /// <returns>The new memory and what changed.</returns>
    public static Result<(ItemMemory Memory, LearnResult Result)> Learn(
        ItemMemory memory, ExtractedDocument document, InvoiceCheckResult check, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(memory);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(check);

        var candidates = new Dictionary<string, ItemMemoryEntry>(StringComparer.OrdinalIgnoreCase);
        var conflicting = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < document.Invoices.Count; index++)
        {
            if (check.Statuses[index] != InvoiceStatus.Ready)
            {
                continue;
            }

            foreach (var row in document.Invoices[index].Invoice.Items)
            {
                var number = row.ItemNumber.Trim();
                if (number.Length == 0 || row.HsCode is null || row.Origin is null)
                {
                    continue;
                }

                var entry = new ItemMemoryEntry
                {
                    ItemNumber = number,
                    HsCode = row.HsCode,
                    Origin = row.Origin,
                    FederalStateOfOrigin = row.FederalStateOfOrigin,
                    LearnedOn = today,
                };
                if (!candidates.TryAdd(number, entry) && !candidates[number].HasSameCustomsData(entry))
                {
                    conflicting.Add(number);
                }
            }
        }

        int added = 0, updated = 0, unchanged = 0, skipped = conflicting.Count;
        var result = memory;
        foreach (var entry in candidates.Values.Where(entry => !conflicting.Contains(entry.ItemNumber)))
        {
            var known = result.Find(entry.ItemNumber);
            if (known is not null && known.HasSameCustomsData(entry))
            {
                unchanged++;
                continue;
            }

            var next = result.Remember(entry);
            if (!next.IsSuccess)
            {
                if (next.Error!.MessageKey == ItemMemory.ItemNumberInvalidMessageKey)
                {
                    // An unusable item number in a document is not a reason to lose the other items.
                    skipped++;
                    continue;
                }

                return next.Error;
            }

            result = next.Value;
            if (known is null)
            {
                added++;
            }
            else
            {
                updated++;
            }
        }

        return (result, new LearnResult(added, updated, unchanged, skipped));
    }
}
