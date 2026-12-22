using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Ports;

/// <summary>The audit of settings changes of a tenant (specification 10), only ever appended to.</summary>
public interface ISettingsAuditLog
{
    /// <summary>Checks that the audit can be written, so that settings are not saved without a trace.</summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Success, or the error of opening the audit.</returns>
    Task<Result> CheckWritableAsync(TenantId tenant, CancellationToken cancellationToken);

    /// <summary>Appends the changes of one save, one line per changed value.</summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="entries">The changes.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Success, or the error of writing.</returns>
    Task<Result> AppendAsync(TenantId tenant, IReadOnlyList<SettingsAuditEntry> entries, CancellationToken cancellationToken);
}
