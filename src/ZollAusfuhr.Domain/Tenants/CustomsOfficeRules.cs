using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Domain.Tenants;

/// <summary>Checks a customs office number and whether the catalogue knows it.</summary>
internal static class CustomsOfficeRules
{
    public static void Validate(
        string number, string field, IssueDefinition invalid, GlobalSettings global, IssueCollector issues)
    {
        if (!issues.CheckText(number, field))
        {
            return;
        }

        var parsed = CustomsOfficeNumber.TryCreate(number);
        if (!parsed.IsSuccess)
        {
            issues.Add(invalid.For(field, number));
            return;
        }

        var unknown = global.CustomsOffices.Count > 0 && !global.CustomsOffices.ContainsKey(parsed.Value.Value);
        issues.AddIf(unknown, TenantIssues.CustomsOfficeUnknown, field, parsed.Value.Value);
    }
}
