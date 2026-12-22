using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>Turns a read error of the export log into the message for the user, who can act on some causes.</summary>
internal static class ExportLogErrors
{
    /// <summary>Gives the error of an operation that needs the whole log and could not read it.</summary>
    /// <param name="tenant">The tenant of the log.</param>
    /// <param name="cause">The error of <see cref="IExportLog.ReadAsync"/>.</param>
    /// <returns>The error, with the key of the cause as technical detail.</returns>
    public static OperationError Unreadable(TenantId tenant, OperationError cause)
    {
        var error = cause.MessageKey switch
        {
            StorageMessageKeys.TooLarge => OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.LogTooLarge, tenant.Value, cause.Arguments[0]),
            StorageMessageKeys.LineNotUnderstood => OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.LogFromNewerVersion, tenant.Value, cause.Arguments[0], cause.Arguments[1]),
            _ => OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.LogUnreadable, tenant.Value),
        };
        return error with { Detail = cause.MessageKey };
    }
}
