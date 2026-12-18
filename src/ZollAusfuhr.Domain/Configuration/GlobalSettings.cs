using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Domain.Configuration;

/// <summary>Settings shared by all tenants (specification 3.3). Formats are checked by <see cref="GlobalSettingsValidator"/>.</summary>
public sealed record GlobalSettings
{
    private readonly IReadOnlyDictionary<string, string> _countryNames = new Dictionary<string, string>();
    private Dictionary<string, string> _normalisedCountryNames = new(StringComparer.Ordinal);

    /// <summary>Gets the ISO codes of the EU member states.</summary>
    public IReadOnlyList<string> EuMemberStates { get; init; } = [];

    /// <summary>Gets the mapping of printed country names to ISO codes.</summary>
    public IReadOnlyDictionary<string, string> CountryNames
    {
        get => _countryNames;
        init
        {
            _countryNames = value;

            // A new dictionary (not Clear) so that copies made with 'with' never share it.
            var normalised = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (name, code) in value)
            {
                normalised[Configuration.CountryNames.Normalize(name)] = code;
            }

            _normalisedCountryNames = normalised;
        }
    }

    /// <summary>Gets the German federal states keyed by two-digit code (01-16).</summary>
    public IReadOnlyDictionary<string, string> FederalStates { get; init; } = new Dictionary<string, string>();

    /// <summary>Gets the catalogue of customs offices keyed by reference number.</summary>
    public IReadOnlyDictionary<string, string> CustomsOffices { get; init; } = new Dictionary<string, string>();

    /// <summary>Gets the constants of the declaration file format keyed by element name.</summary>
    public IReadOnlyDictionary<string, string> DeclarationConstants { get; init; } = new Dictionary<string, string>();

    /// <summary>Gets the length and count limits of the target format.</summary>
    public FormatLimits Limits { get; init; } = new();

    /// <summary>Determines whether a country is an EU member state.</summary>
    /// <param name="country">The country.</param>
    /// <returns><see langword="true"/> for an EU member state.</returns>
    public bool IsEuMember(CountryCode country)
    {
        ArgumentNullException.ThrowIfNull(country);
        return EuMemberStates.Contains(country.Value, StringComparer.Ordinal);
    }

    /// <summary>Resolves a printed country name (normalised, see <see cref="Configuration.CountryNames.Normalize"/>) to its ISO code.</summary>
    /// <param name="name">The name as printed.</param>
    /// <returns>The code, or <see langword="null"/> if the name is unknown.</returns>
    public string? ResolveCountryName(string? name) =>
        _normalisedCountryNames.TryGetValue(Configuration.CountryNames.Normalize(name), out var code) ? code : null;
}
