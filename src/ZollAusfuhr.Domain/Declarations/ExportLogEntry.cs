namespace ZollAusfuhr.Domain.Declarations;

/// <summary>
/// One line of the export log of a tenant (specification 10): who exported which declaration when, and with which warnings
/// accepted on purpose. The log is also the memory that warns about an invoice that was exported before.
/// </summary>
public sealed record ExportLogEntry
{
    /// <summary>Gets the time of the export.</summary>
    public required DateTimeOffset Timestamp { get; init; }

    /// <summary>Gets the Windows account that exported.</summary>
    public required string User { get; init; }

    /// <summary>Gets the machine that exported.</summary>
    public required string Machine { get; init; }

    /// <summary>Gets the version of the application.</summary>
    public required string ApplicationVersion { get; init; }

    /// <summary>Gets the numbers of all invoices of the declaration.</summary>
    public required IReadOnlyList<string> InvoiceNumbers { get; init; }

    /// <summary>Gets the delivery note numbers, separated by commas; empty if there is none.</summary>
    public string DeliveryNoteReference { get; init; } = string.Empty;

    /// <summary>Gets the destination country.</summary>
    public required string Destination { get; init; }

    /// <summary>Gets the value of the declaration in the invoice currency.</summary>
    public required decimal Value { get; init; }

    /// <summary>Gets the currency of <see cref="Value"/>.</summary>
    public required string Currency { get; init; }

    /// <summary>Gets the gross mass in kilograms.</summary>
    public required decimal GrossMassKilograms { get; init; }

    /// <summary>Gets the preference mode that applies to the destination.</summary>
    public required string PreferenceMode { get; init; }

    /// <summary>Gets the name of the file that was written (without folder).</summary>
    public required string FileName { get; init; }

    /// <summary>Gets the name of the corrected invoice file that was written with the declaration (without folder); empty in entries made before the invoice was written together with the declaration.</summary>
    public string InvoiceFileName { get; init; } = string.Empty;

    /// <summary>Gets the fonts in which the corrected invoice shows new text, e.g. <c>Arial-BoldMT (installed)</c>, <c>NotoSans-Regular (bundled)</c> or <c>Arial-BoldMT (invoice)</c> (the font of the invoice itself); empty if no text was inserted or in entries made before the font was logged.</summary>
    public IReadOnlyList<string> EmbeddedFonts { get; init; } = [];

    /// <summary>Gets the name of the archive copy of the declaration file (without folder); empty in lines written before publishing and in entries made before the copy was logged.</summary>
    public string ArchiveFileName { get; init; } = string.Empty;

    /// <summary>
    /// Gets the full path of the output folder the declaration file was written to; empty in entries made before the folder was logged.
    /// Clearing an open export looks there, not in the folder that the tenant has configured today.
    /// </summary>
    public string DeclarationFolder { get; init; } = string.Empty;

    /// <summary>Gets the full path of the folder the corrected invoice was written to; empty in entries made before the folder was logged (the history then looks in the folder configured today).</summary>
    public string InvoiceFolder { get; init; } = string.Empty;

    /// <summary>Gets the full path of the folder the archive copy of the declaration file was written to; empty in entries made before the folder was logged (the history then looks in the folder configured today).</summary>
    public string ArchiveFolder { get; init; } = string.Empty;

    /// <summary>Gets the day whose customs exchange rate was used; <see langword="null"/> if no foreign currency was converted (and in entries made before the rate was logged).</summary>
    public DateOnly? RateDay { get; init; }

    /// <summary>Gets the customs exchange rates used for the foreign currencies of the declaration, with their period of validity; empty if none was used.</summary>
    public IReadOnlyList<ExportLogRate> Rates { get; init; } = [];

    /// <summary>Gets the codes of the warnings that the user accepted on purpose.</summary>
    public IReadOnlyList<string> AcceptedWarnings { get; init; } = [];

    /// <summary>Gets the accepted warnings with their text and the invoices they are about; empty in entries made before the texts were logged.</summary>
    public IReadOnlyList<ExportLogWarning> AcceptedWarningDetails { get; init; } = [];

    /// <summary>Gets what the line says about the declaration; lines written before the state was logged are <see cref="ExportLogStatus.Published"/>.</summary>
    public ExportLogStatus Status { get; init; } = ExportLogStatus.Published;

    /// <summary>
    /// Gets the identifier of the export that wrote the line; all lines of one export share it, and with <see cref="FileName"/> it names
    /// one declaration of the export. Empty in lines written before the state was logged.
    /// </summary>
    public string OperationId { get; init; } = string.Empty;
}
