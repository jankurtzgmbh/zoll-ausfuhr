using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Tenants;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Desktop.Presentation.SettingsDialog;

/// <summary>The tab „Länder“: exit customs office, route, mode of transport and preference per destination country.</summary>
public sealed class DestinationCountriesTab : SettingsListTab<DestinationCountry>
{
    private const string ModeField = "preference.mode";
    private const string StatementField = "preference.statement";
    private const string AboveField = "preference.aboveThresholdMode";

    // Road, as version 1.0.3 fills in for a new country.
    private const string DefaultTransportMode = "3";

    private static readonly char[] TransitSeparators = [' ', ',', ';'];

    private readonly GlobalSettings global;
    private readonly Func<PreferenceSettings> preference;
    private readonly IReadOnlyList<DestinationCountry> saved;

    // The preference of the tenant is read when it is needed: it can be edited in another tab of the same window.
    internal DestinationCountriesTab(LoadedTenantSettings settings, MessageCatalog messages, Func<PreferenceSettings> preference)
        : base(SettingsComparer.DestinationCountries, "Settings_Countries", messages, settings.Tenant.DestinationCountries)
    {
        global = settings.Global;
        this.preference = preference;
        saved = settings.Tenant.DestinationCountries;
        Definitions =
        [
            new("country", "Settings_Country_country", SettingsInputKind.Code, d => d.Country, (d, v) => d with { Country = v })
            {
                Choices = CountryChoices(),
                Hint = d => CountryName(d.Country) ?? DesktopText.Get("Settings_Country_countryHint"),
            },
            new("exitCustomsOffice", "Settings_Country_exitCustomsOffice", SettingsInputKind.Code, d => d.ExitCustomsOffice, (d, v) => d with { ExitCustomsOffice = v })
            {
                Choices = CustomsOffices.Choices(global),
                Hint = d => CustomsOffices.Hint(global, d.ExitCustomsOffice),
            },
            new("transit", "Settings_Country_transit", SettingsInputKind.Text, d => string.Join(", ", d.Transit), (d, v) => d with { Transit = Codes(v) })
            {
                Hint = _ => DesktopText.Get("Settings_Country_transitHint"),
            },
            new("transportMode", "Settings_Country_transportMode", SettingsInputKind.Choice, d => d.TransportMode, (d, v) => d with { TransportMode = v })
            {
                Hint = _ => DesktopText.Get("Settings_Country_transportModeHint"),
                Choices = [.. "12345789".Select(digit => new SettingsChoice(digit.ToString(), DesktopText.Get("TransportMode_" + digit)))],
            },
            new(ModeField, "Settings_Country_preferenceMode", SettingsInputKind.Choice, d => d.Preference?.Mode.ToString() ?? string.Empty, WriteMode)
            {
                Choices = [new(string.Empty, DesktopText.Get("Settings_TenantDefault")), .. Enum.GetValues<PreferenceMode>().Select(Choice)],
                Hint = d => d.Preference is null ? DesktopText.Format("Settings_TenantDefaultIs", ModeText(preference().DefaultMode)) : string.Empty,
            },
            new("preference.language", "Settings_Country_preferenceLanguage", SettingsInputKind.Choice, d => d.Preference?.Language ?? string.Empty, (d, v) => WithRule(d, rule => rule with { Language = v }))
            {
                Choices = [new("de", DesktopText.Get("Language_de")), new("en", DesktopText.Get("Language_en"))],
                Enabled = PrintsStatement,
            },
            new(StatementField, "Settings_Country_preferenceStatement", SettingsInputKind.LongText, d => d.Preference?.Statement ?? string.Empty, (d, v) => WithRule(d, rule => rule with { Statement = v.Length == 0 ? null : v }))
            {
                Hint = StatementHint,
                Enabled = d => PrintsStatement(d) || d.Preference?.Statement is not null,
            },
            new(AboveField, "Settings_Country_aboveThreshold", SettingsInputKind.Choice, d => d.Preference?.AboveThresholdMode?.ToString() ?? string.Empty, (d, v) => WithRule(d, rule => rule with { AboveThresholdMode = v.Length == 0 ? null : Enum.Parse<PreferenceMode>(v) }))
            {
                Choices =
                [
                    new(string.Empty, DesktopText.Get("Settings_TenantDefault")),
                    Choice(PreferenceMode.RegisteredExporter),
                    Choice(PreferenceMode.MovementCertificate),
                    Choice(PreferenceMode.None),
                ],
                Hint = AboveHint,
                Enabled = d => d.Preference is { Mode: PreferenceMode.WithoutAuthorisation } or { AboveThresholdMode: not null },
            },
            new("remark", "Settings_Country_remark", SettingsInputKind.Text, d => d.Remark, (d, v) => d with { Remark = v }),
        ];
    }

    private protected override IReadOnlyList<SettingsField<DestinationCountry>> Definitions { get; }

