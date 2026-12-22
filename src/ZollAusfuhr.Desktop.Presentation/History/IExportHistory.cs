namespace ZollAusfuhr.Desktop.Presentation.History;

/// <summary>Reads the history of a tenant from its export log, and enters that a declaration did not arrive in the customs software.</summary>
public interface IExportHistory
{
    /// <summary>Reads every declaration of the export log.</summary>
    /// <param name="tenantId">The code of the tenant.</param>
    /// <param name="cancellationToken">Cancels the reading.</param>
    Task<HistoryView> ListAsync(string tenantId, CancellationToken cancellationToken);

    /// <summary>Says where the files of one declaration are and whether they are still there.</summary>
    /// <param name="tenantId">The code of the tenant.</param>
    /// <param name="row">The declaration.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    Task<IReadOnlyList<HistoryFileRow>> FilesAsync(string tenantId, HistoryRow row, CancellationToken cancellationToken);

    /// <summary>Enters in the export log that the customs software does not have a declaration in the state „erzeugt“.</summary>
    /// <param name="tenantId">The code of the tenant.</param>
    /// <param name="row">The declaration.</param>
    /// <param name="cancellationToken">Cancels the operation before anything is entered.</param>
    Task<HistoryMarking> MarkNotImportedAsync(string tenantId, HistoryRow row, CancellationToken cancellationToken);
}
