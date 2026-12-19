using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Domain.Configuration;

/// <summary>Checks the global settings for invalid codes and limits.</summary>
public static class GlobalSettingsValidator
{
    /// <summary>Validates the global settings.</summary>
    /// <param name="settings">The settings.</param>
    /// <returns>The issues; empty if the settings are valid.</returns>
    public static IReadOnlyList<ValidationIssue> Validate(GlobalSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var issues = new List<ValidationIssue>();
        ValidateCountries(settings, issues);
        ValidateFederalStates(settings, issues);
        ValidateCustomsOffices(settings, issues);
        ValidateLimits(settings.Limits, issues);
        return issues;
    }

    private static void ValidateCountries(GlobalSettings settings, List<ValidationIssue> issues)
    {
        if (settings.EuMemberStates.Count == 0)
        {
            issues.Add(GlobalSettingsIssues.EuMembersMissing.For("euMemberStates"));
        }

        foreach (var (code, index) in settings.EuMemberStates.Select((c, i) => (c, i)))
        {
            if (!IsCanonicalCountry(code))
            {
                issues.Add(GlobalSettingsIssues.EuMemberInvalid.For($"euMemberStates[{index}]", code));
            }
        }

        foreach (var (name, code) in settings.CountryNames)
        {
            if (!IsCanonicalCountry(code) || string.IsNullOrWhiteSpace(name))
            {
                issues.Add(GlobalSettingsIssues.CountryNameInvalid.For($"countryNames[{name}]", name, code));
            }
        }
    }

    private static void ValidateFederalStates(GlobalSettings settings, List<ValidationIssue> issues)
    {
        foreach (var (code, name) in settings.FederalStates)
        {
            if (!FederalStateCode.TryCreate(code).IsSuccess || string.IsNullOrWhiteSpace(name))
            {
                issues.Add(GlobalSettingsIssues.FederalStateInvalid.For($"federalStates[{code}]", code));
            }
        }
    }

    private static void ValidateCustomsOffices(GlobalSettings settings, List<ValidationIssue> issues)
    {
        foreach (var number in settings.CustomsOffices.Keys)
        {
            var parsed = CustomsOfficeNumber.TryCreate(number);
            if (!parsed.IsSuccess || parsed.Value.Value != number)
            {
                issues.Add(GlobalSettingsIssues.CustomsOfficeInvalid.For($"customsOffices[{number}]", number));
            }
        }
    }

    private static void ValidateLimits(FormatLimits limits, List<ValidationIssue> issues)
    {
        AddIfNotPositive(limits.InvoiceNumberMaxLength, "invoiceNumberMaxLength", issues);
        AddIfNotPositive(limits.DescriptionMaxLength, "descriptionMaxLength", issues);
        AddIfNotPositive(limits.MaxDeclarationItems, "maxDeclarationItems", issues);
        if (limits.MaxDeclarationItems > FormatLimits.FormatMaxDeclarationItems)
        {
            issues.Add(GlobalSettingsIssues.MaxItemsAboveFormat.For("limits.maxDeclarationItems", limits.MaxDeclarationItems, FormatLimits.FormatMaxDeclarationItems));
        }

        AddIfNotPositive(limits.CompanyNumberMaxDigits, "companyNumberMaxDigits", issues);
        AddIfNotPositive(limits.BranchMaxDigits, "branchMaxDigits", issues);
        AddIfNotPositive(limits.ContactNameMaxLength, "contactNameMaxLength", issues);
        AddIfNotPositive(limits.ContactPhoneMaxLength, "contactPhoneMaxLength", issues);
        AddIfNotPositive(limits.ContactEmailMaxLength, "contactEmailMaxLength", issues);
        AddIfNotPositive(limits.SimplifiedProcedureMaxValueEur, "simplifiedProcedureMaxValueEur", issues);
        AddIfNotPositive(limits.SimplifiedProcedureMaxGrossKg, "simplifiedProcedureMaxGrossKg", issues);
    }

    private static void AddIfNotPositive(decimal value, string name, List<ValidationIssue> issues)
    {
        if (value <= 0m)
        {
            // The argument is the property name as the administrator sees it in global.json.
            issues.Add(GlobalSettingsIssues.LimitInvalid.For("limits." + name, name));
        }
    }

    /// <summary>Codes in the global settings must already be in canonical (upper-case) form.</summary>
    private static bool IsCanonicalCountry(string code)
    {
        var parsed = CountryCode.TryCreate(code);
        return parsed.IsSuccess && parsed.Value.Value == code;
    }
}
