using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Tenants;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Domain.Calendar;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Desktop.Presentation.SettingsDialog;

/// <summary>The tab „Warenorte“: where the goods are presented to customs.</summary>
public sealed class GoodsLocationsTab : SettingsListTab<GoodsLocation>
{
    private const string NameField = "name";
    private const string DefaultField = "isDefault";

    internal GoodsLocationsTab(LoadedTenantSettings settings, MessageCatalog messages)
        : base(SettingsComparer.GoodsLocations, "Settings_Locations", messages, settings.Tenant.GoodsLocations)
    {
        var offices = CustomsOffices.Choices(settings.Global);
        Definitions =
        [
            new(NameField, "Settings_Location_name", SettingsInputKind.Text, l => l.Name, (l, v) => l with { Name = v })
            {
                Hint = _ => DesktopText.Get("Settings_Location_nameHint"),
            },
            new("addition", "Settings_Location_addition", SettingsInputKind.Text, l => l.Addition, (l, v) => l with { Addition = v })
            {
                Hint = _ => DesktopText.Get("Settings_Location_additionHint"),
            },
            new("street", "Settings_Location_street", SettingsInputKind.Text, l => l.Street, (l, v) => l with { Street = v }),
            new("postalCode", "Settings_Location_postalCode", SettingsInputKind.Text, l => l.PostalCode, (l, v) => l with { PostalCode = v }),
            new("city", "Settings_Location_city", SettingsInputKind.Text, l => l.City, (l, v) => l with { City = v }),
            new("exportCustomsOffice", "Settings_Location_exportCustomsOffice", SettingsInputKind.Code, l => l.ExportCustomsOffice, (l, v) => l with { ExportCustomsOffice = v })
            {
                Choices = offices,
                Hint = l => CustomsOffices.Hint(settings.Global, l.ExportCustomsOffice),
            },
            new("holidayRegion", "Settings_Location_holidayRegion", SettingsInputKind.Choice, l => l.HolidayRegion.Trim().ToUpperInvariant(), (l, v) => l with { HolidayRegion = v })
            {
                Choices = [.. HolidayRegion.Codes.Select(code => new SettingsChoice(code, DesktopText.Get("Region_" + code[3..])))],
                Hint = _ => DesktopText.Get("Settings_Location_holidayRegionHint"),
            },
            new(DefaultField, "Settings_Location_isDefault", SettingsInputKind.Check, l => l.IsDefault ? SettingsFieldView.Yes : SettingsFieldView.No, (l, v) => l with { IsDefault = v == SettingsFieldView.Yes })
            {
                Hint = _ => DesktopText.Get("Settings_Location_isDefaultHint"),
            },
        ];
    }

    private protected override IReadOnlyList<SettingsField<GoodsLocation>> Definitions { get; }

    // The first location is the default at once; there is nothing else to choose from.
    private protected override GoodsLocation NewEntry() => new() { IsDefault = Entries.Count == 0 };

    private protected override string NameOf(GoodsLocation entry) =>
        string.IsNullOrWhiteSpace(entry.Name) ? DesktopText.Get("Settings_Locations_New") : entry.Name;

    private protected override string DetailsOf(GoodsLocation entry) =>
        entry.IsDefault ? DesktopText.Format("Settings_Locations_Default", entry.City).Trim(' ', ',') : entry.City;

    // An incomplete address is shown at the first value that is missing.
    private protected override string FieldOf(ValidationIssue issue, GoodsLocation entry) =>
        string.IsNullOrWhiteSpace(entry.Name) ? NameField
        : string.IsNullOrWhiteSpace(entry.Street) ? "street"
        : string.IsNullOrWhiteSpace(entry.PostalCode) ? "postalCode"
        : "city";

    // Exactly one location is the default: ticking one takes the tick from the others.
    private protected override void AfterWrite(IList<GoodsLocation> all, int row, string field)
    {
        if (field != DefaultField || !all[row].IsDefault)
        {
            return;
        }

        for (var index = 0; index < all.Count; index++)
        {
            if (index != row)
            {
                all[index] = all[index] with { IsDefault = false };
            }
        }
    }
}
