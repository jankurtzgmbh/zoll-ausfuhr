using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Desktop.Presentation.SettingsDialog;

/// <summary>The tab „Präferenz und Texte“: the preference defaults, the statement texts and the package texts of the invoice.</summary>
public sealed class PreferenceTextsTab : SettingsFormTab
{
    private const string Mode = "preference.defaultMode";
    private const string Language = "preference.defaultLanguage";
    private const string Threshold = "preference.valueThresholdEur";

    private static readonly string[] Languages = ["de", "en"];

    internal PreferenceTextsTab(MessageCatalog messages, TenantDraft draft)
        : base("preferenceTexts", "Settings_Preference", messages, draft)
    {
        var defaults = new SettingsValues(DesktopText.Get("Settings_Group_defaults"));
        var statements = new SettingsValues(DesktopText.Get("Settings_Group_statements"));
        var packages = new SettingsValues(DesktopText.Get("Settings_Group_packages"));
        Definitions =
        [
            defaults.Choice(
                Mode,
                [.. Enum.GetValues<PreferenceMode>().Select(ModeChoice)],
                t => t.Preference.DefaultMode.ToString(),
                (t, v) => Write(t, p => p with { DefaultMode = Enum.Parse<PreferenceMode>(v) })),
            defaults.Choice(
                Language,
                [.. Languages.Select(language => new SettingsChoice(language, DesktopText.Get("Language_" + language)))],
                t => t.Preference.DefaultLanguage,
                (t, v) => Write(t, p => p with { DefaultLanguage = v })),
            defaults.OptionalNumber(
                Threshold, t => t.Preference.ValueThresholdEur, (t, v) => Write(t, p => p with { ValueThresholdEur = v }), "Settings_ThresholdHint"),
            defaults.Choice(
                "preference.aboveThresholdMode",
                [ModeChoice(PreferenceMode.RegisteredExporter), ModeChoice(PreferenceMode.MovementCertificate), ModeChoice(PreferenceMode.None)],
                t => t.Preference.AboveThresholdMode.ToString(),
                (t, v) => Write(t, p => p with { AboveThresholdMode = Enum.Parse<PreferenceMode>(v) })),
            .. from mode in Enum.GetValues<PreferenceMode>().Where(PreferenceSettings.RequiresStatement)
               from language in Languages
               select Statement(statements, mode, language),
            packages.Text("rules.packagesText", t => t.Rules.PackagesText, (t, v) => t with { Rules = t.Rules with { PackagesText = v } }, "Settings_PackagesHint"),
            packages.Text(
                "rules.packagesTextRepacked",
                t => t.Rules.PackagesTextRepacked,
                (t, v) => t with { Rules = t.Rules with { PackagesTextRepacked = v } },
                "Settings_PackagesHint"),
        ];
    }

    private protected override IReadOnlyList<SettingsField<Tenant>> Definitions { get; }

    // The rule for countries without their own one is reported as „preference“; the missing text or the language is what has to be entered.
    private protected override string? FieldOf(ValidationIssue issue) => issue.Field switch
    {
        "preference" when issue.Code == TenantIssues.PreferenceStatementMissing.Code => StatementName((string)issue.Arguments[0]!),
        "preference" => Mode,
        "preference.language" => Language,
        _ => null,
    };

    private static string StatementName(string key) => $"preference.statements[{key}]";

    private static SettingsChoice ModeChoice(PreferenceMode mode) => new(mode.ToString(), DestinationCountriesTab.ModeText(mode));

    private static Tenant Write(Tenant tenant, Func<PreferenceSettings, PreferenceSettings> change) => tenant with { Preference = change(tenant.Preference) };

    private static SettingsField<Tenant> Statement(SettingsValues group, PreferenceMode mode, string language)
    {
        var key = PreferenceSettings.StatementKey(mode, language);
        return group.LongText(
            StatementName(key),
            t => t.Preference.Statements.GetValueOrDefault(key, string.Empty),
            (t, v) => Write(t, p =>
            {
                var texts = new Dictionary<string, string>(p.Statements, StringComparer.Ordinal);
                if (v.Length == 0)
                {
                    texts.Remove(key);
                }
                else
                {
                    texts[key] = v;
                }

                return p with { Statements = texts };
            }),
            mode == PreferenceMode.WithoutAuthorisation ? null : "Settings_NumberInTextHint");
    }
}
