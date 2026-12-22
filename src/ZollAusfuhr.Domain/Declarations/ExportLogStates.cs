namespace ZollAusfuhr.Domain.Declarations;

/// <summary>Works out the state of every declaration in the export log from its lines.</summary>
public static class ExportLogStates
{
    /// <summary>Gets the last line of every declaration of the log, see <see cref="Declarations"/>.</summary>
    /// <param name="entries">The lines of the log in the order they were written.</param>
    /// <returns>The last line of each declaration; its <see cref="ExportLogEntry.Status"/> is the state of the declaration.</returns>
    public static IReadOnlyList<ExportLogEntry> Current(IEnumerable<ExportLogEntry> entries) =>
        [.. Declarations(entries).Select(declaration => declaration.Current)];

    /// <summary>
    /// Gets every declaration of the log, in the order of the first line of each. The lines of an export share
    /// <see cref="ExportLogEntry.OperationId"/>; with <see cref="ExportLogEntry.FileName"/> it names one declaration. A line without an
    /// identifier (written before the state was logged) is a declaration of its own.
    /// </summary>
    /// <param name="entries">The lines of the log in the order they were written.</param>
    /// <returns>The declarations with their last line and the line of the export itself.</returns>
    public static IReadOnlyList<LoggedDeclaration> Declarations(IEnumerable<ExportLogEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var order = new List<string>();
        var last = new Dictionary<string, LoggedDeclaration>(StringComparer.Ordinal);
        var index = 0;
        foreach (var entry in entries)
        {
            var key = entry.OperationId.Length == 0 ? $"#{index}" : $"{entry.OperationId}|{entry.FileName}";
            index++;
            if (!last.TryGetValue(key, out var known))
            {
                order.Add(key);
            }

            // A line that clears an export carries the time and the user of the clearing: the line before it says who exported and when.
            var clears = entry.Status is ExportLogStatus.ResolvedImported or ExportLogStatus.ResolvedNotImported;
            last[key] = new LoggedDeclaration(entry, clears && known is not null ? known.Export : entry);
        }

        return [.. order.Select(key => last[key])];
    }

    /// <summary>Gets whether a declaration in this state counts as declared: the customs software has it (or may have it, if published).</summary>
    /// <param name="status">The state.</param>
    /// <returns><see langword="true"/> for a published declaration and one cleared by hand as imported.</returns>
    public static bool CountsAsExported(ExportLogStatus status) =>
        status is ExportLogStatus.Published or ExportLogStatus.ResolvedImported;

    /// <summary>Gets whether the declaration names one of the invoice numbers (case ignored).</summary>
    /// <param name="entry">The line.</param>
    /// <param name="invoiceNumbers">The invoice numbers.</param>
    /// <returns><see langword="true"/> if one of the numbers is in the line.</returns>
    public static bool Names(ExportLogEntry entry, IEnumerable<string> invoiceNumbers)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.InvoiceNumbers.Any(number => invoiceNumbers.Contains(number, StringComparer.OrdinalIgnoreCase));
    }
}
