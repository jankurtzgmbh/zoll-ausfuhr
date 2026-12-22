namespace ZollAusfuhr.Domain.Declarations;

/// <summary>One declaration of the export log.</summary>
/// <param name="Current">The last line; its <see cref="ExportLogEntry.Status"/> is the state. If the export was cleared by hand, its time, user and machine are those of the clearing.</param>
/// <param name="Export">The last line of the export itself: who exported, when and where. The same as <paramref name="Current"/> unless the export was cleared.</param>
public sealed record LoggedDeclaration(ExportLogEntry Current, ExportLogEntry Export)
{
    /// <summary>Gets a value indicating whether somebody cleared the export by hand.</summary>
    public bool Cleared => Current.Status is ExportLogStatus.ResolvedImported or ExportLogStatus.ResolvedNotImported;
}
