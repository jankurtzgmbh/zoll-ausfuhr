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
/// The next append saves a damaged last line aside (<c>export-log.damaged-&lt;time&gt;.txt</c>) and removes it from the log.
/// Each line carries the state of its declaration (<c>status</c>) and the export it belongs to (<c>operationId</c>); lines without
/// them were written before and mean a published declaration.
/// </summary>
public sealed class JsonExportLog : IExportLog
{
    // About 400 bytes per entry: room for many tens of thousands of exports.
    private const int SizeFactor = 32;
    private const int Attempts = 5;
    private const int ReserveAttempts = 300;
    private const string ReservationFileName = "export.lock";

    private static readonly JsonSerializerOptions LineOptions = new(JsonOptions.Strict) { WriteIndented = false };

    // The states as they stand in the file; a line without a state was written before states were logged and means "published".
    private static readonly (ExportLogStatus Status, string Text)[] StatusTexts =
    [
        (ExportLogStatus.Published, "published"),
        (ExportLogStatus.Started, "started"),
        (ExportLogStatus.RolledBack, "rolledBack"),
        (ExportLogStatus.ResolvedImported, "resolvedImported"),
        (ExportLogStatus.ResolvedNotImported, "resolvedNotImported"),
    ];

    private readonly ConfigurationPaths _paths;
    private readonly long _maxBytes;
    private readonly TimeSpan _retryDelay;
    private readonly TimeProvider _clock;

    /// <summary>Initializes a new instance of the <see cref="JsonExportLog"/> class.</summary>
    /// <param name="options">The storage options; the size limit of the log is 32 times <see cref="JsonStorageOptions.MaxFileBytes"/>.</param>
    /// <param name="clock">The clock for the names of archive files; <see langword="null"/> takes the system clock.</param>
    public JsonExportLog(JsonStorageOptions options, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        _paths = new ConfigurationPaths(options.ConfigRoot);
        _maxBytes = options.MaxFileBytes * SizeFactor;
        _retryDelay = options.LockRetryDelay;
        _clock = clock ?? TimeProvider.System;
    }

    /// <inheritdoc/>
    public async Task<Result<ExportLogRead>> ReadAsync(TenantId tenant, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        var path = _paths.ExportLogFile(tenant);
        try
        {
            var entries = new List<ExportLogEntry>();
            var problems = new List<string>();
            foreach (var file in LogFiles(path))
            {
                var read = await ReadFileAsync(file, ItemName(tenant, Path.GetFileName(file)), entries, problems, cancellationToken).ConfigureAwait(false);
                if (!read.IsSuccess)
                {
                    return read.Error!;
                }
            }

            return new ExportLogRead(entries, problems);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new OperationError(ErrorKind.StorageFailure, StorageMessageKeys.Failure, [ItemName(tenant, ConfigurationPaths.ExportLogFileName), exception.Message]);
        }
    }

    /// <inheritdoc/>
    public async Task<Result> AppendAsync(TenantId tenant, ExportLogEntry entry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        ArgumentNullException.ThrowIfNull(entry);
        var path = _paths.ExportLogFile(tenant);
        var itemName = ItemName(tenant, ConfigurationPaths.ExportLogFileName);
        var bytes = new UTF8Encoding(false).GetBytes(JsonSerializer.Serialize(ToDto(entry), LineOptions) + "\n");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    // Another process may append at the same moment: it holds the file for a short time only.
                    RotateIfLarge(path);
                    await using var stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read, 4096, FileOptions.Asynchronous);
                    // A crash can leave a damaged last line: it is saved aside and cut off, so it never ends up in the middle of the log.
                    // A last line that is valid but lacks its line break only gets the break: the new entry must not grow into it.
                    var separator = await RepairTailAsync(stream, path, cancellationToken).ConfigureAwait(false) ? "\n"u8.ToArray() : [];
                    stream.Seek(0, SeekOrigin.End);
                    await stream.WriteAsync(separator.Concat(bytes).ToArray(), cancellationToken).ConfigureAwait(false);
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

