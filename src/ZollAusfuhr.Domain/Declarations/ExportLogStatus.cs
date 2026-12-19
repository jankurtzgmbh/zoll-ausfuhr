namespace ZollAusfuhr.Domain.Declarations;

/// <summary>
/// What a line of the export log says about one declaration of an export. An export writes <see cref="Started"/> before any file is
/// published and <see cref="Published"/> or <see cref="RolledBack"/> afterwards; the last line of a declaration is its state.
/// </summary>
public enum ExportLogStatus
{
    /// <summary>The declaration file is published (the customs software may have imported it). Lines written before the state was logged mean this.</summary>
    Published,

    /// <summary>The export began: the declaration file is about to be published. Without a later line the export was interrupted and its result is open.</summary>
    Started,

    /// <summary>Writing failed and every file of the export was removed again: nothing was published.</summary>
    RolledBack,

    /// <summary>An open export was cleared by hand: the customs software has the declaration.</summary>
    ResolvedImported,

    /// <summary>An open export was cleared by hand: the customs software does not have the declaration.</summary>
    ResolvedNotImported,
}