    // A country keeps its own statement text when the preference or the language is changed; the text of one procedure must not be printed
    // under another one unnoticed (decision 2026-12-27).
    internal override IEnumerable<string> Questions =>
        Entries.Where(KeepsStatement).Select(entry => DesktopText.Format("Settings_Country_StatementKept", NameOf(entry)));

    private protected override DestinationCountry NewEntry() => new() { TransportMode = DefaultTransportMode };

    private protected override string NameOf(DestinationCountry entry) =>
        string.IsNullOrWhiteSpace(entry.Country) ? DesktopText.Get("Settings_Countries_New")
        : CountryName(entry.Country) is { } name ? DesktopText.Format("Settings_CodeAndName", entry.Country, name)
        : entry.Country;

    private protected override string DetailsOf(DestinationCountry entry) => entry.ExitCustomsOffice;

    // A missing text can be entered here as the text of the country; the text for above the value limit belongs to the tenant.
    private protected override string FieldOf(ValidationIssue issue, DestinationCountry entry) =>
        entry.Preference is { } rule && issue.Code == TenantIssues.PreferenceStatementMissing.Code
            ? Equals(issue.Arguments[0], PreferenceSettings.StatementKey(rule.Mode, rule.Language)) ? StatementField : AboveField
            : ModeField;

    private static SettingsChoice Choice(PreferenceMode mode) => new(mode.ToString(), ModeText(mode));

    internal static string ModeText(PreferenceMode mode) => DesktopText.Get(mode switch
    {
        PreferenceMode.ApprovedExporter => "Export_PreferenceApproved",
        PreferenceMode.RegisteredExporter => "Export_PreferenceRegistered",
        PreferenceMode.WithoutAuthorisation => "Export_PreferenceWithout",
        PreferenceMode.MovementCertificate => "Export_PreferenceCertificate",
        _ => "Export_PreferenceNone",
    });

    private static bool PrintsStatement(DestinationCountry destination) =>
        destination.Preference is { } rule && PreferenceSettings.RequiresStatement(rule.Mode);

    private static DestinationCountry WithRule(DestinationCountry destination, Func<DestinationPreference, DestinationPreference> change) =>
        destination.Preference is { } rule ? destination with { Preference = change(rule) } : destination;

    private static string[] Codes(string text) => text.Split(TransitSeparators, StringSplitOptions.RemoveEmptyEntries);

    private DestinationCountry WriteMode(DestinationCountry destination, string value)
    {
        if (value.Length == 0)
        {
            return destination with { Preference = null };
        }

        var mode = Enum.Parse<PreferenceMode>(value);
        return destination with
        {
            Preference = destination.Preference is { } rule ? rule with { Mode = mode } : new DestinationPreference(mode, preference().DefaultLanguage),
        };
    }

    private string StatementHint(DestinationCountry destination)
    {
        if (!PrintsStatement(destination))
        {
            return string.Empty;
        }

        if (KeepsStatement(destination))
        {
            return DesktopText.Get("Settings_Country_StatementKeptHint");
        }

        var text = preference().StatementFor(destination.Preference!.Mode, destination.Preference.Language);
        return string.IsNullOrWhiteSpace(text) ? DesktopText.Get("Settings_StatementNone") : DesktopText.Format("Settings_StatementDefault", text);
    }

    // Whether the text of the country is still the saved one although the preference or the language it was written for has changed.
    private bool KeepsStatement(DestinationCountry destination) =>
        PrintsStatement(destination)
        && !string.IsNullOrWhiteSpace(destination.Preference!.Statement)
        && saved.FirstOrDefault(country => string.Equals(country.Country, destination.Country.Trim(), StringComparison.OrdinalIgnoreCase))?.Preference is { } before
        && string.Equals(before.Statement?.Trim(), destination.Preference.Statement.Trim(), StringComparison.Ordinal)
        && (before.Mode != destination.Preference.Mode || before.Language != destination.Preference.Language);

    private string AboveHint(DestinationCountry destination) =>
        destination.Preference is { Mode: PreferenceMode.WithoutAuthorisation, AboveThresholdMode: null }
            ? DesktopText.Format("Settings_TenantDefaultIs", ModeText(preference().AboveThresholdMode))
            : string.Empty;

    // The countries the catalogue knows by name and that can be a destination of an export declaration.
    private List<SettingsChoice> CountryChoices() =>
        [.. global.CountryNames
            .DistinctBy(country => country.Value, StringComparer.Ordinal)
            .Where(country => !global.EuMemberStates.Contains(country.Value, StringComparer.Ordinal))
            .OrderBy(country => country.Value, StringComparer.Ordinal)
            .Select(country => new SettingsChoice(country.Value, DesktopText.Format("Settings_CodeAndName", country.Value, country.Key)))];

    private string? CountryName(string code) =>
        global.CountryNames.FirstOrDefault(country => string.Equals(country.Value, code.Trim(), StringComparison.OrdinalIgnoreCase)).Key;
}
