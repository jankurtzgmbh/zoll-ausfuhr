using ZollAusfuhr.Domain.Calendar;
using ZollAusfuhr.Domain.Configuration;

namespace ZollAusfuhr.Domain.Tenants;

/// <summary>Checks the goods locations of a tenant.</summary>
internal static class GoodsLocationRules
{
    public static void Validate(IReadOnlyList<GoodsLocation> locations, GlobalSettings global, IssueCollector issues)
    {
        if (locations.Count == 0)
        {
            issues.Add(TenantIssues.GoodsLocationMissing.For("goodsLocations"));
            return;
        }

        issues.AddIf(locations.Count(l => l.IsDefault) != 1, TenantIssues.DefaultGoodsLocationNotUnique, "goodsLocations");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < locations.Count; index++)
        {
            ValidateLocation(locations[index], $"goodsLocations[{index}]", global, issues);

            // A location is chosen by its name: with two of the same name the address and customs office of the first would be declared.
            var name = locations[index].Name.Trim();
            issues.AddIf(name.Length > 0 && !names.Add(name), TenantIssues.GoodsLocationNameDuplicate, $"goodsLocations[{index}].name", name);
        }
    }

    private static void ValidateLocation(GoodsLocation location, string field, GlobalSettings global, IssueCollector issues)
    {
        var texts = new[]
        {
            (location.Name, "name"), (location.Addition, "addition"), (location.Street, "street"),
            (location.PostalCode, "postalCode"), (location.City, "city"),
        };
        var checkable = texts.Aggregate(true, (ok, t) => issues.CheckText(t.Item1, $"{field}.{t.Item2}") && ok);
        var complete = new[] { location.Name, location.Street, location.PostalCode, location.City }
            .All(v => !string.IsNullOrWhiteSpace(v));
        issues.AddIf(checkable && !complete, TenantIssues.GoodsLocationAddressIncomplete, field, location.Name);

        CustomsOfficeRules.Validate(
            location.ExportCustomsOffice, $"{field}.exportCustomsOffice", TenantIssues.ExportCustomsOfficeInvalid, global, issues);

        issues.AddIf(
            !HolidayRegion.TryCreate(location.HolidayRegion).IsSuccess,
            TenantIssues.HolidayRegionInvalid,
            $"{field}.holidayRegion",
            location.HolidayRegion);
    }
}
