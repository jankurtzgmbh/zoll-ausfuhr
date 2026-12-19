using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.Currency;
using ZollAusfuhr.Domain.Declarations;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>
/// Puts an export declaration together from the invoices of one declaration, the tenant's settings and what the
/// user confirmed. The rules follow the previous solution (1.0.3); where they differ the difference is noted at
/// the rule. Findings use the codes <c>EXP001</c> and following.
/// </summary>
public static class DeclarationBuilder
{
    private const string Germany = "DE";

    /// <summary>Builds the declaration for the invoices of one shipment.</summary>
    /// <param name="invoices">The invoices that the declaration covers (see <see cref="ShipmentDeclarationMode"/>).</param>
    /// <param name="tenant">The tenant whose settings apply.</param>
    /// <param name="global">The global settings.</param>
    /// <param name="input">What the user confirmed.</param>
    /// <param name="converter">Converts foreign currencies to euros for the statistical value; <see langword="null"/> converts euros only.</param>
    /// <returns>The declaration (only if there is no finding of severity error) and the findings.</returns>
    public static DeclarationBuildResult Build(
        IReadOnlyList<Invoice> invoices, Tenant tenant, GlobalSettings global, ExportInput input, EuroConverter? converter = null)
    {
        converter ??= EuroConverter.EuroOnly;
        ArgumentNullException.ThrowIfNull(invoices);
        ArgumentNullException.ThrowIfNull(tenant);
        ArgumentNullException.ThrowIfNull(global);
        ArgumentNullException.ThrowIfNull(input);

        if (input.PresentationDate is null)
        {
            throw new ArgumentException("The presentation date must be set; the export service proposes one.", nameof(input));
        }

        var issues = new List<ValidationIssue>();
        if (invoices.Count == 0 || !invoices.Any(invoice => invoice.Items.Any(ItemGrouper.HasValue)))
        {
            issues.Add(DeclarationIssues.NothingToDeclare.For("declaration.items"));
            return new DeclarationBuildResult(null, issues);
        }

        for (var invoice = 0; invoice < invoices.Count; invoice++)
        {
            var items = invoices[invoice].Items;
            for (var item = 0; item < items.Count; item++)
            {
                if (items[item].Value is { Amount: < 0m })
                {
                    var field = InvoiceFieldNames.Invoice(invoice, InvoiceFieldNames.Item(item, InvoiceFieldNames.Value));
                    issues.Add(DeclarationIssues.ValueNegative.For(field, items[item].Position));
                }
            }
        }

        var parties = PartyReader.Read(invoices, tenant, global, input, issues);
        var currency = CurrencyOf(invoices, issues);
        if (currency is not null && converter.TryToEuro(currency, 0m) is null)
        {
            issues.Add(DeclarationIssues.ExchangeRateMissing.For("declaration.invoiceValue", currency));
            return new DeclarationBuildResult(null, issues);
        }

        var groups = ItemGrouper.Group(invoices, issues);
        var goods = ReadGoods(invoices, groups, tenant, global, input, issues);
        if (parties is null || goods is null || currency is null || issues.Any(issue => issue.Severity == Severity.Error))
        {
            return new DeclarationBuildResult(null, issues);
        }

        var declaration = Compose(new Context(invoices, tenant, global, input), parties, goods, groups, currency, converter);
        return new DeclarationBuildResult(declaration, issues);
    }

    private static string? CurrencyOf(IReadOnlyList<Invoice> invoices, List<ValidationIssue> issues)
    {
        var currencies = invoices
            .SelectMany(invoice => invoice.Items.Where(ItemGrouper.HasValue).Select(item => item.Value!.Currency).Append(invoice.Freight?.Currency))
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (currencies.Count > 1)
        {
            issues.Add(DeclarationIssues.CurrenciesMixed.For("declaration.invoiceValue"));
            return null;
        }

        return currencies.FirstOrDefault();
    }

    private static Goods? ReadGoods(
        IReadOnlyList<Invoice> invoices,
        IReadOnlyList<ItemGroup> groups,
        Tenant tenant,
        GlobalSettings global,
        ExportInput input,
        List<ValidationIssue> issues)
    {
        if (groups.Count > global.Limits.MaxDeclarationItems)
        {
            issues.Add(DeclarationIssues.TooManyItems.For("declaration.items", groups.Count, global.Limits.MaxDeclarationItems));
        }

        // The invoice keeps the packages it prints (only missing ones are written), so a different number given by hand
        // would make the invoice and the declaration disagree.
        var printedPackages = invoices.Sum(invoice => invoice.Packages ?? 0);
        if (input.Packages is > 0 && printedPackages > 0 && input.Packages != printedPackages)
        {
            issues.Add(DeclarationIssues.PackagesDiffer.For("declaration.packages", input.Packages.Value, printedPackages));
        }

        var packages = input.Packages ?? printedPackages;
        if (packages <= 0)
        {
            issues.Add(DeclarationIssues.PackagesMissing.For("declaration.packages"));
        }

        var gross = GrossMassRule.For(invoices, tenant, input.LoadCarriers ?? 0);
        if (gross <= 0m)
        {
            issues.Add(DeclarationIssues.GrossMassUnknown.For("declaration.grossMass"));
        }

        // The gross mass includes the packaging; less than the goods themselves weigh is impossible and would be refused by customs.
        var net = groups.Sum(group => group.NetMass);
        if (gross > 0m && gross < net)
        {
            issues.Add(DeclarationIssues.GrossMassBelowNetMass.For("declaration.grossMass", gross, net));
        }

        return packages > 0 && gross > 0m ? new Goods(packages, gross) : null;
    }

