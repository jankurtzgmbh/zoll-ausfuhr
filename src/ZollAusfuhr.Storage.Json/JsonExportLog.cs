using System.Globalization;
using System.Text;
using System.Text.Json;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Declarations;
using ZollAusfuhr.Domain.ValueObjects;
using ZollAusfuhr.Storage.Json.Dtos;
using ZollAusfuhr.Storage.Json.Files;
using ZollAusfuhr.Storage.Json.Mapping;

namespace ZollAusfuhr.Storage.Json;

/// <summary>
/// The export log in <c>&lt;root&gt;/tenants/&lt;ID&gt;/data/export-log.jsonl</c>: JSON Lines, one entry per line, only ever appended to.
/// A line is written in one piece, so a crash leaves at most a damaged last line, which is reported with its line number.
/// </summary>
public sealed class JsonExportLog : IExportLog
{
    // About 400 bytes per entry: room for many tens of thousands of exports.
    private const int SizeFactor = 32;
    private const int Attempts = 5;

    private static readonly JsonSerializerOptions LineOptions = new(JsonOptions.Strict) { WriteIndented = false };

    private readonly ConfigurationPaths _paths;
    private readonly long _maxBytes;
    private readonly TimeSpan _retryDelay;

    /// <summary>Initializes a new instance of the <see cref="JsonExportLog"/> class.</summary>
    /// <param name="options">The storage options; the size limit of the log is 32 times <see cref="JsonStorageOptions.MaxFileBytes"/>.</param>
    public JsonExportLog(JsonStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _paths = new ConfigurationPaths(options.ConfigRoot);
        _maxBytes = options.MaxFileBytes * SizeFactor;
        _retryDelay = options.LockRetryDelay;
    }

    /// <inheritdoc/>
    public async Task<Result<IReadOnlyList<ExportLogEntry>>> ReadAsync(TenantId tenant, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        var path = _paths.ExportLogFile(tenant);
        var itemName = ItemName(tenant);
        try
        {
            if (!File.Exists(path))
            {
                return Array.Empty<ExportLogEntry>();
            }

            var info = new FileInfo(path);
            if (info.Length > _maxBytes)
            {
                return OperationError.Create(ErrorKind.Invalid, StorageMessageKeys.TooLarge, itemName, _maxBytes);
            }

            var entries = new List<ExportLogEntry>();
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 4096, FileOptions.Asynchronous);
            using var reader = new StreamReader(stream, new UTF8Encoding(false));
            var lineNumber = 0;
            while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
            {
                lineNumber++;
                if (line.Length == 0)
                {
                    continue;
                }

                try
                {
                    entries.Add(ToDomain(JsonSerializer.Deserialize<ExportLogEntryDto>(line, LineOptions)));
                }
                catch (Exception exception) when (exception is JsonException or MappingException)
                {
                    return OperationError.Create(ErrorKind.Invalid, StorageMessageKeys.InvalidContentAtLine, itemName, lineNumber) with { Detail = exception.Message };
                }
            }

            return entries;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new OperationError(ErrorKind.StorageFailure, StorageMessageKeys.Failure, [itemName, exception.Message]);
        }
    }

    /// <inheritdoc/>
    public async Task<Result> AppendAsync(TenantId tenant, ExportLogEntry entry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        ArgumentNullException.ThrowIfNull(entry);
        var path = _paths.ExportLogFile(tenant);
        var itemName = ItemName(tenant);
        var bytes = new UTF8Encoding(false).GetBytes(JsonSerializer.Serialize(ToDto(entry), LineOptions) + "\n");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    // Another process may append at the same moment: it holds the file for a short time only.
                    await using var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read, 4096, FileOptions.Asynchronous);
                    await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
                    stream.Flush(flushToDisk: true);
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
            return new OperationError(ErrorKind.StorageFailure, StorageMessageKeys.Failure, [itemName, exception.Message]);
        }
    }

    private static string ItemName(TenantId tenant) =>
        $"{ConfigurationPaths.TenantsFolderName}/{tenant.Value}/{ConfigurationPaths.DataFolderName}/{ConfigurationPaths.ExportLogFileName}";

    private static ExportLogEntryDto ToDto(ExportLogEntry entry) => new()
    {
        Timestamp = entry.Timestamp.ToString("o", CultureInfo.InvariantCulture),
        User = entry.User,
        Machine = entry.Machine,
        ApplicationVersion = entry.ApplicationVersion,
        InvoiceNumbers = [.. entry.InvoiceNumbers],
        DeliveryNoteReference = entry.DeliveryNoteReference,
        Destination = entry.Destination,
        Value = entry.Value,
        Currency = entry.Currency,
        GrossMassKilograms = entry.GrossMassKilograms,
        PreferenceMode = entry.PreferenceMode,
        FileName = entry.FileName,
        InvoiceFileName = entry.InvoiceFileName.Length == 0 ? null : entry.InvoiceFileName,
        EmbeddedFonts = entry.EmbeddedFonts.Count == 0 ? null : [.. entry.EmbeddedFonts],
        AcceptedWarnings = [.. entry.AcceptedWarnings],
    };

    private static ExportLogEntry ToDomain(ExportLogEntryDto? dto)
    {
        if (dto is null)
        {
            throw new MappingException("entry");
        }

        if (!DateTimeOffset.TryParseExact(dto.Timestamp, "o", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var timestamp))
        {
            throw new MappingException("timestamp");
        }

        return new ExportLogEntry
        {
            Timestamp = timestamp,
            User = dto.User ?? throw new MappingException("user"),
            Machine = dto.Machine ?? throw new MappingException("machine"),
            ApplicationVersion = dto.ApplicationVersion ?? throw new MappingException("applicationVersion"),
            InvoiceNumbers = dto.InvoiceNumbers ?? throw new MappingException("invoiceNumbers"),
            DeliveryNoteReference = dto.DeliveryNoteReference ?? string.Empty,
            Destination = dto.Destination ?? throw new MappingException("destination"),
            Value = dto.Value ?? throw new MappingException("value"),
            Currency = dto.Currency ?? throw new MappingException("currency"),
            GrossMassKilograms = dto.GrossMassKilograms ?? throw new MappingException("grossMassKilograms"),
            PreferenceMode = dto.PreferenceMode ?? throw new MappingException("preferenceMode"),
            FileName = dto.FileName ?? throw new MappingException("fileName"),
            InvoiceFileName = dto.InvoiceFileName ?? string.Empty,
            EmbeddedFonts = dto.EmbeddedFonts ?? [],
            AcceptedWarnings = dto.AcceptedWarnings ?? [],
        };
    }
}
