namespace ZollAusfuhr.Domain.Tenants;

/// <summary>
/// The form in which edited settings are stored (ADR 0006): codes of countries, regions and customs offices in upper case, no white space
/// around values. Values that are not valid are only tidied, never corrected; <see cref="TenantValidator"/> reports them.
/// </summary>
public static class TenantCanonicalForm
{
    /// <summary>
    /// Returns the tenant with its editable settings in canonical form. Lists lose empty entries, an empty statement text is no text. The
    /// pattern of the freight rows is a regular expression and stays as entered.
    /// </summary>
    /// <param name="tenant">The tenant as edited.</param>
    /// <returns>The tenant to validate and store.</returns>
    public static Tenant Of(Tenant tenant)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        return tenant with
        {
            DisplayName = tenant.DisplayName.Trim(),
            LegalName = tenant.LegalName.Trim(),
            Logo = string.IsNullOrWhiteSpace(tenant.Logo) ? null : tenant.Logo.Trim(),
            MarkerTexts = Filled(tenant.MarkerTexts),
            Letterheads = Filled(tenant.Letterheads),
            CustomsSoftware = tenant.CustomsSoftware with
            {
                CompanyNumber = tenant.CustomsSoftware.CompanyNumber.Trim(),
                PartnerNumber = tenant.CustomsSoftware.PartnerNumber.Trim(),
                CustomerNumber = tenant.CustomsSoftware.CustomerNumber.Trim(),
                Eori = Code(tenant.CustomsSoftware.Eori),
                Branch = tenant.CustomsSoftware.Branch.Trim(),
            },
            Contact = tenant.Contact with
            {
                Name = tenant.Contact.Name.Trim(),
                Phone = tenant.Contact.Phone.Trim(),
                Email = tenant.Contact.Email.Trim(),
            },
            Storage = tenant.Storage with
            {
                DeclarationsFolder = tenant.Storage.DeclarationsFolder.Trim(),
                InvoicesFolder = tenant.Storage.InvoicesFolder.Trim(),
                InvoiceFileNamePattern = tenant.Storage.InvoiceFileNamePattern.Trim(),
                XmlArchiveFolder = tenant.Storage.XmlArchiveFolder.Trim(),
            },
            Preference = tenant.Preference with
            {
                Statements = tenant.Preference.Statements
                    .Where(statement => !string.IsNullOrWhiteSpace(statement.Value))
                    .ToDictionary(statement => statement.Key, statement => statement.Value.Trim(), StringComparer.Ordinal),
            },
            Rules = tenant.Rules with
            {
                PackagesText = tenant.Rules.PackagesText.Trim(),
                PackagesTextRepacked = tenant.Rules.PackagesTextRepacked.Trim(),
                SpecialUnitHsPrefixes = Filled(tenant.Rules.SpecialUnitHsPrefixes),
                DefaultFederalStateOfOrigin = tenant.Rules.DefaultFederalStateOfOrigin.Trim(),
                IncotermFallback = Code(tenant.Rules.IncotermFallback),
            },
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

    private static string[] Filled(IReadOnlyList<string> entries) =>
        [.. entries.Select(entry => entry.Trim()).Where(entry => entry.Length > 0)];

    private static string Code(string value) => value.Trim().ToUpperInvariant();
}
