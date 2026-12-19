using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.Currency;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Validation;

/// <summary>Checks the sums, weights and package count of one declaration against the printed totals.</summary>
internal static class TotalsRules
{
    public static void Check(Declaration declaration, Tenant tenant, GlobalSettings global, ManualEntries manual, EuroConverter converter, Findings findings)
    {
        var items = declaration.Items.ToList();

        // The limit is on the items of the declaration: lines with a value grouped by commodity code, origin and federal state,
        // as the declaration groups them; lines without a value join their main item.
        var customsItems = items
            .Where(item => item.Value is { Amount: > 0m } && item.HsCode is not null && item.Origin is not null)
            .Select(item => (item.HsCode!.Value, item.Origin!.Value, item.Origin.Value == "DE" ? item.FederalStateOfOrigin?.Value : null))
            .Distinct()
            .Count();
        if (customsItems > global.Limits.MaxDeclarationItems)
        {
            findings.Add(InvoiceIssues.TooManyItems, declaration.Carrier, InvoiceFieldNames.Items, customsItems, global.Limits.MaxDeclarationItems);
        }

        // Freight given by hand is on the first invoice already (see ManualFreight); a differing printed freight is a contradiction.
        var printedFreight = declaration.Invoices.Sum(extracted => extracted.Invoice.Freight?.Amount ?? 0m);
        if (manual.Freight is { } enteredFreight && enteredFreight != printedFreight)
        {
            findings.Add(InvoiceIssues.FreightDiffersFromEntry, declaration.Carrier, InvoiceFieldNames.Freight, enteredFreight, printedFreight);
        }

        CheckValues(declaration, items, tenant, converter, findings);
        var gross = CheckWeights(declaration, items, tenant, findings);
        CheckLoadCarriers(declaration, gross, manual, findings);
        if (declaration.Invoices.Sum(extracted => extracted.Invoice.Packages ?? 0) <= 0 && !manual.HasPackages)
        {
            findings.Add(InvoiceIssues.PackagesMissing, declaration.Carrier, InvoiceFieldNames.Packages);
        }

        CheckSimplified(declaration, tenant, global, manual, converter, findings);
    }

    /// <summary>Returns the value of the declaration in euros: items plus freight, each converted with the rate of its currency.</summary>
    /// <param name="declaration">The declaration.</param>
    /// <param name="converter">Converts foreign currencies.</param>
    /// <returns>The sum, or <see langword="null"/> if a currency has no rate.</returns>
    public static decimal? ValueInEuro(Declaration declaration, EuroConverter converter)
    {
        var sum = 0m;
        foreach (var amount in declaration.Items.Select(item => item.Value).Concat(declaration.Invoices.Select(extracted => extracted.Invoice.Freight)))
        {
            if (amount is null)
            {
                continue;
            }

            if (converter.TryToEuro(amount) is not { } euro)
            {
                return null;
            }

            sum += euro;
        }

        return sum;
    }

    /// <summary>
    /// Returns the value of the originating goods of the declaration in euros (<see cref="OriginGoods"/>): the items only, without freight.
    /// The value limit of the preference statement without authorisation is measured on it.
    /// </summary>
    /// <param name="declaration">The declaration.</param>
    /// <param name="converter">Converts foreign currencies.</param>
    /// <param name="global">The global settings with the EU member states.</param>
    /// <returns>The sum, or <see langword="null"/> if a currency has no rate.</returns>
    public static decimal? OriginValueInEuro(Declaration declaration, EuroConverter converter, GlobalSettings global)
    {
        var sum = 0m;
        foreach (var item in declaration.Items.Where(item => item.Value is not null && OriginGoods.IsOriginating(item, global)))
        {
            if (converter.TryToEuro(item.Value!) is not { } euro)
            {
                return null;
            }

            sum += euro;
        }

        return sum;
    }

    /// <summary>Returns the value of the declaration: items plus freight.</summary>
    /// <param name="declaration">The declaration.</param>
    /// <returns>The sum; the currencies are not compared here.</returns>
    public static decimal Value(Declaration declaration) =>
        declaration.Items.Sum(item => item.Value?.Amount ?? 0m) + declaration.Invoices.Sum(extracted => extracted.Invoice.Freight?.Amount ?? 0m);

