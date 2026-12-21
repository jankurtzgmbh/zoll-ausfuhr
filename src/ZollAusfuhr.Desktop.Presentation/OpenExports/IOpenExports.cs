namespace ZollAusfuhr.Desktop.Presentation.OpenExports;

/// <summary>Lists and clears the open exports of a tenant with the same code as <c>declaration resolve</c>.</summary>
public interface IOpenExports
{
    /// <summary>Lists the open exports; nothing is changed.</summary>
    /// <param name="tenantId">The code of the tenant.</param>
    /// <param name="cancellationToken">Cancels the listing.</param>
    Task<OpenExportsView> ListAsync(string tenantId, CancellationToken cancellationToken);

    /// <summary>Enters in the export log whether the customs software has the declaration of an open export.</summary>
    /// <param name="tenantId">The code of the tenant.</param>
    /// <param name="row">The open export the user chose.</param>
    /// <param name="imported">Whether the customs software has the declaration.</param>
    /// <param name="cancellationToken">Cancels the clearing before anything is entered.</param>
    Task<OpenExportClearing> ClearAsync(string tenantId, OpenExportRow row, bool imported, CancellationToken cancellationToken);
}
