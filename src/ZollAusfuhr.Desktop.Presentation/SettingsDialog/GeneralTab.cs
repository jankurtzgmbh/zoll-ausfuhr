using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Tenants;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Desktop.Presentation.SettingsDialog;

/// <summary>The tab „Allgemein“: the data of the company, the identifiers, the contact, the folders, the presentation and the rules.</summary>
public sealed class GeneralTab : SettingsFormTab
{
    /// <summary>The name of the value with the letterheads; the window offers to take one from an invoice.</summary>
    public const string LetterheadsField = "letterheads";

    private const string Before = "presentation.workingDaysBeforeCutoff";
    private const string After = "presentation.workingDaysAfterCutoff";
    private const string From = "presentation.timeWindow.from";
    private const string Ahead = "presentation.maxWorkingDaysAhead";

    // The codes of the region of origin (01–16) and the short names of the federal states, for the pick list.
    private static readonly string[] States =
        ["SH", "HH", "NI", "HB", "NW", "HE", "RP", "BW", "BY", "SL", "BE", "BB", "MV", "SN", "ST", "TH"];

    internal GeneralTab(MessageCatalog messages, TenantDraft draft)
        : base("general", "Settings_General", messages, draft)
    {
        Definitions = [.. Company(), .. Identifiers(), .. Contact(), .. Storage(), .. Presentation(), .. Rules()];
    }

    private protected override IReadOnlyList<SettingsField<Tenant>> Definitions { get; }

    // The presentation settings are reported as a whole; the first value that does not fit is shown.
    private protected override string? FieldOf(ValidationIssue issue)
    {
        if (issue.Field != SettingsComparer.Presentation)
        {
            return null;
        }

        var presentation = Tenant.Presentation;
        return presentation.WorkingDaysBeforeCutoff < 1 ? Before
            : presentation.WorkingDaysAfterCutoff < 1 ? After
            : presentation.TimeWindowFrom >= presentation.TimeWindowTo ? From
            : Ahead;
    }

    private static SettingsValues Group(string name) => new(DesktopText.Get("Settings_Group_" + name));

    private static IEnumerable<SettingsField<Tenant>> Company()
    {
        var group = Group("company");
        yield return group.Text("displayName", t => t.DisplayName, (t, v) => t with { DisplayName = v }, "Settings_DisplayNameHint");
        yield return group.Text("legalName", t => t.LegalName, (t, v) => t with { LegalName = v });
        yield return group.Text("logo", t => t.Logo ?? string.Empty, (t, v) => t with { Logo = v.Length == 0 ? null : v }, "Settings_LogoHint");
        yield return group.Lines("markerTexts", t => t.MarkerTexts, (t, v) => t with { MarkerTexts = v }, "Settings_MarkerHint");
        yield return group.Lines(LetterheadsField, t => t.Letterheads, (t, v) => t with { Letterheads = v }, "Settings_LetterheadHint");
    }

    private static IEnumerable<SettingsField<Tenant>> Identifiers()
    {
        var group = Group("customsSoftware");
        static Tenant Write(Tenant t, Func<CustomsSoftwareSettings, CustomsSoftwareSettings> change) => t with { CustomsSoftware = change(t.CustomsSoftware) };
        yield return group.Text("customsSoftware.companyNumber", t => t.CustomsSoftware.CompanyNumber, (t, v) => Write(t, c => c with { CompanyNumber = v }));
        yield return group.Text("customsSoftware.partnerNumber", t => t.CustomsSoftware.PartnerNumber, (t, v) => Write(t, c => c with { PartnerNumber = v }));
        yield return group.Text("customsSoftware.customerNumber", t => t.CustomsSoftware.CustomerNumber, (t, v) => Write(t, c => c with { CustomerNumber = v }));
        yield return group.Text("customsSoftware.eori", t => t.CustomsSoftware.Eori, (t, v) => Write(t, c => c with { Eori = v }));
        yield return group.Text("customsSoftware.branch", t => t.CustomsSoftware.Branch, (t, v) => Write(t, c => c with { Branch = v }));
    }

    private static IEnumerable<SettingsField<Tenant>> Contact()
    {
        var group = Group("contact");
        static Tenant Write(Tenant t, Func<ContactSettings, ContactSettings> change) => t with { Contact = change(t.Contact) };
        yield return group.Text("contact.name", t => t.Contact.Name, (t, v) => Write(t, c => c with { Name = v }));
        yield return group.Text("contact.phone", t => t.Contact.Phone, (t, v) => Write(t, c => c with { Phone = v }));
        yield return group.Text("contact.email", t => t.Contact.Email, (t, v) => Write(t, c => c with { Email = v }));
    }

