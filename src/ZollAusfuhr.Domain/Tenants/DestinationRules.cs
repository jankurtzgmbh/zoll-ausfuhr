using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Domain.Tenants;

/// <summary>Checks the destination country settings of a tenant.</summary>
internal static class DestinationRules
{
    public static void Validate(IReadOnlyList<DestinationCountry> destinations, GlobalSettings global, IssueCollector issues)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < destinations.Count; index++)
        {
            var field = $"destinationCountries[{index}]";
            var destination = destinations[index];
            ValidateCountry(destination.Country, field, global, seen, issues);
            CustomsOfficeRules.Validate(
                destination.ExitCustomsOffice, $"{field}.exitCustomsOffice", TenantIssues.ExitCustomsOfficeInvalid, global, issues);
            ValidateTransit(destination.Transit, field, issues);
            var mode = destination.TransportMode;
            issues.AddIf(mode.Length != 1 || !char.IsAsciiDigit(mode[0]), TenantIssues.TransportModeInvalid, $"{field}.transportMode", mode);
        }
    }

    private static void ValidateCountry(
        string country, string field, GlobalSettings global, HashSet<string> seen, IssueCollector issues)
    {
        var parsed = CountryCode.TryCreate(country);
        if (!parsed.IsSuccess)
        {
            issues.Add(TenantIssues.DestinationCountryInvalid.For($"{field}.country", country));
            return;
        }

        issues.AddIf(global.IsEuMember(parsed.Value), TenantIssues.DestinationCountryIsEuMember, $"{field}.country", parsed.Value.Value);
        issues.AddIf(!seen.Add(parsed.Value.Value), TenantIssues.DestinationCountryDuplicate, $"{field}.country", parsed.Value.Value);
    }

    private static void ValidateTransit(IReadOnlyList<string> transit, string field, IssueCollector issues)
    {
        for (var index = 0; index < transit.Count; index++)
        {
            issues.AddIf(
                !CountryCode.TryCreate(transit[index]).IsSuccess,
                TenantIssues.TransitCountryInvalid,
                $"{field}.transit[{index}]",
                transit[index]);
        }
    }
}