    /// <inheritdoc/>
    public async Task<Result<IAsyncDisposable>> ReserveAsync(TenantId tenant, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        var path = Path.Combine(Path.GetDirectoryName(_paths.ExportLogFile(tenant))!, ReservationFileName);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    // The operating system releases the lock if the process ends; the file stays and is empty.
                    return new Reservation(new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.None));
                }
                catch (IOException) when (attempt < ReserveAttempts)
                {
                    await Task.Delay(_retryDelay, cancellationToken).ConfigureAwait(false);
                }
            }
        }
        catch (IOException)
        {
            return OperationError.Create(ErrorKind.Conflict, ExportMessageKeys.TenantBusy, tenant.Value);
        }
        catch (UnauthorizedAccessException exception)
        {
            return new OperationError(ErrorKind.StorageFailure, StorageMessageKeys.Failure, [ItemName(tenant, ReservationFileName), exception.Message]);
        }
    }

    // The log and its archives: older archive files first, the current file last.
    private static IEnumerable<string> LogFiles(string current)
    {
        var folder = Path.GetDirectoryName(current)!;
        if (Directory.Exists(folder))
        {
            var stem = Path.GetFileNameWithoutExtension(current);
            var extension = Path.GetExtension(current);
            // Archives of the same second are numbered (-2, -3, ...) after the first one; a plain ordinal order would put "-2" before it.
            foreach (var archive in Directory.EnumerateFiles(folder, $"{stem}.*{extension}").OrderBy(file => ArchiveKey(file).Stamp, StringComparer.Ordinal).ThenBy(file => ArchiveKey(file).Number))
            {
                yield return archive;
            }
        }

        if (File.Exists(current))
        {
            yield return current;
        }
    }

    // "export-log.<stamp>.jsonl" or "export-log.<stamp>-<number>.jsonl": the stamp orders, the number (1 for none) breaks the tie.
    private static (string Stamp, int Number) ArchiveKey(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        var middle = name[(name.IndexOf('.', StringComparison.Ordinal) + 1)..];
        var dash = middle.LastIndexOf('-');
        return dash > 0 && int.TryParse(middle.AsSpan(dash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? (middle[..dash], number)
            : (middle, 1);
    }

    private async Task<Result> ReadFileAsync(
        string path, string itemName, List<ExportLogEntry> entries, List<string> problems, CancellationToken cancellationToken)
    {
        if (new FileInfo(path).Length > _maxBytes)
        {
            // Not reading is safer than reading without a limit; the user is told that the check for earlier exports is incomplete.
            problems.Add(FormattableString.Invariant($"{itemName} (> {_maxBytes:N0} Byte)"));
            return Result.Success;
        }

        var lines = new List<string>();
        await using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 4096, FileOptions.Asynchronous))
        using (var reader = new StreamReader(stream, new UTF8Encoding(false)))
        {
            while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
            {
                lines.Add(line);
            }
        }

        var last = lines.FindLastIndex(line => line.Length > 0);
        for (var index = 0; index < lines.Count; index++)
        {
            if (lines[index].Length == 0)
            {
                continue;
            }

            try
            {
                entries.Add(ToDomain(JsonSerializer.Deserialize<ExportLogEntryDto>(lines[index], LineOptions)));
            }
            catch (Exception exception) when (exception is JsonException or MappingException)
            {
                // The last line is what an interrupted write leaves behind; a damaged line in the middle is real damage.
                if (index == last)
                {
                    problems.Add(FormattableString.Invariant($"{itemName}, Zeile {index + 1}"));
                    continue;
                }

                return OperationError.Create(ErrorKind.Invalid, StorageMessageKeys.InvalidContentAtLine, itemName, index + 1) with { Detail = exception.Message };
            }
        }

        return Result.Success;
    }

    // A log that reached half the size limit is moved aside and a new one is started; the archives are read with it.
    private void RotateIfLarge(string path)
    {
        if (!File.Exists(path) || new FileInfo(path).Length < _maxBytes / 2)
        {
            return;
        }

        var stem = Path.GetFileNameWithoutExtension(path);
        var extension = Path.GetExtension(path);
        var folder = Path.GetDirectoryName(path)!;
        var stamp = _clock.GetUtcNow().ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        var archive = Path.Combine(folder, $"{stem}.{stamp}{extension}");
        for (var number = 2; File.Exists(archive); number++)
        {
            archive = Path.Combine(folder, $"{stem}.{stamp}-{number}{extension}");
        }

        File.Move(path, archive);
    }

    // Looks at the last line before an entry is appended. A damaged one is copied to "export-log.damaged-<time>.txt" next to the log
    // and removed from it (the copy is written first, so nothing is lost). Returns whether a line break must be written first.
    private async Task<bool> RepairTailAsync(FileStream stream, string path, CancellationToken cancellationToken)
    {
        if (stream.Length == 0 || stream.Length > _maxBytes)
        {
            // Too large to look at: the read reports it, as before.
            return stream.Length > 0 && !EndsWithLineBreak(stream);
        }

        var content = new byte[stream.Length];
        stream.Seek(0, SeekOrigin.Begin);
        await stream.ReadExactlyAsync(content, cancellationToken).ConfigureAwait(false);
        var end = content.Length;
        while (end > 0 && content[end - 1] is (byte)'\n' or (byte)'\r')
        {
            end--;
        }

        if (end == 0)
        {
            // Only empty lines.
            stream.SetLength(0);
            return false;
        }

        var start = Array.LastIndexOf(content, (byte)'\n', end - 1) + 1;
        var line = Encoding.UTF8.GetString(content, start, end - start);
        var endsWithLineBreak = content[^1] == (byte)'\n';
        try
        {
            ToDomain(JsonSerializer.Deserialize<ExportLogEntryDto>(line, LineOptions));
            return !endsWithLineBreak;
        }
        catch (Exception exception) when (exception is JsonException or MappingException)
        {
            var stem = Path.GetFileNameWithoutExtension(path);
            var stamp = _clock.GetUtcNow().ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
            var aside = Path.Combine(Path.GetDirectoryName(path)!, $"{stem}.damaged-{stamp}.txt");
            for (var number = 2; File.Exists(aside); number++)
            {
                aside = Path.Combine(Path.GetDirectoryName(path)!, $"{stem}.damaged-{stamp}-{number}.txt");
            }

            await File.WriteAllBytesAsync(aside, content.AsMemory(start, content.Length - start).ToArray(), cancellationToken).ConfigureAwait(false);
            stream.SetLength(start);
            return false;
        }
    }

    private static bool EndsWithLineBreak(FileStream stream)
    {
        stream.Seek(-1, SeekOrigin.End);
        var last = stream.ReadByte();
        return last == '\n';
    }

    private sealed class Reservation(FileStream stream) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => stream.DisposeAsync();
    }

    private static string ItemName(TenantId tenant, string fileName) =>
        $"{ConfigurationPaths.TenantsFolderName}/{tenant.Value}/{ConfigurationPaths.DataFolderName}/{fileName}";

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
        ArchiveFileName = entry.ArchiveFileName.Length == 0 ? null : entry.ArchiveFileName,
        DeclarationFolder = entry.DeclarationFolder.Length == 0 ? null : entry.DeclarationFolder,
        InvoiceFolder = entry.InvoiceFolder.Length == 0 ? null : entry.InvoiceFolder,
        ArchiveFolder = entry.ArchiveFolder.Length == 0 ? null : entry.ArchiveFolder,
        RateDay = entry.RateDay?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        Rates = entry.Rates.Count == 0
            ? null
            : [.. entry.Rates.Select(rate => new ExportLogRateDto
            {
                Currency = rate.Currency,
                UnitsPerEuro = rate.UnitsPerEuro,
                ValidFrom = rate.ValidFrom.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                ValidTo = rate.ValidTo.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            })],
        AcceptedWarnings = [.. entry.AcceptedWarnings],
        Status = StatusText(entry.Status),
        OperationId = entry.OperationId.Length == 0 ? null : entry.OperationId,
    };

    private static string StatusText(ExportLogStatus status) => StatusTexts.Single(pair => pair.Status == status).Text;

    private static ExportLogStatus ParseStatus(string? text)
    {
        if (text is null)
        {
            return ExportLogStatus.Published;
        }

        foreach (var (status, known) in StatusTexts)
        {
            if (string.Equals(text, known, StringComparison.Ordinal))
            {
                return status;
            }
        }

        throw new MappingException("status");
    }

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
            ArchiveFileName = dto.ArchiveFileName ?? string.Empty,
            DeclarationFolder = dto.DeclarationFolder ?? string.Empty,
            InvoiceFolder = dto.InvoiceFolder ?? string.Empty,
            ArchiveFolder = dto.ArchiveFolder ?? string.Empty,
            RateDay = dto.RateDay is null ? null : ParseDay(dto.RateDay, "rateDay"),
            Rates = [.. (dto.Rates ?? []).Select(rate => new ExportLogRate(
                rate.Currency ?? throw new MappingException("rates.currency"),
                rate.UnitsPerEuro ?? throw new MappingException("rates.unitsPerEuro"),
                ParseDay(rate.ValidFrom, "rates.validFrom"),
                ParseDay(rate.ValidTo, "rates.validTo")))],
            AcceptedWarnings = dto.AcceptedWarnings ?? [],
            Status = ParseStatus(dto.Status),
            OperationId = dto.OperationId ?? string.Empty,
        };
    }

    private static DateOnly ParseDay(string? text, string field) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : throw new MappingException(field);
}
