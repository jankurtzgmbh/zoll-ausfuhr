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
        // The threshold is in euros and counts the originating goods only. Without a rate (reported as INV044) the value is unknown
        // and the threshold is not checked.
        var value = TotalsRules.OriginValueInEuro(declaration, converter, global);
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
    /// Returns whether the value of the originating goods of a declaration is above the threshold of the statement without authorisation
    /// (specification 8). The check, the correction plan and the export log use this one rule.
    /// </summary>
    /// <param name="mode">The preference mode of the destination country.</param>
    /// <param name="valueInEuro">The value of the originating goods in euros; <see langword="null"/> if unknown (no rate).</param>
    /// <param name="tenant">The tenant with the threshold.</param>
    /// <returns><see langword="true"/> if the threshold applies and is exceeded.</returns>
    internal static bool AboveThreshold(PreferenceMode mode, decimal? valueInEuro, Tenant tenant) =>
        mode == PreferenceMode.WithoutAuthorisation && tenant.Preference.ValueThresholdEur is > 0m && valueInEuro > tenant.Preference.ValueThresholdEur;

    /// <summary>
    /// Returns what applies to a declaration to a destination country: the rule of the country or, above the value limit of the statement
    /// without authorisation, what is configured for that country (REX statement or movement certificate).
    /// </summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="country">The ISO code of the destination country.</param>
    /// <param name="valueInEuro">The value of the originating goods in euros; <see langword="null"/> if unknown.</param>
    /// <returns>The preference that applies.</returns>
    internal static ResolvedPreference Resolve(Tenant tenant, string country, decimal? valueInEuro)
    {
        var (mode, language, statement) = PreferenceStatementDefaults.For(tenant, country);
        if (!AboveThreshold(mode, valueInEuro, tenant))
        {
            return new ResolvedPreference(mode, language, statement, false);
        }

        var above = PreferenceStatementDefaults.AboveThreshold(tenant, country);
        return new ResolvedPreference(above.Mode, above.Language, above.Statement, true);
    }

    private static bool StatementApplies(ExtractedInvoice extracted, string country, decimal? value, Tenant tenant, int index, Findings findings)
    {
        var resolved = Resolve(tenant, country, value);
        var printed = extracted.PrintedPreferenceStatement is not null;
        var prints = PreferenceSettings.RequiresStatement(resolved.Mode);
        if (resolved.AboveThreshold)
        {
            findings.Add(
                InvoiceIssues.PreferenceAboveThreshold, index, InvoiceFieldNames.PreferenceStatement,
                value!.Value, tenant.Preference.ValueThresholdEur!.Value, Instead(resolved.Mode));
        }

        if (!prints)
        {
            // A movement certificate replaces the statement, whether the tenant fixed it for the country or the value limit is exceeded
            // (specification 8): a statement that is printed anyway is removed. Without preference it stays, so the user has to look at it.
            if (printed)
            {
                findings.Add(
                    resolved.Mode == PreferenceMode.None ? InvoiceIssues.PreferenceStatementWithoutPreference : InvoiceIssues.PreferenceStatementWillBeRemoved,
                    index,
                    InvoiceFieldNames.PreferenceStatement);
            }

            return printed && resolved.Mode == PreferenceMode.None;
        }

        if (!printed)
        {
            findings.Add(InvoiceIssues.PreferenceStatementNotPrinted, index, InvoiceFieldNames.PreferenceStatement);
        }

        return true;
    }

    private static string Instead(PreferenceMode mode) => mode switch
    {
        PreferenceMode.RegisteredExporter => "die Erklärung des registrierten Ausführers (REX)",
        PreferenceMode.MovementCertificate => "ein Präferenznachweis (EUR.1)",
        _ => "keine Präferenzerklärung",
    };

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

/// <summary>What applies to a declaration with respect to preference.</summary>
/// <param name="Mode">The mode in effect.</param>
/// <param name="Language">The language of the statement.</param>
/// <param name="Statement">The default statement of the mode, or <see langword="null"/> if the mode prints none or no text exists.</param>
/// <param name="AboveThreshold"><see langword="true"/> if the value limit of the statement without authorisation is exceeded.</param>
internal readonly record struct ResolvedPreference(PreferenceMode Mode, string Language, string? Statement, bool AboveThreshold);
