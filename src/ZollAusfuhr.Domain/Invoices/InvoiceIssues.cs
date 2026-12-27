using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.Invoices;

/// <summary>Findings about the data of an invoice (specification 6, 8).</summary>
public static class InvoiceIssues
{
    /// <summary>The delivery note number was not found; the field stays empty.</summary>
    public static readonly IssueDefinition DeliveryNoteMissing = new("INV001", Severity.Warning, "Validation_InvoiceDeliveryNoteMissing");

    /// <summary>The invoice number is longer than the reference number of the declaration allows.</summary>
    public static readonly IssueDefinition InvoiceNumberTooLong = new("INV002", Severity.Error, "Validation_InvoiceInvoiceNumberTooLong");

    /// <summary>The name of the consignee is missing.</summary>
    public static readonly IssueDefinition ConsigneeNameMissing = new("INV003", Severity.Error, "Validation_InvoiceConsigneeNameMissing");

    /// <summary>The street of the consignee is missing.</summary>
    public static readonly IssueDefinition ConsigneeStreetMissing = new("INV004", Severity.Error, "Validation_InvoiceConsigneeStreetMissing");

    /// <summary>The postal code of the consignee is missing.</summary>
    public static readonly IssueDefinition ConsigneePostalCodeMissing = new("INV005", Severity.Error, "Validation_InvoiceConsigneePostalCodeMissing");

    /// <summary>The city of the consignee is missing.</summary>
    public static readonly IssueDefinition ConsigneeCityMissing = new("INV006", Severity.Error, "Validation_InvoiceConsigneeCityMissing");

    /// <summary>The destination country is missing.</summary>
    public static readonly IssueDefinition DestinationMissing = new("INV007", Severity.Error, "Validation_InvoiceDestinationMissing");

    /// <summary>The destination country is an EU member state; no export declaration is needed.</summary>
    public static readonly IssueDefinition DestinationIsEuMember = new("INV008", Severity.Error, "Validation_InvoiceDestinationIsEuMember");

    /// <summary>No exit customs office is configured for the destination country.</summary>
    public static readonly IssueDefinition ExitCustomsOfficeMissing = new("INV009", Severity.Error, "Validation_InvoiceExitCustomsOfficeMissing");

    /// <summary>The invoice shows no Incoterm; the fallback of the tenant is used.</summary>
    public static readonly IssueDefinition IncotermFallbackUsed = new("INV010", Severity.Info, "Validation_InvoiceIncotermFallbackUsed");

    /// <summary>The place named with the Incoterm is missing and neither the invoice nor an address block provides one.</summary>
    public static readonly IssueDefinition IncotermPlaceMissing = new("INV011", Severity.Error, "Validation_InvoiceIncotermPlaceMissing");

    /// <summary>The invoice has no items.</summary>
    public static readonly IssueDefinition NoItems = new("INV012", Severity.Error, "Validation_InvoiceNoItems");

    /// <summary>The gross mass including load carriers is missing.</summary>
    public static readonly IssueDefinition GrossMassWithLoadCarriersMissing = new("INV013", Severity.Error, "Validation_InvoiceGrossMassWithLoadCarriersMissing");

    /// <summary>The gross mass including load carriers is smaller than the gross mass of the goods.</summary>
    public static readonly IssueDefinition GrossMassWithLoadCarriersTooSmall = new("INV014", Severity.Warning, "Validation_InvoiceGrossMassWithLoadCarriersTooSmall");

    /// <summary>The number of packages is missing.</summary>
    public static readonly IssueDefinition PackagesMissing = new("INV015", Severity.Error, "Validation_InvoicePackagesMissing");

    /// <summary>The freight costs are negative.</summary>
    public static readonly IssueDefinition FreightNegative = new("INV016", Severity.Error, "Validation_InvoiceFreightNegative");

    /// <summary>The commodity code of an item is missing.</summary>
    public static readonly IssueDefinition HsCodeMissing = new("INV017", Severity.Error, "Validation_InvoiceHsCodeMissing");

