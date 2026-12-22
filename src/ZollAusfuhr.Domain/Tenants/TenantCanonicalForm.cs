namespace ZollAusfuhr.Domain.Tenants;

/// <summary>
/// The form in which edited settings are stored (ADR 0006): codes of countries, regions and customs offices in upper case, no white space
/// around values. Values that are not valid are only tidied, never corrected; <see cref="TenantValidator"/> reports them.
/// </summary>
public static class TenantCanonicalForm
{
    /// <summary>Returns the tenant with its goods locations and destination countries in canonical form.</summary>
    /// <param name="tenant">The tenant as edited.</param>
    /// <returns>The tenant to validate and store.</returns>
    public static Tenant Of(Tenant tenant)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        return tenant with
        {
            GoodsLocations = [.. tenant.GoodsLocations.Select(Of)],
            DestinationCountries = [.. tenant.DestinationCountries.Select(Of)],
        };
    }

    private static GoodsLocation Of(GoodsLocation location) => location with
    {
        Name = location.Name.Trim(),
        Addition = location.Addition.Trim(),
        Street = location.Street.Trim(),
        PostalCode = location.PostalCode.Trim(),
        City = location.City.Trim(),
        ExportCustomsOffice = Code(location.ExportCustomsOffice),
        HolidayRegion = Code(location.HolidayRegion),
    };

    private static DestinationCountry Of(DestinationCountry destination) => destination with
    {
        Country = Code(destination.Country),
        ExitCustomsOffice = Code(destination.ExitCustomsOffice),
        Transit = [.. destination.Transit.Select(Code)],
        TransportMode = destination.TransportMode.Trim(),
        Preference = destination.Preference is { } rule
            ? rule with { Statement = string.IsNullOrWhiteSpace(rule.Statement) ? null : rule.Statement.Trim() }
            : null,
        Remark = destination.Remark.Trim(),
    };

    private static string Code(string value) => value.Trim().ToUpperInvariant();
}
