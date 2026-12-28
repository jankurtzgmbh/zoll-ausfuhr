using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Tenants;

/// <summary>
/// Finds the values that differ between two states of the settings of a tenant, for the audit and for the question before saving. Entries are
/// recognised by their name or code; one that was renamed is recognised by its other values. The order of the entries does not count.
/// </summary>
public static class SettingsComparer
{
    /// <summary>The section of the goods locations.</summary>
    public const string GoodsLocations = "goodsLocations";

    /// <summary>The section of the destination countries.</summary>
    public const string DestinationCountries = "destinationCountries";

    /// <summary>The section of the names, the logo, the marker texts and the letterheads.</summary>
    public const string General = "tenant";

    /// <summary>The section of the identifiers in the customs software.</summary>
    public const string CustomsSoftware = "customsSoftware";

    /// <summary>The section of the contact person.</summary>
    public const string Contact = "contact";

    /// <summary>The section of the folders and the file name.</summary>
    public const string Storage = "storage";

    /// <summary>The section of the presentation date rules.</summary>
    public const string Presentation = "presentation";

    /// <summary>The section of the preference and its statement texts.</summary>
    public const string Preference = "preference";

    /// <summary>The section of the business rules.</summary>
    public const string Rules = "rules";

    private const string ListSeparator = "; ";

    // The single values, each in one section, in the order the audit names them.
    private static readonly (string Section, string Field, Func<Tenant, string> Read)[] ValueFields =
    [
        (General, "displayName", t => t.DisplayName),
        (General, "legalName", t => t.LegalName),
        (General, "logo", t => t.Logo ?? string.Empty),
        (General, "markerTexts", t => string.Join(ListSeparator, t.MarkerTexts)),
        (General, "letterheads", t => string.Join(ListSeparator, t.Letterheads)),
        (CustomsSoftware, "companyNumber", t => t.CustomsSoftware.CompanyNumber),
        (CustomsSoftware, "partnerNumber", t => t.CustomsSoftware.PartnerNumber),
        (CustomsSoftware, "customerNumber", t => t.CustomsSoftware.CustomerNumber),
        (CustomsSoftware, "eori", t => t.CustomsSoftware.Eori),
        (CustomsSoftware, "branch", t => t.CustomsSoftware.Branch),
        (Contact, "name", t => t.Contact.Name),
        (Contact, "phone", t => t.Contact.Phone),
        (Contact, "email", t => t.Contact.Email),
        (Storage, "declarations", t => t.Storage.DeclarationsFolder),
        (Storage, "invoices", t => t.Storage.InvoicesFolder),
        (Storage, "invoiceFileName", t => t.Storage.InvoiceFileNamePattern),
        (Storage, "xmlArchive", t => t.Storage.XmlArchiveFolder),
        (Presentation, "cutoffTime", t => SettingsText.Time(t.Presentation.CutoffTime)),
        (Presentation, "workingDaysBeforeCutoff", t => SettingsText.Number(t.Presentation.WorkingDaysBeforeCutoff)),
        (Presentation, "workingDaysAfterCutoff", t => SettingsText.Number(t.Presentation.WorkingDaysAfterCutoff)),
        (Presentation, "timeWindow.from", t => SettingsText.Time(t.Presentation.TimeWindowFrom)),
        (Presentation, "timeWindow.to", t => SettingsText.Time(t.Presentation.TimeWindowTo)),
        (Presentation, "closureDays", t => string.Join(ListSeparator, t.Presentation.ClosureDays.Select(SettingsText.Day))),
        (Presentation, "maxWorkingDaysAhead", t => SettingsText.Number(t.Presentation.MaxWorkingDaysAhead)),
        (Preference, "defaultMode", t => t.Preference.DefaultMode.ToString()),
        (Preference, "defaultLanguage", t => t.Preference.DefaultLanguage),
        (Preference, "valueThresholdEur", t => t.Preference.ValueThresholdEur is { } limit ? SettingsText.Number(limit) : string.Empty),
        (Preference, "aboveThresholdMode", t => t.Preference.AboveThresholdMode.ToString()),
        (Rules, "freightItemPattern", t => t.Rules.FreightItemPattern),
        (Rules, "loadCarrierWeightKg", t => SettingsText.Number(t.Rules.LoadCarrierWeightKg)),
        (Rules, "packagesText", t => t.Rules.PackagesText),
        (Rules, "packagesTextRepacked", t => t.Rules.PackagesTextRepacked),
        (Rules, "specialUnitHsPrefixes", t => string.Join(ListSeparator, t.Rules.SpecialUnitHsPrefixes)),
        (Rules, "defaultFederalStateOfOrigin", t => t.Rules.DefaultFederalStateOfOrigin),
        (Rules, "incotermFallback", t => t.Rules.IncotermFallback),
        (Rules, "defaultConsignee", t => t.Rules.DefaultConsignee.ToString()),
        (Rules, "shipmentDeclaration", t => t.Rules.ShipmentDeclaration.ToString()),
        (Rules, "valueToleranceEur", t => SettingsText.Number(t.Rules.ValueToleranceEur)),
        (Rules, "weightTolerancePercent", t => SettingsText.Number(t.Rules.WeightTolerancePercent)),
    ];