    /// <summary>The country of origin of an item is missing.</summary>
    public static readonly IssueDefinition OriginMissing = new("INV018", Severity.Error, "Validation_InvoiceOriginMissing");

    /// <summary>An item of German origin has no federal state of origin.</summary>
    public static readonly IssueDefinition FederalStateMissing = new("INV019", Severity.Error, "Validation_InvoiceFederalStateMissing");

    /// <summary>The quantity of an item is missing or zero.</summary>
    public static readonly IssueDefinition QuantityMissing = new("INV020", Severity.Error, "Validation_InvoiceQuantityMissing");

    /// <summary>The net mass of an item is missing or zero.</summary>
    public static readonly IssueDefinition NetMassMissing = new("INV021", Severity.Error, "Validation_InvoiceNetMassMissing");

    /// <summary>The description of an item is missing.</summary>
    public static readonly IssueDefinition DescriptionMissing = new("INV022", Severity.Error, "Validation_InvoiceDescriptionMissing");

    /// <summary>The value of an item is missing or zero.</summary>
    public static readonly IssueDefinition ValueMissing = new("INV023", Severity.Error, "Validation_InvoiceValueMissing");

    /// <summary>An item with value zero belongs to the main item of the same position and is declared with it.</summary>
    public static readonly IssueDefinition ZeroValueLine = new("INV024", Severity.Info, "Validation_InvoiceZeroValueLine");

    /// <summary>The net mass of an item is larger than its gross mass.</summary>
    public static readonly IssueDefinition NetMassAboveGross = new("INV025", Severity.Warning, "Validation_InvoiceNetMassAboveGross");

    /// <summary>The sum of the items and the freight differs from the printed total value by more than the tolerance.</summary>
    public static readonly IssueDefinition ValueSumDiffers = new("INV026", Severity.Warning, "Validation_InvoiceValueSumDiffers");

    /// <summary>The sum of the net masses differs from the printed total by more than the tolerance.</summary>
    public static readonly IssueDefinition NetMassSumDiffers = new("INV027", Severity.Warning, "Validation_InvoiceNetMassSumDiffers");

    /// <summary>The sum of the gross masses differs from the printed total by more than the tolerance.</summary>
    public static readonly IssueDefinition GrossMassSumDiffers = new("INV028", Severity.Warning, "Validation_InvoiceGrossMassSumDiffers");

    /// <summary>Items, freight and total are not in one currency; the sums are not compared.</summary>
    public static readonly IssueDefinition CurrenciesMixed = new("INV029", Severity.Warning, "Validation_InvoiceCurrenciesMixed");

    /// <summary>The printed gross mass total is missing or zero; it is calculated from the items.</summary>
    public static readonly IssueDefinition GrossMassTotalComputed = new("INV030", Severity.Info, "Validation_InvoiceGrossMassTotalComputed");

    /// <summary>The printed net mass total is missing or zero; it is calculated from the items.</summary>
    public static readonly IssueDefinition NetMassTotalComputed = new("INV031", Severity.Info, "Validation_InvoiceNetMassTotalComputed");

    /// <summary>An item of non-EU origin is not marked as non-preferential although a preference statement applies.</summary>
    public static readonly IssueDefinition NonEuOriginWithoutMark = new("INV032", Severity.Warning, "Validation_InvoiceNonEuOriginWithoutMark");

    /// <summary>An item of non-EU origin is marked as preferential although a preference statement applies.</summary>
    public static readonly IssueDefinition PreferentialMarkWithNonEuOrigin = new("INV033", Severity.Warning, "Validation_InvoicePreferentialMarkWithNonEuOrigin");

    /// <summary>A preference statement applies but the invoice does not print one; it is added when the invoice is corrected.</summary>
    public static readonly IssueDefinition PreferenceStatementNotPrinted = new("INV034", Severity.Info, "Validation_InvoicePreferenceStatementNotPrinted");

