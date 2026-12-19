using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.Layouts;

/// <summary>Validation issues of layout profiles (codes LAY*).</summary>
public static class LayoutIssues
{
    /// <summary>LAY001: the display name is missing.</summary>
    public static readonly IssueDefinition DisplayNameMissing = new("LAY001", Severity.Error, "Validation_LayoutDisplayNameMissing");

    /// <summary>LAY002: a required pattern is missing.</summary>
    public static readonly IssueDefinition PatternMissing = new("LAY002", Severity.Error, "Validation_LayoutPatternMissing");

    /// <summary>LAY003: a pattern is not a valid regular expression.</summary>
    public static readonly IssueDefinition PatternInvalid = new("LAY003", Severity.Error, "Validation_LayoutPatternInvalid");

    /// <summary>LAY004: a pattern lacks a required named group.</summary>
    public static readonly IssueDefinition PatternGroupMissing = new("LAY004", Severity.Error, "Validation_LayoutPatternGroupMissing");

    /// <summary>LAY005: a pattern is longer than allowed.</summary>
    public static readonly IssueDefinition PatternTooLong = new("LAY005", Severity.Error, "Validation_LayoutPatternTooLong");

    /// <summary>LAY006: a pattern takes too long on test input (threat T5).</summary>
    public static readonly IssueDefinition PatternTooSlow = new("LAY006", Severity.Error, "Validation_LayoutPatternTooSlow");

    /// <summary>LAY007: no rule reads the invoice number.</summary>
    public static readonly IssueDefinition InvoiceNumberRuleMissing = new("LAY007", Severity.Error, "Validation_LayoutInvoiceNumberRuleMissing");

    /// <summary>LAY008: a header field has more than one rule.</summary>
    public static readonly IssueDefinition HeaderFieldDuplicate = new("LAY008", Severity.Error, "Validation_LayoutHeaderFieldDuplicate");

    /// <summary>LAY009: a position or line limit is not positive.</summary>
    public static readonly IssueDefinition LimitNotPositive = new("LAY009", Severity.Error, "Validation_LayoutLimitNotPositive");

    /// <summary>LAY010: the date format is missing or invalid.</summary>
    public static readonly IssueDefinition DateFormatInvalid = new("LAY010", Severity.Error, "Validation_LayoutDateFormatInvalid");

    /// <summary>LAY011: the profile has no fingerprint texts, so it cannot be chosen automatically.</summary>
    public static readonly IssueDefinition FingerprintMissing = new("LAY011", Severity.Warning, "Validation_LayoutFingerprintMissing");

    /// <summary>LAY012: the preference marks are missing or identical.</summary>
    public static readonly IssueDefinition PreferenceMarksInvalid = new("LAY012", Severity.Error, "Validation_LayoutPreferenceMarksInvalid");

    /// <summary>LAY013: a text contains control characters.</summary>
    public static readonly IssueDefinition TextContainsControlCharacters = new("LAY013", Severity.Error, "Validation_LayoutTextContainsControlCharacters");

    /// <summary>LAY014: the default currency is not a three-letter ISO 4217 code.</summary>
    public static readonly IssueDefinition DefaultCurrencyInvalid = new("LAY014", Severity.Error, "Validation_LayoutDefaultCurrencyInvalid");
}
