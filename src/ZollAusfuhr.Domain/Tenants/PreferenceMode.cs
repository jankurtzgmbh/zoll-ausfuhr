namespace ZollAusfuhr.Domain.Tenants;

/// <summary>How preferential origin is documented for a destination (specification 8).</summary>
public enum PreferenceMode
{
    /// <summary>No preference.</summary>
    None = 0,

    /// <summary>Invoice statement with the authorisation number of an approved exporter.</summary>
    ApprovedExporter = 1,

    /// <summary>Invoice statement with the REX number of a registered exporter.</summary>
    RegisteredExporter = 2,

    /// <summary>Invoice statement without number, only up to the tenant's value threshold.</summary>
    WithoutAuthorisation = 3,

    /// <summary>No invoice statement; a movement certificate EUR.1 is required.</summary>
    MovementCertificate = 4,
}