    /// <summary>The value of the originating goods exceeds the threshold for the statement without authorisation; the configured mode of the destination applies instead (REX statement or movement certificate).</summary>
    public static readonly IssueDefinition PreferenceAboveThreshold = new("INV035", Severity.Warning, "Validation_InvoicePreferenceAboveThreshold");

    /// <summary>The invoice prints a preference statement that is removed when the invoice is corrected.</summary>
    public static readonly IssueDefinition PreferenceStatementWillBeRemoved = new("INV036", Severity.Info, "Validation_InvoicePreferenceStatementWillBeRemoved");

    /// <summary>Importer and delivery address are in different countries.</summary>
    public static readonly IssueDefinition CountriesDiffer = new("INV037", Severity.Warning, "Validation_InvoiceCountriesDiffer");

    /// <summary>Value and gross mass are small enough for a simplified procedure.</summary>
    public static readonly IssueDefinition SimplifiedProcedurePossible = new("INV038", Severity.Info, "Validation_InvoiceSimplifiedProcedurePossible");

    /// <summary>The invoice number occurs more than once in the document.</summary>
    public static readonly IssueDefinition DuplicateInvoiceNumber = new("INV039", Severity.Warning, "Validation_InvoiceDuplicateInvoiceNumber");

    /// <summary>The declaration has more items than the target format allows.</summary>
    public static readonly IssueDefinition TooManyItems = new("INV040", Severity.Error, "Validation_InvoiceTooManyItems");

    /// <summary>The commodity code printed for an item differs from the one remembered for its item number.</summary>
    public static readonly IssueDefinition HsCodeDiffersFromMemory = new("INV041", Severity.Info, "Validation_InvoiceHsCodeDiffersFromMemory");

    /// <summary>The country of origin printed for an item differs from the one remembered for its item number.</summary>
    public static readonly IssueDefinition OriginDiffersFromMemory = new("INV042", Severity.Info, "Validation_InvoiceOriginDiffersFromMemory");

    /// <summary>The printed total value is missing or zero; the sum of the items and the freight cannot be compared with it.</summary>
    public static readonly IssueDefinition TotalValueMissing = new("INV043", Severity.Warning, "Validation_InvoiceTotalValueMissing");

    /// <summary>The invoice is in a foreign currency for which no customs exchange rate is available (no connection, or the currency is not published); the value in euros cannot be determined.</summary>
    public static readonly IssueDefinition ExchangeRateMissing = new("INV044", Severity.Error, "Validation_InvoiceExchangeRateMissing");

    /// <summary>The value of an item is negative (a discount or credit line); such lines do not occur in an export invoice and are not declared.</summary>
    public static readonly IssueDefinition ValueNegative = new("INV045", Severity.Error, "Validation_InvoiceValueNegative");

    /// <summary>The freight costs given by hand differ from the freight printed on the invoice; the invoice keeps its printed freight, so invoice and declaration would disagree.</summary>
    public static readonly IssueDefinition FreightDiffersFromEntry = new("INV046", Severity.Error, "Validation_InvoiceFreightDiffersFromEntry");

    /// <summary>The net mass given by hand for an item row differs from the one the invoice prints on that row; the row keeps its printed net mass.</summary>
    public static readonly IssueDefinition NetMassDiffersFromEntry = new("INV047", Severity.Error, "Validation_InvoiceNetMassDiffersFromEntry");

    /// <summary>A net mass was given by hand for a position that no invoice of the document has.</summary>
    public static readonly IssueDefinition NetMassEntryWithoutItem = new("INV048", Severity.Error, "Validation_InvoiceNetMassEntryWithoutItem");

    /// <summary>The document has neither a letterhead nor a marker text of the tenant; the invoice may belong to another tenant.</summary>
    public static readonly IssueDefinition TenantMarkerNotFound = new("INV049", Severity.Warning, "Validation_InvoiceTenantMarkerNotFound");

    /// <summary>No preference applies to the declaration, but the invoice prints a preference statement, which stays on it.</summary>
    public static readonly IssueDefinition PreferenceStatementWithoutPreference = new("INV050", Severity.Warning, "Validation_InvoicePreferenceStatementWithoutPreference");
}
