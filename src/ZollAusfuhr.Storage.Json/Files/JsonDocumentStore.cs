using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Storage.Json.Schema;

namespace ZollAusfuhr.Storage.Json.Files;

/// <summary>Reads and writes one kind of configuration file: size limit, schema migration, lock and revision check.</summary>
/// <typeparam name="TDto">The file format type.</typeparam>
internal sealed class JsonDocumentStore<TDto>(JsonStorageOptions options, TimeProvider timeProvider, SchemaMigrator migrator)
{
    private const string RevisionProperty = "revision";

    private static readonly JsonDocumentOptions ParseOptions = new()
    {
        AllowTrailingCommas = false,
        CommentHandling = JsonCommentHandling.Disallow,
        MaxDepth = 16,
    };

    public int CurrentSchemaVersion => migrator.CurrentVersion;

    public async Task<Result<TDto>> ReadAsync(string path, string itemName, CancellationToken cancellationToken)
    {
        var parsed = await ParseAsync(path, itemName, cancellationToken).ConfigureAwait(false);
        if (!parsed.IsSuccess)
        {
            return parsed.Error!;
        }

        var migrated = migrator.Migrate(parsed.Value, itemName);
        if (!migrated.IsSuccess)
        {
            return migrated.Error!;
        }

        try
        {
            var dto = parsed.Value.Deserialize<TDto>(JsonOptions.Strict);
            return dto is null ? Invalid(itemName, "null") : dto;
        }
        catch (JsonException exception)
        {
            return Invalid(itemName, exception.Message);
        }
    }

    public async Task<Result<long>> WriteAsync(
        string path, string itemName, long expectedRevision, Func<long, TDto> build, CancellationToken cancellationToken)
    {
        try
        {
            // The lock file lives next to the target, so the folder of a new tenant must exist first.
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failure(itemName, exception);
        }

        var acquired = await FileLock.AcquireAsync(path, itemName, options, timeProvider, cancellationToken).ConfigureAwait(false);
        if (!acquired.IsSuccess)
        {
            return acquired.Error!;
        }

        using var fileLock = acquired.Value;
        var current = await CurrentRevisionAsync(path, itemName, cancellationToken).ConfigureAwait(false);
        if (!current.IsSuccess)
        {
            return current.Error!;
        }

        if (current.Value != expectedRevision)
        {
            return OperationError.Create(
                ErrorKind.Conflict, StorageMessageKeys.Conflict, itemName, Text(expectedRevision), Text(current.Value));
        }

        var newRevision = current.Value + 1;
        var content = JsonSerializer.SerializeToUtf8Bytes(build(newRevision), JsonOptions.Strict);
        return await WriteContentAsync(path, itemName, content, newRevision, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<long>> WriteContentAsync(
        string path, string itemName, byte[] content, long newRevision, CancellationToken cancellationToken)
    {
        if (content.LongLength > options.MaxFileBytes)
        {
            return TooLarge(itemName);
        }

        try
        {
            await AtomicFile.WriteAsync(path, content, cancellationToken).ConfigureAwait(false);
            return newRevision;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failure(itemName, exception);
        }
    }

    /// <summary>Reads only the revision so that files of older schema versions can be overwritten after migration.</summary>
    private async Task<Result<long>> CurrentRevisionAsync(string path, string itemName, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            return 0L;
        }

        var parsed = await ParseAsync(path, itemName, cancellationToken).ConfigureAwait(false);
        if (!parsed.IsSuccess)
        {
            return parsed.Error!;
        }

        return parsed.Value[RevisionProperty] switch
        {
            null => 0L,
            JsonValue value when value.TryGetValue(out long revision) && revision >= 0 => revision,
            _ => Invalid(itemName, RevisionProperty),
        };
    }

    private async Task<Result<JsonObject>> ParseAsync(string path, string itemName, CancellationToken cancellationToken)
    {
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists)
            {
                return OperationError.Create(ErrorKind.NotFound, StorageMessageKeys.NotFound, itemName);
            }

            if (file.Length > options.MaxFileBytes)
            {
                return TooLarge(itemName);
            }

            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.Asynchronous);
            var node = await JsonNode.ParseAsync(stream, documentOptions: ParseOptions, cancellationToken: cancellationToken).ConfigureAwait(false);
            return node is JsonObject document ? document : Invalid(itemName, "root");
        }
        catch (JsonException exception)
        {
            return Invalid(itemName, exception.Message);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failure(itemName, exception);
        }
    }

    private OperationError TooLarge(string itemName) =>
        OperationError.Create(ErrorKind.TooLarge, StorageMessageKeys.TooLarge, itemName, Text(options.MaxFileBytes));

    private static OperationError Invalid(string itemName, string detail) =>
        OperationError.Create(ErrorKind.Invalid, StorageMessageKeys.InvalidContent, itemName, detail);

    private static OperationError Failure(string itemName, Exception exception) =>
        OperationError.Create(ErrorKind.StorageFailure, StorageMessageKeys.Failure, itemName, exception.Message);

    private static string Text(long value) => value.ToString(CultureInfo.InvariantCulture);
}
