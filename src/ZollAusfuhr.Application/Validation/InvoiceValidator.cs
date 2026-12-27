using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.Currency;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.Items;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Validation;

/// <summary>
/// Checks the invoices read from a document for completeness and plausibility and derives the status of every
/// invoice. The rules follow the previous solution (1.0.3) and specification 6 and 8; the codes are in
/// <c>docs/validation-codes.md</c>.
/// </summary>
public static class InvoiceValidator
{
    /// <summary>Validates the invoices of a document.</summary>
    /// <param name="document">The invoices and the findings of their extraction.</param>
    /// <param name="tenant">The tenant whose rules apply.</param>
    /// <param name="global">The global settings.</param>
    /// <returns>All findings (extraction and validation) and the status of every invoice.</returns>
    public static InvoiceCheckResult Validate(ExtractedDocument document, Tenant tenant, GlobalSettings global) =>
        Validate(document, tenant, global, ItemMemory.Empty);

    /// <summary>Validates the invoices of a document and proposes missing item data from the item memory of the tenant.</summary>
    /// <param name="document">The invoices as read.</param>
    /// <param name="tenant">The tenant settings.</param>
    /// <param name="global">The global settings.</param>
    /// <param name="memory">The commodity codes and origins remembered for the tenant.</param>
    /// <returns>The findings and the status of every invoice.</returns>
    public static InvoiceCheckResult Validate(ExtractedDocument document, Tenant tenant, GlobalSettings global, ItemMemory memory) =>
        Validate(document, tenant, global, memory, ManualEntries.None);

    /// <summary>Validates the invoices of a document, taking the data the user gives by hand into account.</summary>
    /// <param name="document">The invoices as read.</param>
    /// <param name="tenant">The tenant settings.</param>
    /// <param name="global">The global settings.</param>
    /// <param name="memory">The commodity codes and origins remembered for the tenant.</param>
    /// <param name="manual">Data the user gives by hand; what they cover is not reported as missing.</param>
    /// <returns>The findings and the status of every invoice.</returns>
    public static InvoiceCheckResult Validate(
        ExtractedDocument document, Tenant tenant, GlobalSettings global, ItemMemory memory, ManualEntries manual) =>
        Validate(document, tenant, global, memory, manual, EuroConverter.EuroOnly);

    /// <summary>Validates the invoices of a document; values in a foreign currency are compared in euros with the customs exchange rate.</summary>
    /// <param name="document">The invoices as read.</param>
    /// <param name="tenant">The tenant settings.</param>
    /// <param name="global">The global settings.</param>
    /// <param name="memory">The commodity codes and origins remembered for the tenant.</param>
    /// <param name="manual">Data the user gives by hand; what they cover is not reported as missing.</param>
    /// <param name="converter">Converts foreign currencies to euros; a currency without a rate is reported as <c>INV044</c>.</param>
    /// <param name="text">The text of the document, searched for the marker texts of the tenant (<c>INV049</c>); <see langword="null"/> leaves this check out.</param>
    /// <returns>The findings and the status of every invoice.</returns>
    public static InvoiceCheckResult Validate(
        ExtractedDocument document,
        Tenant tenant,
        GlobalSettings global,
        ItemMemory memory,
        ManualEntries manual,
        EuroConverter converter,
        DocumentText? text = null)
    {
        ArgumentNullException.ThrowIfNull(converter);
        ArgumentNullException.ThrowIfNull(manual);
        ArgumentNullException.ThrowIfNull(memory);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(tenant);
        ArgumentNullException.ThrowIfNull(global);

        var findings = new Findings();
        if (text is not null)
        {
            TenantMarkerRules.Check(document, text, tenant, findings);
        }

        for (var index = 0; index < document.Invoices.Count; index++)
        {
            var invoice = document.Invoices[index].Invoice;
            HeaderRules.Check(invoice, index, tenant, global, manual, findings);
            ItemRules.Check(invoice, index, tenant, memory, findings);
            CurrencyRules.Check(invoice, index, converter, findings);
        }

        ManualItemNetMass.Check(document, manual, findings);
        CheckDuplicateNumbers(document, findings);
        var declarations = Declaration.Split(document, tenant.Rules.ShipmentDeclaration);
        // Packages, load carriers and freight belong to one declaration; for several declarations only the ones given for the invoice
        // of that declaration count (the general ones are ambiguous and the export refuses them).
        foreach (var declaration in declarations)
        {
            var perDeclaration = manual.ForDeclaration(declaration.Invoices[0].Invoice.Number.Value, declarations.Count == 1);
            TotalsRules.Check(declaration, tenant, global, perDeclaration, converter, findings);
            PreferenceRules.Check(declaration, tenant, global, converter, findings);
        }

        var issues = document.Issues.Concat(findings.Issues).ToList();
        return new InvoiceCheckResult(issues, StatusesOf(issues, document.Invoices.Count));
    }

    /// <summary>Derives the status of an invoice from the findings about it.</summary>
    /// <param name="issues">The findings; the ones of other invoices are ignored.</param>
    /// <param name="index">The index of the invoice in the document.</param>
    /// <returns>Errors give <see cref="InvoiceStatus.DataMissing"/>, warnings <see cref="InvoiceStatus.Review"/>.</returns>
    public static InvoiceStatus StatusOf(IEnumerable<ValidationIssue> issues, int index)
    {
        ArgumentNullException.ThrowIfNull(issues);
        var prefix = InvoiceFieldNames.Invoice(index, string.Empty);
        var severity = issues
            .Where(issue => issue.Field.StartsWith(prefix, StringComparison.Ordinal))
            .Select(issue => issue.Severity)
            .DefaultIfEmpty(Severity.Info)
            .Max();
        return severity switch
        {
            Severity.Error => InvoiceStatus.DataMissing,
            Severity.Warning => InvoiceStatus.Review,
            _ => InvoiceStatus.Ready,
        };
    }

    private static List<InvoiceStatus> StatusesOf(IReadOnlyList<ValidationIssue> issues, int count) =>
        [.. Enumerable.Range(0, count).Select(index => StatusOf(issues, index))];

    private static void CheckDuplicateNumbers(ExtractedDocument document, Findings findings)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < document.Invoices.Count; index++)
        {
            var number = document.Invoices[index].Invoice.Number.Value;
            if (!seen.Add(number))
            {
                findings.Add(InvoiceIssues.DuplicateInvoiceNumber, index, InvoiceFieldNames.Number, number);
            }
        }
    }
}
