namespace ZollAusfuhr.Domain.Tenants;

/// <summary>
/// Determines the default preference statement for a destination country (decision 2026-12-18): the
/// destination's own text, otherwise the tenant's text for the destination's mode and language. The user can
/// replace it per invoice; the value threshold stays a tenant setting.
/// </summary>
public static class PreferenceStatementDefaults
{
    /// <summary>Returns the preference rule and default statement for a destination country.</summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="countryCode">The ISO code of the destination country.</param>
    /// <returns>The mode, language and statement; the statement is <see langword="null"/> if the mode prints none.</returns>
    public static (PreferenceMode Mode, string Language, string? Statement) For(Tenant tenant, string countryCode)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        var rule = tenant.DestinationCountries
            .FirstOrDefault(d => string.Equals(d.Country, countryCode, StringComparison.OrdinalIgnoreCase))?.Preference
            ?? new DestinationPreference(tenant.Preference.DefaultMode, tenant.Preference.DefaultLanguage);

        if (!PreferenceSettings.RequiresStatement(rule.Mode))
        {
            return (rule.Mode, rule.Language, null);
        }

        var statement = string.IsNullOrWhiteSpace(rule.Statement)
            ? tenant.Preference.StatementFor(rule.Mode, rule.Language)
            : rule.Statement;
        return (rule.Mode, rule.Language, statement);
    }

    /// <summary>Returns the rule that applies to a destination country above the value limit of the statement without authorisation.</summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="countryCode">The ISO code of the destination country.</param>
    /// <returns>The mode, the language of the destination and the statement; the statement is <see langword="null"/> if the mode prints none.</returns>
    public static (PreferenceMode Mode, string Language, string? Statement) AboveThreshold(Tenant tenant, string countryCode)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        var rule = tenant.DestinationCountries
            .FirstOrDefault(d => string.Equals(d.Country, countryCode, StringComparison.OrdinalIgnoreCase))?.Preference
            ?? new DestinationPreference(tenant.Preference.DefaultMode, tenant.Preference.DefaultLanguage);
        var mode = rule.AboveThresholdMode ?? tenant.Preference.AboveThresholdMode;
        return (mode, rule.Language, PreferenceSettings.RequiresStatement(mode) ? tenant.Preference.StatementFor(mode, rule.Language) : null);
    }
}
