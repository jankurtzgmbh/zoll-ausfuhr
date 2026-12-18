namespace ZollAusfuhr.Domain.Tenants;

/// <summary>Checks that every preference mode in use has its statement text and threshold.</summary>
internal static class PreferenceRules
{
    private static readonly string[] SupportedLanguages = ["de", "en"];

    public static void Validate(Tenant tenant, IssueCollector issues)
    {
        var preference = tenant.Preference;
        foreach (var (key, text) in preference.Statements)
        {
            issues.CheckText(text, $"preference.statements[{key}]");
        }

        var used = UsedRules(tenant).Distinct().ToList();
        foreach (var (rule, field) in used)
        {
            ValidateRule(rule, field, preference, issues);
        }

        var withoutAuthorisation = used.Any(u => u.Rule.Mode == PreferenceMode.WithoutAuthorisation);
        issues.AddIf(
            withoutAuthorisation && preference.ValueThresholdEur is not > 0m,
            TenantIssues.PreferenceThresholdMissing,
            "preference.valueThresholdEur");
        issues.AddIf(
            PreferenceSettings.RequiresStatement(preference.AboveThresholdMode),
            TenantIssues.AboveThresholdModeInvalid,
            "preference.aboveThresholdMode");
    }

    private static IEnumerable<(DestinationPreference Rule, string Field)> UsedRules(Tenant tenant)
    {
        yield return (new DestinationPreference(tenant.Preference.DefaultMode, tenant.Preference.DefaultLanguage), "preference");
        for (var index = 0; index < tenant.DestinationCountries.Count; index++)
        {
            if (tenant.DestinationCountries[index].Preference is { } rule)
            {
                yield return (rule, $"destinationCountries[{index}].preference");
            }
        }
    }

    private static void ValidateRule(DestinationPreference rule, string field, PreferenceSettings preference, IssueCollector issues)
    {
        if (rule.Statement is not null && !issues.CheckText(rule.Statement, $"{field}.statement"))
        {
            return;
        }

        if (!PreferenceSettings.RequiresStatement(rule.Mode))
        {
            return;
        }

        if (!SupportedLanguages.Contains(rule.Language, StringComparer.Ordinal))
        {
            issues.Add(TenantIssues.PreferenceLanguageUnsupported.For($"{field}.language", rule.Language));
            return;
        }

        // A destination with its own text does not need the tenant's text for its mode and language.
        issues.AddIf(
            string.IsNullOrWhiteSpace(rule.Statement) && string.IsNullOrWhiteSpace(preference.StatementFor(rule.Mode, rule.Language)),
            TenantIssues.PreferenceStatementMissing,
            field,
            PreferenceSettings.StatementKey(rule.Mode, rule.Language));
    }
}
