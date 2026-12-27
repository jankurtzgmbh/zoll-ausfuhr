namespace ZollAusfuhr.Application.Ports;

/// <summary>Message keys of errors while an export file is created or stored.</summary>
public static class ExportMessageKeys
{
    /// <summary>The file does not conform to the target format; this is a defect, not a data problem. Argument: first deviation.</summary>
    public const string SchemaViolation = "Export_SchemaViolation";

    /// <summary>The output folder is missing in the tenant settings or cannot be used. Argument: folder.</summary>
    public const string FolderInvalid = "Export_FolderInvalid";

    /// <summary>A file with this name exists already. Argument: file name.</summary>
    public const string FileExists = "Export_FileExists";

    /// <summary>The file name would leave the output folder. Argument: file name.</summary>
    public const string OutsideFolder = "Export_OutsideFolder";

    /// <summary>A copy would land in the folder the customs software reads, reached by another path. Arguments: folder of the copy, folder of the declaration files.</summary>
    public const string FolderShared = "Export_FolderShared";

    /// <summary>The folder the customs software reads does not exist or cannot be reached; it is never created. Argument: folder.</summary>
    public const string ImportFolderMissing = "Export_ImportFolderMissing";

    /// <summary>The file could not be written. Argument: folder.</summary>
    public const string WriteFailed = "Export_WriteFailed";

    /// <summary>Package count or load carriers cannot be given for several declarations at once.</summary>
    public const string InputForOneDeclaration = "Export_InputForOneDeclaration";

    /// <summary>Colli, load carriers or freight were given for an invoice that is not the first invoice of a declaration of the document.</summary>
    public const string EntryInvoiceUnknown = "Export_EntryInvoiceUnknown";

    /// <summary>A file to compare is not readable XML or too large. Argument: which file (expected or actual).</summary>
    public const string CompareXmlInvalid = "Compare_XmlInvalid";

    /// <summary>An element that the replay needs is missing or invalid in the file of the previous solution. Argument: element name.</summary>
    public const string ReplayElementMissing = "Replay_ElementMissing";

    /// <summary>No goods location of the tenant has the address of the file. Argument: street, postal code and city.</summary>
    public const string ReplayLocationUnknown = "Replay_LocationUnknown";

    /// <summary>The invoice document yields no declaration with the reference of the file. Argument: reference.</summary>
    public const string ReplayReferenceNotFound = "Replay_ReferenceNotFound";

    /// <summary>The invoice document yields several declarations with the reference of the file (the same invoice number twice). Argument: reference.</summary>
    public const string ReplayReferenceAmbiguous = "Replay_ReferenceAmbiguous";

    /// <summary>The export log of the tenant cannot be read; it could hide an invoice that was exported before. Argument: tenant.</summary>
    public const string LogUnreadable = "Export_LogUnreadable";

    /// <summary>A file of the export log is larger than what is read, so the check for earlier exports would be incomplete. Arguments: tenant, file.</summary>
    public const string LogTooLarge = "Export_LogTooLarge";

    /// <summary>The export log has a line of a newer version of the application. Arguments: tenant, file, line number.</summary>
    public const string LogFromNewerVersion = "Export_LogFromNewerVersion";

    /// <summary>Another export of the tenant is running. Argument: tenant.</summary>
    public const string TenantBusy = "Export_TenantBusy";

    /// <summary>The write failed and files already written could not be removed again: the export stays open. Argument: the files.</summary>
    public const string RollbackFailed = "Export_RollbackFailed";

    /// <summary>
    /// The write failed, and when the files already written were taken back one of them was no longer there: another program (the
    /// customs software) may have picked it up. The files written before it are kept. Arguments: the file that was gone, the files kept.
    /// </summary>
    public const string RollbackFileGone = "Export_RollbackFileGone";

    /// <summary>
    /// The write failed and every file was removed again, but that could not be entered in the export log: the export stands there as
    /// open although nothing was published. Argument: why the write failed.
    /// </summary>
    public const string RolledBackNotLogged = "Export_RolledBackNotLogged";

    /// <summary>The file name cannot be used on Windows (device name, trailing dot or space, ...). Argument: file name.</summary>
    public const string FileNameInvalid = "Export_FileNameInvalid";

    /// <summary>The export cannot be entered in the export log as begun; nothing was published. Argument: tenant.</summary>
    public const string LogNotStarted = "Export_LogNotStarted";

    /// <summary>No open export of the invoice is in the export log. Arguments: invoice number, tenant.</summary>
    public const string NoOpenExport = "Export_NoOpenExport";

    /// <summary>The declaration is not (or no longer) in the state „erzeugt“: {0} invoice numbers, {1} tenant.</summary>
    public const string NoPublishedExport = "Export_NoPublishedExport";

    /// <summary>
    /// An open export is to be cleared as not imported, but its declaration file still waits in the output folder and the customs
    /// software can still pick it up. Arguments: invoice number, file name.
    /// </summary>
    public const string ResolveFileWaiting = "Export_ResolveFileWaiting";

    /// <summary>Clearing as not imported is refused: it cannot be told whether the declaration file still waits in the output folder. Arguments: invoice number, file name, folder.</summary>
    public const string ResolveFolderUnknown = "Export_ResolveFolderUnknown";

    /// <summary>As <see cref="ResolveFolderUnknown"/>, but the folder is on a server that the settings do not name. Arguments: invoices, file name, folder, server.</summary>
    public const string ResolveServerForeign = "Export_ResolveServerForeign";

    /// <summary>The files were written, but the entry in the export log was not. Argument: file name.</summary>
    public const string LogNotWritten = "Export_LogNotWritten";

    /// <summary>The files were written, but remembering the items or the exit customs office failed. Argument: what failed.</summary>
    public const string LearningFailed = "Export_LearningFailed";

    /// <summary>The customs exchange rates cannot be obtained (no connection, or the answer is not usable). Argument: day.</summary>
    public const string RatesUnavailable = "Export_RatesUnavailable";

    /// <summary>The invoice file is not the one that was checked: it changed while the export was running. Argument: file name.</summary>
    public const string DocumentChanged = "Export_DocumentChanged";

    /// <summary>The corrected invoice, read again, does not hold the values of the declaration. Arguments: file name, what differs.</summary>
    public const string CorrectedInvoiceDiffers = "Export_CorrectedInvoiceDiffers";

    /// <summary>The invoices cannot be assigned to the declarations (an invoice number of a declaration is not in the document). Argument: file name.</summary>
    public const string InvoicesNotAssignable = "Export_InvoicesNotAssignable";
}
