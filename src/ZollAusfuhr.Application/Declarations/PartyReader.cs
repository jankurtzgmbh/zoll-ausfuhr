using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.Declarations;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>Reads the header data of a declaration from the first invoice and the tenant's settings.</summary>
internal static class PartyReader
{
    private const string Germany = "DE";

    /// <summary>Mode of transport at the border for a destination without settings (road), as in the previous solution.</summary>
    internal const string DefaultTransportMode = "3";

    /// <summary>Reads the parties; findings are added to <paramref name="issues"/>.</summary>
    /// <param name="invoices">The invoices of the declaration; the first one provides the header data.</param>
    /// <param name="tenant">The tenant.</param>
    /// <param name="global">The global settings.</param>
    /// <param name="input">What the user confirmed.</param>
    /// <param name="issues">Receives the findings.</param>
    /// <returns>The parties, or <see langword="null"/> if something is missing.</returns>
    public static Parties? Read(IReadOnlyList<Invoice> invoices, Tenant tenant, GlobalSettings global, ExportInput input, List<ValidationIssue> issues)
    {
        var (consignee, block) = HeaderRules.Consignee(invoices[0], tenant);
        var incoterm = ReadIncoterm(invoices[0], tenant);
        var place = ReadIncotermPlace(invoices[0], consignee);
        var header = consignee is not null && IsComplete(consignee) && incoterm is not null && place is not null;
        if (!header)
        {
            issues.Add(DeclarationIssues.HeaderIncomplete.For(InvoiceFieldNames.Invoice(0, block)));
        }

        var destination = ReadDestination(invoices, tenant, issues);
        var exit = destination is null ? null : ReadExit(destination, tenant, global, input, issues);
        var location = ReadLocation(tenant, input, issues);
        var sameHeader = !header || destination is null || SameHeader(invoices, tenant, (consignee!, incoterm!, place!), issues);
        if (!header || destination is null || exit is null || location is null || !sameHeader)
        {
            return null;
        }

        return new Parties(consignee!, destination, incoterm!, place!, location.Location, location.Office, exit.Office, exit.TransportMode, Route(destination, exit.Transit));
    }

    // The declaration has one header (consignee, delivery terms): the first invoice provides it, so the others must agree.
    // The countries are compared on their own (EXP002).
    private static bool SameHeader(IReadOnlyList<Invoice> invoices, Tenant tenant, (Address Consignee, Incoterm Incoterm, string Place) first, List<ValidationIssue> issues)
    {
        for (var index = 1; index < invoices.Count; index++)
        {
            var (address, block) = HeaderRules.Consignee(invoices[index], tenant);
            var incoterm = ReadIncoterm(invoices[index], tenant);
            var place = ReadIncotermPlace(invoices[index], address);
            var field = address is null || !SameAddress(first.Consignee, address)
                ? InvoiceFieldNames.Invoice(index, block)
                : incoterm?.Value != first.Incoterm.Value
                    ? InvoiceFieldNames.Invoice(index, InvoiceFieldNames.Incoterm)
                    : !Same(first.Place, place) ? InvoiceFieldNames.Invoice(index, "incotermPlace") : null;
            if (field is not null)
            {
                issues.Add(DeclarationIssues.PartiesDiffer.For(field));
                return false;
            }
        }

        return true;
    }

    private static bool SameAddress(Address left, Address right) =>
        Same(left.Name, right.Name) && Same(left.Addition, right.Addition) && Same(left.Street, right.Street)
        && Same(left.PostalCode, right.PostalCode) && Same(left.City, right.City);

    // Blanks around and between words and upper or lower case do not make a different address.
    private static bool Same(string? left, string? right) =>
        string.Equals(Normalise(left), Normalise(right), StringComparison.OrdinalIgnoreCase);

    private static string Normalise(string? value) => string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static CountryCode? ReadDestination(IReadOnlyList<Invoice> invoices, Tenant tenant, List<ValidationIssue> issues)
    {
        var countries = invoices.Select(invoice => HeaderRules.Consignee(invoice, tenant).Address?.Country).ToList();
        for (var index = 0; index < countries.Count; index++)
        {
            if (countries[index] is null || countries[index] != countries[0])
            {
                issues.Add(DeclarationIssues.DestinationUnclear.For(InvoiceFieldNames.Invoice(index, "consignee.country")));
                return null;
            }
        }

        return countries[0];
    }

