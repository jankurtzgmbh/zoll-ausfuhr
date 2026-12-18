using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.Layouts;

/// <summary>Findings raised while reading an invoice from a document with a layout profile.</summary>
public static class ExtractionIssues
{
    /// <summary>A text was found at the place of a value but is not a valid value.</summary>
    public static readonly IssueDefinition ValueUnreadable = new("EXT001", Severity.Warning, "Validation_ExtractionValueUnreadable");

    /// <summary>An invoice starts on a page but its number was not found.</summary>
    public static readonly IssueDefinition InvoiceNumberMissing = new("EXT002", Severity.Error, "Validation_ExtractionInvoiceNumberMissing");

    /// <summary>A line inside the item table matches no rule of the profile.</summary>
    public static readonly IssueDefinition TableLineNotUnderstood = new("EXT003", Severity.Warning, "Validation_ExtractionTableLineNotUnderstood");

    /// <summary>The printed origin is not a known country or federal state.</summary>
    public static readonly IssueDefinition OriginUnknown = new("EXT004", Severity.Warning, "Validation_ExtractionOriginUnknown");

    /// <summary>An address has no line with country, postal code and city.</summary>
    public static readonly IssueDefinition AddressIncomplete = new("EXT005", Severity.Warning, "Validation_ExtractionAddressIncomplete");
}
