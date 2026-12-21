namespace ZollAusfuhr.Desktop.Presentation.History;

/// <summary>Reads the history of a tenant from its export log (nothing is written).</summary>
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
}
