namespace ZollAusfuhr.Desktop.Presentation.Entries;

/// <summary>A value the dialog asks for.</summary>
public enum EntryField
{
    /// <summary>Number of packages (Colli).</summary>
    Packages,

    /// <summary>Goods were repacked.</summary>
    Repacked,

    /// <summary>Number of load carriers.</summary>
    LoadCarriers,

    /// <summary>Freight costs.</summary>
    Freight,

    /// <summary>Exit customs office.</summary>
    ExitCustomsOffice,

    /// <summary>Goods location.</summary>
    GoodsLocation,

    /// <summary>Preference statement of an invoice; the index names the invoice.</summary>
    Statement,

    /// <summary>Packages of a declaration; the index names the row.</summary>
    DeclarationPackages,

    /// <summary>Load carriers of a declaration; the index names the row.</summary>
    DeclarationLoadCarriers,

    /// <summary>Freight of a declaration; the index names the row.</summary>
    DeclarationFreight,

    /// <summary>Net mass of an item row; the index names the row.</summary>
    NetMass,
}

/// <summary>The packages, load carriers and freight of one declaration, as typed.</summary>
/// <param name="Invoice">The number of the first invoice of the declaration.</param>
/// <param name="Packages">The packages.</param>
/// <param name="LoadCarriers">The load carriers.</param>
/// <param name="Freight">The freight.</param>
/// <param name="PackagesMissing">The check lacks the packages.</param>
/// <param name="LoadCarriersMissing">The check lacks the load carriers.</param>
public sealed record DeclarationRow(string Invoice, string Packages, string LoadCarriers, string Freight, bool PackagesMissing, bool LoadCarriersMissing);

/// <summary>The texts of one declaration row as they stand in the fields.</summary>
/// <param name="Packages">The packages.</param>
/// <param name="LoadCarriers">The load carriers.</param>
/// <param name="Freight">The freight.</param>
public sealed record DeclarationDraft(string Packages, string LoadCarriers, string Freight);

/// <summary>A preference statement row of the dialog: one per invoice.</summary>
/// <param name="Invoice">The invoice number.</param>
/// <param name="Destination">The destination country, or empty.</param>
/// <param name="DefaultText">The text printed by default; empty if the destination prints none.</param>
/// <param name="Text">The text the user chose; empty for the default.</param>
public sealed record StatementRow(string Invoice, string Destination, string DefaultText, string Text);

/// <summary>A net mass row of the dialog: one item row that prints no net mass.</summary>
/// <param name="Invoice">The invoice number.</param>
/// <param name="Position">The position as printed.</param>
/// <param name="Description">The description, or empty.</param>
/// <param name="Text">The net mass the user gave in kg, or empty.</param>
public sealed record NetMassRow(string Invoice, string Position, string Description, string Text);

/// <summary>What the dialog shows, and the texts in its fields. The form builds exactly this and holds no rule.</summary>
public sealed record ManualEntriesLayout
{
    /// <summary>Gets the title of the dialog, with the file name.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Gets whether the check lacks the packages.</summary>
    public bool PackagesMissing { get; init; }

    /// <summary>Gets whether the check lacks the load carriers.</summary>
    public bool LoadCarriersMissing { get; init; }

    /// <summary>Gets whether the check lacks an exit customs office.</summary>
    public bool ExitCustomsOfficeMissing { get; init; }

    /// <summary>Gets the packages as typed.</summary>
    public string Packages { get; init; } = string.Empty;

    /// <summary>Gets whether the goods were repacked.</summary>
    public bool Repacked { get; init; }

    /// <summary>Gets the load carriers as typed.</summary>
    public string LoadCarriers { get; init; } = string.Empty;

    /// <summary>Gets the freight as typed.</summary>
    public string Freight { get; init; } = string.Empty;

    /// <summary>Gets the exit customs office as typed.</summary>
    public string ExitCustomsOffice { get; init; } = string.Empty;

    /// <summary>Gets the goods locations to choose from; the first entry is „Standard des Mandanten“ and means none chosen.</summary>
    public IReadOnlyList<string> GoodsLocations { get; init; } = [];

    /// <summary>Gets the position of the chosen goods location in <see cref="GoodsLocations"/>.</summary>
    public int GoodsLocationIndex { get; init; }

    /// <summary>
    /// Gets the packages, load carriers and freight per declaration, one row per invoice; empty for a document of one declaration, which uses the
    /// fields above.
    /// </summary>
    public IReadOnlyList<DeclarationRow> Declarations { get; init; } = [];

    /// <summary>Gets the preference statement rows.</summary>
    public IReadOnlyList<StatementRow> Statements { get; init; } = [];

    /// <summary>Gets the net mass rows; empty if every item row has a net mass.</summary>
    public IReadOnlyList<NetMassRow> NetMasses { get; init; } = [];

    /// <summary>Gets the field to put the cursor in first: the first one the check lacks, otherwise the packages.</summary>
    public EntryField FirstFocus { get; init; }
}

/// <summary>The texts as they stand in the fields of the dialog, to be checked and turned into a <see cref="ManualInput"/>.</summary>
public sealed record ManualEntriesDraft
{
    /// <summary>Gets the packages as typed.</summary>
    public string Packages { get; init; } = string.Empty;

    /// <summary>Gets whether the goods were repacked.</summary>
    public bool Repacked { get; init; }

    /// <summary>Gets the load carriers as typed.</summary>
    public string LoadCarriers { get; init; } = string.Empty;

    /// <summary>Gets the freight as typed.</summary>
    public string Freight { get; init; } = string.Empty;

    /// <summary>Gets the exit customs office as typed.</summary>
    public string ExitCustomsOffice { get; init; } = string.Empty;

    /// <summary>Gets the chosen goods location (position in the list; 0 = standard).</summary>
    public int GoodsLocationIndex { get; init; }

    /// <summary>Gets the values as typed, one per <see cref="ManualEntriesLayout.Declarations"/> row.</summary>
    public IReadOnlyList<DeclarationDraft> Declarations { get; init; } = [];

    /// <summary>Gets the statements as typed, one per <see cref="ManualEntriesLayout.Statements"/> row.</summary>
    public IReadOnlyList<string> Statements { get; init; } = [];

    /// <summary>Gets the net masses as typed, one per <see cref="ManualEntriesLayout.NetMasses"/> row.</summary>
    public IReadOnlyList<string> NetMasses { get; init; } = [];
}

/// <summary>A problem with one field of the dialog.</summary>
/// <param name="Field">The field.</param>
/// <param name="Index">The row for <see cref="EntryField.Statement"/> and <see cref="EntryField.NetMass"/>, otherwise 0.</param>
/// <param name="Text">The German text of the problem.</param>
public sealed record EntryProblem(EntryField Field, int Index, string Text);

/// <summary>The result of checking a draft.</summary>
/// <param name="Input">The input, or <see langword="null"/> if there are problems.</param>
/// <param name="Problems">What is wrong, in the order of the dialog.</param>
public sealed record ManualEntriesResult(ManualInput? Input, IReadOnlyList<EntryProblem> Problems);