    private static ExitData? ReadExit(CountryCode destination, Tenant tenant, GlobalSettings global, ExportInput input, List<ValidationIssue> issues)
    {
        const string field = "declaration.exitCustomsOffice";
        if (global.IsEuMember(destination))
        {
            issues.Add(DeclarationIssues.ExitCustomsOfficeUnavailable.For(field, destination.Value));
            return null;
        }

        var configured = tenant.DestinationCountries.FirstOrDefault(entry => string.Equals(entry.Country, destination.Value, StringComparison.OrdinalIgnoreCase));
        var office = CustomsOfficeNumber.TryCreate(!string.IsNullOrWhiteSpace(input.ExitCustomsOffice) ? input.ExitCustomsOffice : configured?.ExitCustomsOffice);
        if (!office.IsSuccess)
        {
            issues.Add(DeclarationIssues.ExitCustomsOfficeUnavailable.For(field, destination.Value));
            return null;
        }

        var mode = string.IsNullOrWhiteSpace(configured?.TransportMode) ? DefaultTransportMode : configured.TransportMode;
        var transit = (configured?.Transit ?? []).Select(code => CountryCode.TryCreate(code)).Where(result => result.IsSuccess).Select(result => result.Value);
        return new ExitData(office.Value, mode, [.. transit]);
    }

    private static LocationData? ReadLocation(Tenant tenant, ExportInput input, List<ValidationIssue> issues)
    {
        var location = SelectLocation(tenant, input);
        var office = location is null ? null : CustomsOfficeNumber.TryCreate(location.ExportCustomsOffice);
        if (location is null || office is not { IsSuccess: true })
        {
            issues.Add(DeclarationIssues.GoodsLocationUnavailable.For("declaration.goodsLocation", input.GoodsLocation ?? string.Empty));
            return null;
        }

        return new LocationData(location, office.Value);
    }

    /// <summary>Returns the goods location the declaration uses: the one the user named, otherwise the tenant's default.</summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="input">What the user confirmed.</param>
    /// <returns>The location, or <see langword="null"/> if there is none.</returns>
    public static GoodsLocation? SelectLocation(Tenant tenant, ExportInput input)
    {
        var locations = tenant.GoodsLocations;
        return string.IsNullOrWhiteSpace(input.GoodsLocation)
            ? locations.FirstOrDefault(entry => entry.IsDefault) ?? (locations.Count > 0 ? locations[0] : null)
            : locations.FirstOrDefault(entry => string.Equals(entry.Name, input.GoodsLocation.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsComplete(Address address) =>
        !string.IsNullOrWhiteSpace(address.Name)
        && !string.IsNullOrWhiteSpace(address.Street)
        && !string.IsNullOrWhiteSpace(address.PostalCode)
        && !string.IsNullOrWhiteSpace(address.City);

    private static Incoterm? ReadIncoterm(Invoice invoice, Tenant tenant)
    {
        if (invoice.Incoterm is not null)
        {
            return invoice.Incoterm;
        }

        var fallback = Incoterm.TryCreate(tenant.Rules.IncotermFallback);
        return fallback.IsSuccess ? fallback.Value : null;
    }

    // As in the previous solution the place of delivery is the city of the delivery address unless the invoice names one.
    private static string? ReadIncotermPlace(Invoice invoice, Address? consignee)
    {
        var place = !string.IsNullOrWhiteSpace(invoice.IncotermPlace) ? invoice.IncotermPlace : invoice.DeliveryAddress?.City ?? consignee?.City;
        return string.IsNullOrWhiteSpace(place) ? null : place.Trim();
    }

    /// <summary>The route runs from Germany through the transit countries to the destination: 1, 20, 30 … 99.</summary>
    private static List<RouteStop> Route(CountryCode destination, IReadOnlyList<CountryCode> transit)
    {
        var countries = new List<CountryCode> { CountryCode.TryCreate(Germany).Value };
        countries.AddRange(transit);
        countries.Add(destination);
        return [.. countries.Select((country, index) => new RouteStop(index == 0 ? 1 : index == countries.Count - 1 ? 99 : (index + 1) * 10, country))];
    }

    private sealed record ExitData(CustomsOfficeNumber Office, string TransportMode, IReadOnlyList<CountryCode> Transit);

    private sealed record LocationData(GoodsLocation Location, CustomsOfficeNumber Office);
}
