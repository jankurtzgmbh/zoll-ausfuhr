using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.Declarations;

/// <summary>Findings when an export declaration is put together from invoices, tenant settings and the user's export data (specification 7).</summary>
public static class DeclarationIssues
{
    /// <summary>There is nothing to declare: no invoice, or no item with a value.</summary>
    public static readonly IssueDefinition NothingToDeclare = new("EXP001", Severity.Error, "Validation_DeclarationNothingToDeclare");

    /// <summary>The consignee has no country, or the invoices of one declaration have different destination countries.</summary>
    public static readonly IssueDefinition DestinationUnclear = new("EXP002", Severity.Error, "Validation_DeclarationDestinationUnclear");

    /// <summary>The destination is an EU member state or has no valid exit customs office.</summary>
    public static readonly IssueDefinition ExitCustomsOfficeUnavailable = new("EXP003", Severity.Error, "Validation_DeclarationExitCustomsOfficeUnavailable");

    /// <summary>The chosen goods location does not exist, or the tenant has none with a valid customs office.</summary>
    public static readonly IssueDefinition GoodsLocationUnavailable = new("EXP004", Severity.Error, "Validation_DeclarationGoodsLocationUnavailable");

    /// <summary>An item with a value lacks commodity code, country of origin or (for German goods) the federal state.</summary>
    public static readonly IssueDefinition ItemIncomplete = new("EXP005", Severity.Error, "Validation_DeclarationItemIncomplete");

    /// <summary>The number of packages is missing or not positive.</summary>
    public static readonly IssueDefinition PackagesMissing = new("EXP006", Severity.Error, "Validation_DeclarationPackagesMissing");

    /// <summary>The gross mass cannot be determined: it is neither printed nor derivable from the items.</summary>
    public static readonly IssueDefinition GrossMassUnknown = new("EXP007", Severity.Error, "Validation_DeclarationGrossMassUnknown");

    /// <summary>The declaration has more items than the target format allows.</summary>
    public static readonly IssueDefinition TooManyItems = new("EXP008", Severity.Error, "Validation_DeclarationTooManyItems");

    /// <summary>A line without a value belongs to no item with a value; its net mass is not declared.</summary>
    public static readonly IssueDefinition ZeroValueLineWithoutMainItem = new("EXP009", Severity.Warning, "Validation_DeclarationZeroValueLineWithoutMainItem");

    /// <summary>The invoices of the declaration use more than one currency.</summary>
    public static readonly IssueDefinition CurrenciesMixed = new("EXP010", Severity.Error, "Validation_DeclarationCurrenciesMixed");

    /// <summary>The consignee, Incoterm or place of delivery needed for the declaration is missing.</summary>
    public static readonly IssueDefinition HeaderIncomplete = new("EXP011", Severity.Error, "Validation_DeclarationHeaderIncomplete");

    /// <summary>The invoices of one declaration name a different consignee, Incoterm or place of delivery than the first invoice. The declaration has one header, so it is not built (provisional decision, to be confirmed by the customs officer).</summary>
    public static readonly IssueDefinition PartiesDiffer = new("EXP012", Severity.Error, "Validation_DeclarationPartiesDiffer");

    /// <summary>The invoices are in a foreign currency for which the declaration has no customs exchange rate, so the statistical value in euros is unknown.</summary>
    public static readonly IssueDefinition ExchangeRateMissing = new("EXP014", Severity.Error, "Validation_DeclarationExchangeRateMissing");

    /// <summary>A line has a negative value; it would drop out of the declaration although it counts in the invoice total.</summary>
    public static readonly IssueDefinition ValueNegative = new("EXP015", Severity.Error, "Validation_DeclarationValueNegative");

    /// <summary>The gross mass of the declaration is smaller than the sum of the net masses of its items.</summary>
    public static readonly IssueDefinition GrossMassBelowNetMass = new("EXP016", Severity.Error, "Validation_DeclarationGrossMassBelowNetMass");

    /// <summary>The packages given by hand differ from the packages the invoices print; the corrected invoice would show other packages than the declaration.</summary>
    public static readonly IssueDefinition PackagesDiffer = new("EXP017", Severity.Error, "Validation_DeclarationPackagesDiffer");
}
