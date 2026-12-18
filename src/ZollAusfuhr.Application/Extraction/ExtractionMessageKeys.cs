namespace ZollAusfuhr.Application.Extraction;

/// <summary>Resource keys of the messages for failed extractions.</summary>
public static class ExtractionMessageKeys
{
    /// <summary>No invoice starts in the document. Argument: profile name.</summary>
    public const string NoInvoiceFound = "Extraction_NoInvoiceFound";

    /// <summary>A pattern of the profile or of the tenant is not a valid regular expression. Argument: profile name.</summary>
    public const string PatternInvalid = "Extraction_PatternInvalid";

    /// <summary>A pattern took too long on a line of the document. Argument: profile name.</summary>
    public const string PatternTimeout = "Extraction_PatternTimeout";

    /// <summary>No layout profile of the tenant fits the document. Argument: tenant ID.</summary>
    public const string NoLayoutMatches = "Extraction_NoLayoutMatches";

    /// <summary>A layout profile of the tenant has errors. Argument: profile name.</summary>
    public const string LayoutInvalid = "Extraction_LayoutInvalid";
}
