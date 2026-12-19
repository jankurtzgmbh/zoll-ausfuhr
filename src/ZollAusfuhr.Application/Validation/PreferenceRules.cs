using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.Currency;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Validation;

/// <summary>
/// Checks origin and preference marks against the preference statement that applies (specification 6, 8). Without
/// a statement neither warning is raised, as in the previous solution.
/// </summary>
internal static class PreferenceRules
{
    public static void Check(Declaration declaration, Tenant tenant, GlobalSettings global, EuroConverter converter, Findings findings)
    {
        // The threshold is in euros. Without a rate (reported as INV044) the value is unknown and the threshold is not checked.
        var value = TotalsRules.ValueInEuro(declaration, converter);
        for (var position = 0; position < declaration.Indices.Count; position++)
        {
            var index = declaration.Indices[position];
            var extracted = declaration.Invoices[position];
            var country = HeaderRules.Consignee(extracted.Invoice, tenant).Address?.Country;
            if (country is null)
            {
                continue;
            }

            var applies = StatementApplies(extracted, country.Value, value, tenant, index, findings);
            if (applies)
            {
                CheckItems(extracted.Invoice, index, global, findings);
            }
        }
    }

    /// <summary>
    /// Returns whether the value of a declaration is above the threshold of the statement without authorisation, so that a movement
    /// certificate replaces the statement (specification 8). The check, the correction plan and the export log use this one rule.
    /// </summary>
    /// <param name="mode">The preference mode of the destination country.</param>
    /// <param name="valueInEuro">The value of the declaration in euros; <see langword="null"/> if unknown (no rate).</param>
    /// <param name="tenant">The tenant with the threshold.</param>
    /// <returns><see langword="true"/> if the threshold applies and is exceeded.</returns>
    internal static bool AboveThreshold(PreferenceMode mode, decimal? valueInEuro, Tenant tenant) =>
        mode == PreferenceMode.WithoutAuthorisation && tenant.Preference.ValueThresholdEur is > 0m && valueInEuro > tenant.Preference.ValueThresholdEur;

    /// <summary>Returns the preference mode that applies to a declaration: the mode of the country, or a movement certificate above the threshold.</summary>
    /// <param name="mode">The preference mode of the destination country.</param>
    /// <param name="valueInEuro">The value of the declaration in euros; <see langword="null"/> if unknown.</param>
    /// <param name="tenant">The tenant with the threshold.</param>
    /// <returns>The mode in effect.</returns>
    internal static PreferenceMode Effective(PreferenceMode mode, decimal? valueInEuro, Tenant tenant) =>
        AboveThreshold(mode, valueInEuro, tenant) ? PreferenceMode.MovementCertificate : mode;

    private static bool StatementApplies(ExtractedInvoice extracted, string country, decimal? value, Tenant tenant, int index, Findings findings)
    {
        var (mode, _, _) = PreferenceStatementDefaults.For(tenant, country);
        var printed = extracted.PrintedPreferenceStatement is not null;
        var threshold = tenant.Preference.ValueThresholdEur;
        if (AboveThreshold(mode, value, tenant))
        {
            // Above the threshold the statement is replaced by a movement certificate (specification 8).
            findings.Add(InvoiceIssues.PreferenceAboveThreshold, index, InvoiceFieldNames.PreferenceStatement, value!.Value, threshold!.Value);
            if (printed)
            {
                findings.Add(InvoiceIssues.PreferenceStatementWillBeRemoved, index, InvoiceFieldNames.PreferenceStatement);
            }

            return false;
        }

        var applies = PreferenceSettings.RequiresStatement(mode);
        if (applies && !printed)
        {
            findings.Add(InvoiceIssues.PreferenceStatementNotPrinted, index, InvoiceFieldNames.PreferenceStatement);
        }

        return applies || printed;
    }

    private static void CheckItems(Invoice invoice, int index, GlobalSettings global, Findings findings)
    {
        for (var item = 0; item < invoice.Items.Count; item++)
        {
            var row = invoice.Items[item];
            if (row.Origin is null || row.Value is not { Amount: > 0m } || global.IsEuMember(row.Origin))
            {
                continue;
            }

            var field = InvoiceFieldNames.Item(item, InvoiceFieldNames.PreferenceMark);
            switch (row.PreferenceMark)
            {
                case PreferenceMark.Preferential:
                    findings.Add(InvoiceIssues.PreferentialMarkWithNonEuOrigin, index, field, row.Position, row.Origin.Value);
                    break;
                case PreferenceMark.Unspecified:
                    findings.Add(InvoiceIssues.NonEuOriginWithoutMark, index, field, row.Position, row.Origin.Value);
                    break;
                case PreferenceMark.NonPreferential:
                    break;
            }
        }
    }
}