    // The first value of a list is the one that names the entry.
    private static readonly (string Field, Func<GoodsLocation, string> Read)[] LocationFields =
    [
        ("name", l => l.Name),
        ("addition", l => l.Addition),
        ("street", l => l.Street),
        ("postalCode", l => l.PostalCode),
        ("city", l => l.City),
        ("exportCustomsOffice", l => l.ExportCustomsOffice),
        ("holidayRegion", l => l.HolidayRegion),
        ("isDefault", l => l.IsDefault ? "true" : "false"),
    ];

    private static readonly (string Field, Func<DestinationCountry, string> Read)[] DestinationFields =
    [
        ("country", d => d.Country),
        ("exitCustomsOffice", d => d.ExitCustomsOffice),
        ("transit", d => string.Join(", ", d.Transit)),
        ("transportMode", d => d.TransportMode),
        ("preference.mode", d => d.Preference?.Mode.ToString() ?? string.Empty),
        ("preference.language", d => d.Preference?.Language ?? string.Empty),
        ("preference.statement", d => d.Preference?.Statement ?? string.Empty),
        ("preference.aboveThresholdMode", d => d.Preference?.AboveThresholdMode?.ToString() ?? string.Empty),
        ("remark", d => d.Remark),
    ];

    /// <summary>Compares the editable settings of two states of a tenant.</summary>
    /// <param name="before">The state before.</param>
    /// <param name="after">The state after.</param>
    /// <returns>One change per value that differs; empty if nothing changed.</returns>
    public static IReadOnlyList<SettingsChange> Compare(Tenant before, Tenant after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        return
        [
            .. from field in ValueFields
               let old = field.Read(before)
               let changed = field.Read(after)
               where !string.Equals(old, changed, StringComparison.Ordinal)
               select new SettingsChange(SettingsChangeKind.Changed, field.Section, string.Empty, field.Field, old, changed),
            .. CompareStatements(before.Preference, after.Preference),
            .. Compare(GoodsLocations, before.GoodsLocations, after.GoodsLocations, LocationFields),
            .. Compare(DestinationCountries, before.DestinationCountries, after.DestinationCountries, DestinationFields),
        ];
    }

    // One value per text, named after its key, e.g. „statements[ApprovedExporter.de]“.
    private static IEnumerable<SettingsChange> CompareStatements(PreferenceSettings before, PreferenceSettings after) =>
        from key in before.Statements.Keys.Union(after.Statements.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal)
        let old = before.Statements.GetValueOrDefault(key, string.Empty)
        let changed = after.Statements.GetValueOrDefault(key, string.Empty)
        where !string.Equals(old, changed, StringComparison.Ordinal)
        select new SettingsChange(SettingsChangeKind.Changed, Preference, string.Empty, $"statements[{key}]", old, changed);

    private static List<SettingsChange> Compare<T>(
        string section, IReadOnlyList<T> before, IReadOnlyList<T> after, (string Field, Func<T, string> Read)[] fields)
    {
        var key = fields[0].Read;
        var removed = before.ToList();
        var added = new List<T>();
        var changes = new List<SettingsChange>();
        foreach (var entry in after)
        {
            if (!TakeMatch(removed, old => string.Equals(key(old), key(entry), StringComparison.OrdinalIgnoreCase), out var old))
            {
                added.Add(entry);
                continue;
            }

            changes.AddRange(Changed(section, old, entry, fields));
        }

        foreach (var entry in added)
        {
            changes.AddRange(TakeMatch(removed, old => IsRenamed(old, entry, fields), out var old)
                ? Changed(section, old, entry, fields)
                : Whole(SettingsChangeKind.Added, section, entry, fields));
        }

        changes.AddRange(removed.SelectMany(entry => Whole(SettingsChangeKind.Removed, section, entry, fields)));
        return changes;
    }

    private static bool TakeMatch<T>(List<T> candidates, Predicate<T> matches, [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out T match)
    {
        var index = candidates.FindIndex(matches);
        if (index < 0)
        {
            match = default;
            return false;
        }

        match = candidates[index];
        candidates.RemoveAt(index);
        return true;
    }

    // More than half of the filled values are the same: the entry got another name and is not a new one.
    private static bool IsRenamed<T>(T old, T entry, (string Field, Func<T, string> Read)[] fields)
    {
        var filled = fields.Select(f => (Old: f.Read(old), New: f.Read(entry))).Where(v => v.Old.Length > 0 || v.New.Length > 0).ToList();
        return filled.Count(v => string.Equals(v.Old, v.New, StringComparison.Ordinal)) * 2 > filled.Count;
    }

    private static IEnumerable<SettingsChange> Changed<T>(string section, T old, T entry, (string Field, Func<T, string> Read)[] fields) =>
        from field in fields
        let before = field.Read(old)
        let after = field.Read(entry)
        where !string.Equals(before, after, StringComparison.Ordinal)
        select new SettingsChange(SettingsChangeKind.Changed, section, fields[0].Read(old), field.Field, before, after);

    private static IEnumerable<SettingsChange> Whole<T>(
        SettingsChangeKind kind, string section, T entry, (string Field, Func<T, string> Read)[] fields) =>
        from field in fields
        let value = field.Read(entry)
        where value.Length > 0
        select new SettingsChange(
            kind,
            section,
            fields[0].Read(entry),
            field.Field,
            kind == SettingsChangeKind.Removed ? value : null,
            kind == SettingsChangeKind.Added ? value : null);
}
