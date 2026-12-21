using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Validation;

/// <summary>What a form for the entries by hand needs to know about a checked document: what is missing and which choices the tenant offers.</summary>
public sealed record ManualEntryHints
{
    /// <summary>Gets the names of the goods locations of the tenant, for a pick list.</summary>
    public IReadOnlyList<string> GoodsLocations { get; init; } = [];

    /// <summary>Gets the name of the tenant's default goods location, or <see langword="null"/> if none is marked.</summary>
    public string? DefaultGoodsLocation { get; init; }

    /// <summary>Gets a value indicating whether the check lacks the number of packages (INV015).</summary>
    public bool PackagesMissing { get; init; }

    /// <summary>Gets a value indicating whether the check lacks the gross mass with load carriers, i.e. the number of load carriers (INV013).</summary>
    public bool LoadCarriersMissing { get; init; }

    /// <summary>Gets a value indicating whether the check lacks an exit customs office for the destination country (INV009).</summary>
    public bool ExitCustomsOfficeMissing { get; init; }

    /// <summary>
    /// Gets a value indicating whether the document yields one declaration per invoice (several invoices, tenant declares them one by one): packages,
    /// load carriers and freight are then asked for per invoice, see <see cref="InvoiceHints.PackagesMissing"/>.
    /// </summary>
    public bool DeclarationPerInvoice { get; init; }

    /// <summary>Gets the invoices of the document with the data a form offers entries for.</summary>
    public IReadOnlyList<InvoiceHints> Invoices { get; init; } = [];

    /// <summary>Reads the hints from a checked document.</summary>
    /// <param name="report">The report of the check.</param>
    /// <returns>The hints.</returns>
    public static ManualEntryHints From(InvoiceCheckReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var tenant = report.Read.Tenant;
        var codes = report.Check.Issues.Select(issue => issue.Code).ToHashSet(StringComparer.Ordinal);
        var invoices = new List<InvoiceHints>();
        var index = -1;
        foreach (var extracted in report.Read.Document.Invoices)
        {
            index++;
            var own = InvoiceFieldNames.Invoice(index, string.Empty);
            var packagesMissing = report.Check.Issues.Any(issue => issue.Code == InvoiceIssues.PackagesMissing.Code && issue.Field.StartsWith(own, StringComparison.Ordinal));
            var carriersMissing = report.Check.Issues.Any(issue => issue.Code == InvoiceIssues.GrossMassWithLoadCarriersMissing.Code && issue.Field.StartsWith(own, StringComparison.Ordinal));
            var country = HeaderRules.Consignee(extracted.Invoice, tenant).Address?.Country?.Value;
            var statement = country is null ? null : PreferenceStatementDefaults.For(tenant, country).Statement;
            invoices.Add(new InvoiceHints(
                extracted.Invoice.Number.Value,
                country,
                statement,
                [.. extracted.Invoice.Items.Select(item => new ItemHints(item.Position, item.Description, item.NetMass is { Kilograms: > 0m }))])
            {
                PackagesMissing = packagesMissing,
                LoadCarriersMissing = carriersMissing,
            });
        }

        return new ManualEntryHints
        {
            GoodsLocations = [.. tenant.GoodsLocations.Select(location => location.Name)],
            DefaultGoodsLocation = tenant.GoodsLocations.FirstOrDefault(location => location.IsDefault)?.Name,
            PackagesMissing = codes.Contains(InvoiceIssues.PackagesMissing.Code),
            LoadCarriersMissing = codes.Contains(InvoiceIssues.GrossMassWithLoadCarriersMissing.Code),
            ExitCustomsOfficeMissing = codes.Contains(InvoiceIssues.ExitCustomsOfficeMissing.Code),
            Invoices = invoices,
            DeclarationPerInvoice = invoices.Count > 1 && tenant.Rules.ShipmentDeclaration == ShipmentDeclarationMode.OneDeclarationPerInvoice,
        };
    }
}

/// <summary>What a form needs to know about one invoice.</summary>
/// <param name="Number">The invoice number.</param>
/// <param name="Destination">The ISO code of the destination country, or <see langword="null"/> if the invoice names none.</param>
/// <param name="DefaultStatement">The preference statement printed by default for the destination; <see langword="null"/> if the country prints none.</param>
/// <param name="Items">The item rows.</param>
public sealed record InvoiceHints(string Number, string? Destination, string? DefaultStatement, IReadOnlyList<ItemHints> Items)
{
    /// <summary>Gets a value indicating whether the check lacks the packages of this invoice (INV015).</summary>
    public bool PackagesMissing { get; init; }

    /// <summary>Gets a value indicating whether the check lacks the gross mass with load carriers of this invoice (INV013).</summary>
    public bool LoadCarriersMissing { get; init; }
}

/// <summary>One item row, for the net mass given by hand.</summary>
/// <param name="Position">The position as printed.</param>
/// <param name="Description">The description, or <see langword="null"/> if none was read.</param>
/// <param name="HasNetMass">Whether the row has a net mass (printed, or already given by hand).</param>
public sealed record ItemHints(string Position, string? Description, bool HasNetMass);
