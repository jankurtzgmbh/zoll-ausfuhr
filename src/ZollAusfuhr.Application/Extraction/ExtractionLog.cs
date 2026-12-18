using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Application.Extraction;

/// <summary>Collects the sources and issues of one invoice.</summary>
internal sealed class ExtractionLog(int invoiceIndex)
{
    /// <summary>Moves a field of this log from the path of the invoice to the path of a skipped section.</summary>
    public string Skipped(string field, int section)
    {
        var prefix = InvoiceFieldNames.Invoice(invoiceIndex, string.Empty);
        return field.StartsWith(prefix, StringComparison.Ordinal)
            ? InvoiceFieldNames.SkippedInvoice(section, field[prefix.Length..])
            : field;
    }

    public List<ValueSource> Sources { get; } = [];

    public List<ValidationIssue> Issues { get; } = [];

    public void Add(ValueSource source) => Sources.Add(source);

    public void Issue(IssueDefinition definition, string field, params object[] arguments) =>
        Issues.Add(definition.For(InvoiceFieldNames.Invoice(invoiceIndex, field), arguments));

    /// <summary>Reports a text that is not a valid value; long texts are shortened for the message.</summary>
    public void Unreadable(string field, string text) =>
        Issue(Domain.Layouts.ExtractionIssues.ValueUnreadable, field, Shorten(text));

    public static string Shorten(string text) => text.Length > 60 ? text[..60] + "…" : text;
}
