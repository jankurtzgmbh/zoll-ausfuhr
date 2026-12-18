using System.Text.RegularExpressions;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Domain.Tenants;

/// <summary>Checks the presentation settings and the tenant-specific business rules.</summary>
internal static class BusinessRules
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(250);

    public static void Validate(PresentationSettings presentation, TenantRules rules, IssueCollector issues)
    {
        var presentationValid = presentation.WorkingDaysBeforeCutoff >= 1
            && presentation.WorkingDaysAfterCutoff >= 1
            && presentation.TimeWindowFrom < presentation.TimeWindowTo
            && presentation.MaxWorkingDaysAhead >= 1;
        issues.AddIf(!presentationValid, TenantIssues.PresentationSettingsInvalid, "presentation");

        issues.AddIf(!IsValidPattern(rules.FreightItemPattern), TenantIssues.FreightPatternInvalid, "rules.freightItemPattern", rules.FreightItemPattern);
        ValidatePackagesText(rules.PackagesText, "rules.packagesText", issues);
        ValidatePackagesText(rules.PackagesTextRepacked, "rules.packagesTextRepacked", issues);
        ValidateCodes(rules, issues);
        issues.AddIf(rules.LoadCarrierWeightKg < 0m, TenantIssues.NumberNegative, "rules.loadCarrierWeightKg");
        issues.AddIf(rules.ValueToleranceEur < 0m, TenantIssues.NumberNegative, "rules.valueToleranceEur");
        issues.AddIf(rules.WeightTolerancePercent < 0m, TenantIssues.NumberNegative, "rules.weightTolerancePercent");
    }

    private static void ValidatePackagesText(string text, string field, IssueCollector issues)
    {
        if (issues.CheckText(text, field))
        {
            issues.AddIf(!text.Contains("{0}", StringComparison.Ordinal), TenantIssues.PackagesTextInvalid, field, text);
        }
    }

    private static void ValidateCodes(TenantRules rules, IssueCollector issues)
    {
        issues.AddIf(
            !FederalStateCode.TryCreate(rules.DefaultFederalStateOfOrigin).IsSuccess,
            TenantIssues.DefaultFederalStateInvalid,
            "rules.defaultFederalStateOfOrigin",
            rules.DefaultFederalStateOfOrigin);
        issues.AddIf(
            !Incoterm.TryCreate(rules.IncotermFallback).IsSuccess,
            TenantIssues.IncotermFallbackInvalid,
            "rules.incotermFallback",
            rules.IncotermFallback);

        for (var index = 0; index < rules.SpecialUnitHsPrefixes.Count; index++)
        {
            var prefix = rules.SpecialUnitHsPrefixes[index];
            issues.AddIf(
                prefix.Length is 0 or > 8 || !prefix.All(char.IsAsciiDigit),
                TenantIssues.SpecialUnitPrefixInvalid,
                $"rules.specialUnitHsPrefixes[{index}]",
                prefix);
        }
    }

    /// <summary>An empty pattern is valid and means "no freight items".</summary>
    private static bool IsValidPattern(string pattern)
    {
        if (pattern.Length == 0)
        {
            return true;
        }

        try
        {
            _ = new Regex(pattern, RegexOptions.CultureInvariant, RegexTimeout);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
