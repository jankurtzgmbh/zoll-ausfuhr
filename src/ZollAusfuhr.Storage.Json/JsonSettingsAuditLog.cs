using System.Globalization;
using System.Text;
using System.Text.Json;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Tenants;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.ValueObjects;
using ZollAusfuhr.Storage.Json.Dtos;
using ZollAusfuhr.Storage.Json.Files;

namespace ZollAusfuhr.Storage.Json;

/// <summary>
/// The audit of settings changes in <c>&lt;root&gt;/tenants/&lt;ID&gt;/data/settings-audit.jsonl</c>: JSON Lines, one line per changed value, only
/// ever appended to. The application does not read it; it is for people who look up who changed what.
/// </summary>
public sealed class JsonSettingsAuditLog : ISettingsAuditLog
{
    private const int Attempts = 5;

    private static readonly JsonSerializerOptions LineOptions = new(JsonOptions.Strict) { WriteIndented = false };

    private readonly ConfigurationPaths _paths;
    private readonly TimeSpan _retryDelay;

    /// <summary>Initializes a new instance of the <see cref="JsonSettingsAuditLog"/> class.</summary>
    /// <param name="options">The storage options.</param>
    public JsonSettingsAuditLog(JsonStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _paths = new ConfigurationPaths(options.ConfigRoot);
        _retryDelay = options.LockRetryDelay;
    }

    /// <inheritdoc/>
    public Task<Result> CheckWritableAsync(TenantId tenant, CancellationToken cancellationToken) => WriteAsync(tenant, [], cancellationToken);

    /// <inheritdoc/>
    public Task<Result> AppendAsync(TenantId tenant, IReadOnlyList<SettingsAuditEntry> entries, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var text = string.Concat(entries.Select(entry => JsonSerializer.Serialize(ToDto(entry), LineOptions) + "\n"));
        return WriteAsync(tenant, new UTF8Encoding(false).GetBytes(text), cancellationToken);
    }

    private async Task<Result> WriteAsync(TenantId tenant, byte[] content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        var path = _paths.SettingsAuditFile(tenant);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    // Another process may append at the same moment: it holds the file for a short time only.
                    await using var stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read, 4096, FileOptions.Asynchronous);
                    if (content.Length > 0)
                    {
                        // A crash can leave a last line without its line break: the new line must not grow into it.
                        byte[] separator = EndsWithLineBreak(stream) ? [] : [(byte)'\n'];
                        stream.Seek(0, SeekOrigin.End);
                        await stream.WriteAsync(separator.Concat(content).ToArray(), cancellationToken).ConfigureAwait(false);
                        stream.Flush(flushToDisk: true);
                    }

                    return Result.Success;
                }
                catch (IOException) when (attempt < Attempts)
                {
                    await Task.Delay(_retryDelay, cancellationToken).ConfigureAwait(false);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            var item = $"{ConfigurationPaths.TenantsFolderName}/{tenant.Value}/{ConfigurationPaths.DataFolderName}/{ConfigurationPaths.SettingsAuditFileName}";
            return OperationError.Create(ErrorKind.StorageFailure, StorageMessageKeys.Failure, item) with { Detail = exception.Message };
        }
    }

    private static bool EndsWithLineBreak(FileStream stream)
    {
        if (stream.Length == 0)
        {
            return true;
        }

        stream.Seek(-1, SeekOrigin.End);
        return stream.ReadByte() == '\n';
    }

    private static SettingsAuditEntryDto ToDto(SettingsAuditEntry entry) => new()
    {
        Timestamp = entry.Timestamp.ToString("o", CultureInfo.InvariantCulture),
        User = entry.User,
        Machine = entry.Machine,
        ApplicationVersion = entry.ApplicationVersion,
        Revision = entry.Revision,
        Action = entry.Change.Kind switch
        {
            SettingsChangeKind.Added => "added",
            SettingsChangeKind.Removed => "removed",
            _ => "changed",
        },
        Entry = entry.Change.Entry,
        Field = $"{entry.Change.Section}.{entry.Change.Field}",
        Old = entry.Change.Old,
        New = entry.Change.New,
    };
}