    private static IEnumerable<SettingsField<Tenant>> Storage()
    {
        var group = Group("storage");
        static Tenant Write(Tenant t, Func<StorageSettings, StorageSettings> change) => t with { Storage = change(t.Storage) };
        yield return group.Text("storage.declarations", t => t.Storage.DeclarationsFolder, (t, v) => Write(t, s => s with { DeclarationsFolder = v }), "Settings_FolderHint");
        yield return group.Text("storage.invoices", t => t.Storage.InvoicesFolder, (t, v) => Write(t, s => s with { InvoicesFolder = v }), "Settings_FolderHint");
        yield return group.Text("storage.xmlArchive", t => t.Storage.XmlArchiveFolder, (t, v) => Write(t, s => s with { XmlArchiveFolder = v }), "Settings_ArchiveHint");
        yield return group.Text("storage.invoiceFileName", t => t.Storage.InvoiceFileNamePattern, (t, v) => Write(t, s => s with { InvoiceFileNamePattern = v }), "Settings_FileNameHint");
    }

    private static IEnumerable<SettingsField<Tenant>> Presentation()
    {
        var group = Group("presentation");
        static Tenant Write(Tenant t, Func<PresentationSettings, PresentationSettings> change) => t with { Presentation = change(t.Presentation) };
        yield return group.Time("presentation.cutoffTime", t => t.Presentation.CutoffTime, (t, v) => Write(t, p => p with { CutoffTime = v }), "Settings_CutoffHint");
        yield return group.WholeNumber(Before, t => t.Presentation.WorkingDaysBeforeCutoff, (t, v) => Write(t, p => p with { WorkingDaysBeforeCutoff = v }));
        yield return group.WholeNumber(After, t => t.Presentation.WorkingDaysAfterCutoff, (t, v) => Write(t, p => p with { WorkingDaysAfterCutoff = v }));
        yield return group.Time(From, t => t.Presentation.TimeWindowFrom, (t, v) => Write(t, p => p with { TimeWindowFrom = v }));
        yield return group.Time("presentation.timeWindow.to", t => t.Presentation.TimeWindowTo, (t, v) => Write(t, p => p with { TimeWindowTo = v }));
        yield return group.Days("presentation.closureDays", t => t.Presentation.ClosureDays, (t, v) => Write(t, p => p with { ClosureDays = v }), "Settings_ClosureHint");
        yield return group.WholeNumber(Ahead, t => t.Presentation.MaxWorkingDaysAhead, (t, v) => Write(t, p => p with { MaxWorkingDaysAhead = v }), "Settings_AheadHint");
    }

    private static IEnumerable<SettingsField<Tenant>> Rules()
    {
        var group = Group("rules");
        static Tenant Write(Tenant t, Func<TenantRules, TenantRules> change) => t with { Rules = change(t.Rules) };
        yield return group.Text("rules.freightItemPattern", t => t.Rules.FreightItemPattern, (t, v) => Write(t, r => r with { FreightItemPattern = v }), "Settings_FreightHint");
        yield return group.Number("rules.loadCarrierWeightKg", t => t.Rules.LoadCarrierWeightKg, (t, v) => Write(t, r => r with { LoadCarrierWeightKg = v }));
        yield return group.Choice(
            "rules.defaultFederalStateOfOrigin",
            [.. States.Select((state, index) => new SettingsChoice(
                (index + 1).ToString("00", System.Globalization.CultureInfo.InvariantCulture),
                DesktopText.Format("Settings_CodeAndName", (index + 1).ToString("00", System.Globalization.CultureInfo.InvariantCulture), DesktopText.Get("Region_" + state))))],
            t => t.Rules.DefaultFederalStateOfOrigin,
            (t, v) => Write(t, r => r with { DefaultFederalStateOfOrigin = v }));
        yield return group.Text("rules.incotermFallback", t => t.Rules.IncotermFallback, (t, v) => Write(t, r => r with { IncotermFallback = v }), "Settings_IncotermHint");
        yield return group.Choice(
            "rules.defaultConsignee",
            [.. Enum.GetValues<ConsigneeSource>().Select(source => new SettingsChoice(source.ToString(), DesktopText.Get("Settings_Consignee_" + source)))],
            t => t.Rules.DefaultConsignee.ToString(),
            (t, v) => Write(t, r => r with { DefaultConsignee = Enum.Parse<ConsigneeSource>(v) }));
        yield return group.Choice(
            "rules.shipmentDeclaration",
            [.. Enum.GetValues<ShipmentDeclarationMode>().Select(mode => new SettingsChoice(mode.ToString(), DesktopText.Get("Settings_Shipment_" + mode)))],
            t => t.Rules.ShipmentDeclaration.ToString(),
            (t, v) => Write(t, r => r with { ShipmentDeclaration = Enum.Parse<ShipmentDeclarationMode>(v) }));
        yield return group.Lines("rules.specialUnitHsPrefixes", t => t.Rules.SpecialUnitHsPrefixes, (t, v) => Write(t, r => r with { SpecialUnitHsPrefixes = v }), "Settings_SpecialUnitHint");
        yield return group.Number("rules.valueToleranceEur", t => t.Rules.ValueToleranceEur, (t, v) => Write(t, r => r with { ValueToleranceEur = v }));
        yield return group.Number("rules.weightTolerancePercent", t => t.Rules.WeightTolerancePercent, (t, v) => Write(t, r => r with { WeightTolerancePercent = v }));
    }
}