    private static ExportDeclaration Compose(
        Context context, Parties parties, Goods goods, IReadOnlyList<ItemGroup> groups, string currency, EuroConverter converter)
    {
        var (invoices, tenant, global, input) = context;
        var items = groups.Select((group, index) => ToItem(group, index + 1, goods, currency, converter, context)).ToList();
        var freight = invoices.Sum(invoice => invoice.Freight?.Amount ?? 0m);
        // The reference holds exactly one delivery note number so that it identifies the shipment: the first one printed, as the previous solution did.
        var deliveryNote = invoices
            .Select(invoice => invoice.DeliveryNoteNumber?.Trim())
            .FirstOrDefault(number => !string.IsNullOrEmpty(number));
        return new ExportDeclaration
        {
            Declarant = new Declarant(tenant.Id, tenant.CustomsSoftware, tenant.Contact),
            Reference = invoices[0].Number.Value,
            InvoiceNumbers = [.. invoices.Select(invoice => invoice.Number.Value)],
            DeliveryNoteReference = deliveryNote ?? string.Empty,
            Consignee = parties.Consignee,
            Destination = parties.Destination,
            Incoterm = parties.Incoterm,
            IncotermPlace = parties.IncotermPlace,
            GoodsLocation = parties.GoodsLocation,
            ExportCustomsOffice = parties.ExportCustomsOffice,
            ExitCustomsOffice = parties.ExitCustomsOffice,
            TransportMode = parties.TransportMode,
            Route = parties.Route,
            InvoiceValue = Money.TryCreate(items.Sum(item => item.Value.Amount) + freight, currency).Value,
            GrossMass = Mass.TryCreate(goods.GrossMass).Value,
            Packages = goods.Packages,
            Repacked = input.Repacked,
            LoadCarriers = Math.Max(input.LoadCarriers ?? 0, 0),
            PresentationFrom = input.PresentationDate!.Value.ToDateTime(tenant.Presentation.TimeWindowFrom),
            PresentationTo = input.PresentationDate.Value.ToDateTime(tenant.Presentation.TimeWindowTo),
            Items = items,
        };
    }

    private static DeclarationItem ToItem(ItemGroup group, int number, Goods goods, string currency, EuroConverter converter, Context context)
    {
        var (_, tenant, global, _) = context;
        var first = number == 1;
        var description = string.Join(", ", group.Descriptions);
        var limit = global.Limits.DescriptionMaxLength;
        return new DeclarationItem
        {
            Number = number,
            HsCode = group.HsCode,
            Origin = group.Origin,
            FederalState = group.FederalState,
            Description = description.Length > limit ? description[..limit] : description,
            Value = Money.TryCreate(group.Value, currency).Value,
            // The statistical value is declared in whole euros (§ 12 AHStatDV); a foreign currency is converted with the customs rate first.
            StatisticalValue = (int)Math.Round(converter.TryToEuro(currency, group.Value) ?? group.Value, 0, MidpointRounding.AwayFromZero),
            PreviousProcedure = IsEu(group.Origin, global) ? "00" : "40",
            NetMass = Mass.TryCreate(group.NetMass).Value,
            GrossMass = first ? Mass.TryCreate(goods.GrossMass).Value : Mass.Zero,
            Packages = first ? goods.Packages : 0,
            SpecialUnitQuantity = NeedsSpecialUnit(group, tenant) ? (int)Math.Round(group.Quantity, 0, MidpointRounding.ToEven) : null,
            SourcePositions = group.Positions,
        };
    }

    // Germany is always an EU member; the check does not depend on the configured list containing it.
    private static bool IsEu(CountryCode origin, GlobalSettings global) =>
        origin.Value == Germany || global.IsEuMember(origin);

    private static bool NeedsSpecialUnit(ItemGroup group, Tenant tenant) =>
        tenant.Rules.SpecialUnitHsPrefixes.Any(prefix => group.HsCode.Value.StartsWith(prefix, StringComparison.Ordinal));

    private sealed record Goods(int Packages, decimal GrossMass);

    private sealed record Context(IReadOnlyList<Invoice> Invoices, Tenant Tenant, GlobalSettings Global, ExportInput Input);
}