    private static void CheckValues(Declaration declaration, IReadOnlyList<LineItem> items, Tenant tenant, EuroConverter converter, Findings findings)
    {
        var printed = declaration.Invoices.Sum(extracted => extracted.Invoice.TotalValue?.Amount ?? 0m);
        if (printed <= 0m)
        {
            // Without a printed control value the sums cannot be compared; the user has to confirm the invoice on purpose.
            findings.Add(InvoiceIssues.TotalValueMissing, declaration.Carrier, InvoiceFieldNames.TotalValue);
        }

        var currencies = items.Select(item => item.Value?.Currency)
            .Concat(declaration.Invoices.Select(extracted => extracted.Invoice.Freight?.Currency))
            .Concat(declaration.Invoices.Select(extracted => extracted.Invoice.TotalValue?.Currency))
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (currencies.Count > 1)
        {
            findings.Add(InvoiceIssues.CurrenciesMixed, declaration.Carrier, InvoiceFieldNames.TotalValue);
            return;
        }

        if (printed <= 0m)
        {
            return;
        }

        var sum = Value(declaration);
        // The tolerance is an amount in euros; the difference is in the currency of the invoice. Without a rate the check is skipped
        // (INV044 reports the missing rate).
        var difference = converter.TryToEuro(currencies.FirstOrDefault(), Math.Abs(sum - printed));
        if (difference > tenant.Rules.ValueToleranceEur)
        {
            findings.Add(InvoiceIssues.ValueSumDiffers, declaration.Carrier, InvoiceFieldNames.TotalValue, sum, printed, currencies.FirstOrDefault() ?? "EUR");
        }
    }

    /// <summary>Compares the weight sums and returns the gross mass the declaration works with.</summary>
    private static decimal CheckWeights(Declaration declaration, IReadOnlyList<LineItem> items, Tenant tenant, Findings findings)
    {
        var tolerance = tenant.Rules.WeightTolerancePercent;
        var carrier = declaration.Carrier;
        var netSum = items.Sum(item => item.NetMass?.Kilograms ?? 0m);
        var grossSum = items.Sum(item => item.GrossMass?.Kilograms ?? 0m);
        var netPrinted = declaration.Invoices.Sum(extracted => extracted.Invoice.TotalNetMass?.Kilograms ?? 0m);
        var grossPrinted = declaration.Invoices.Sum(extracted => extracted.Invoice.TotalGrossMass?.Kilograms ?? 0m);

        if (netPrinted > 0m)
        {
            if (Differs(netSum, netPrinted, tolerance))
            {
                findings.Add(InvoiceIssues.NetMassSumDiffers, carrier, InvoiceFieldNames.TotalNetMass, netSum, netPrinted);
            }
        }
        else if (netSum > 0m)
        {
            findings.Add(InvoiceIssues.NetMassTotalComputed, carrier, InvoiceFieldNames.TotalNetMass, netSum);
        }

        if (grossPrinted > 0m)
        {
            if (grossSum > 0m && Differs(grossSum, grossPrinted, tolerance))
            {
                findings.Add(InvoiceIssues.GrossMassSumDiffers, carrier, InvoiceFieldNames.TotalGrossMass, grossSum, grossPrinted);
            }

            return grossPrinted;
        }

        if (grossSum > 0m)
        {
            findings.Add(InvoiceIssues.GrossMassTotalComputed, carrier, InvoiceFieldNames.TotalGrossMass, grossSum);
        }

        return grossSum;
    }

    private static void CheckLoadCarriers(Declaration declaration, decimal gross, ManualEntries manual, Findings findings)
    {
        var withCarriers = declaration.Invoices.Sum(extracted => extracted.Invoice.GrossMassIncludingLoadCarriers?.Kilograms ?? 0m);
        if (withCarriers <= 0m)
        {
            // With load carriers given by hand the declaration computes the mass: goods plus carriers at the tenant's weight.
            if (manual.HasLoadCarriers)
            {
                return;
            }

            findings.Add(InvoiceIssues.GrossMassWithLoadCarriersMissing, declaration.Carrier, InvoiceFieldNames.GrossMassIncludingLoadCarriers);
        }
        else if (gross > 0m && withCarriers < gross)
        {
            findings.Add(InvoiceIssues.GrossMassWithLoadCarriersTooSmall, declaration.Carrier, InvoiceFieldNames.GrossMassIncludingLoadCarriers, withCarriers, gross);
        }
    }

    // The limits are in euros and on the gross mass that the declaration will carry (load carriers given by hand included).
    // Without a rate the value in euros is unknown and no hint is given.
    private static void CheckSimplified(Declaration declaration, Tenant tenant, GlobalSettings global, ManualEntries manual, EuroConverter converter, Findings findings)
    {
        var value = ValueInEuro(declaration, converter);
        var mass = GrossMassRule.For([.. declaration.Invoices.Select(extracted => extracted.Invoice)], tenant, manual.LoadCarriers ?? 0);
        if (value > 0m && mass > 0m
            && value <= global.Limits.SimplifiedProcedureMaxValueEur
            && mass <= global.Limits.SimplifiedProcedureMaxGrossKg)
        {
            findings.Add(InvoiceIssues.SimplifiedProcedurePossible, declaration.Carrier, InvoiceFieldNames.TotalValue);
        }
    }

    private static bool Differs(decimal sum, decimal printed, decimal tolerancePercent) =>
        Math.Abs(sum - printed) / printed * 100m > tolerancePercent;
}
