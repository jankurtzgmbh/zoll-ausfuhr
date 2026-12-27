using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Tenants;

/// <summary>
/// The parts of the settings that can be edited. The identification, the schema and the layout profiles of the tenant are saved as they were
/// loaded, so nothing can change that the audit does not name.
/// </summary>
/// <param name="GoodsLocations">The goods locations as edited.</param>
/// <param name="DestinationCountries">The destination countries as edited.</param>
public sealed record TenantSettingsEdit(
    IReadOnlyList<GoodsLocation> GoodsLocations, IReadOnlyList<DestinationCountry> DestinationCountries)
{
    /// <summary>
    /// Gets the edited single values: names, logo, marker texts, letterheads, identifiers, contact, folders, presentation, preference and rules are taken
    /// from it, nothing else. Without it they stay as loaded.
    /// </summary>
    public Tenant? Values { get; init; }

    /// <summary>Puts the edit onto the tenant as loaded.</summary>
    /// <param name="loaded">The tenant as loaded.</param>
    /// <returns>The tenant as edited.</returns>
    public Tenant ApplyTo(Tenant loaded)
    {
        ArgumentNullException.ThrowIfNull(loaded);
        var values = Values ?? loaded;
        return loaded with
        {
            DisplayName = values.DisplayName,
            LegalName = values.LegalName,
            Logo = values.Logo,
            MarkerTexts = values.MarkerTexts,
            Letterheads = values.Letterheads,
            CustomsSoftware = values.CustomsSoftware,
            Contact = values.Contact,
            Storage = values.Storage,
            Presentation = values.Presentation,
            Preference = values.Preference,
            Rules = values.Rules,
            GoodsLocations = GoodsLocations,
            DestinationCountries = DestinationCountries,
        };
    }
}
