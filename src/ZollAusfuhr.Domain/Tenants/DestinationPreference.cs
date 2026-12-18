namespace ZollAusfuhr.Domain.Tenants;

/// <summary>Preference rule for one destination country.</summary>
/// <param name="Mode">The preference mode.</param>
/// <param name="Language">The statement language (<c>de</c> or <c>en</c>).</param>
public sealed record DestinationPreference(PreferenceMode Mode, string Language);
