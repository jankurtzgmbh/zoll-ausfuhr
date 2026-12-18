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

        // A duplicated key would let a hidden second value override the visible one (threat T6).
        AllowDuplicateProperties = false,
    };

    public int CurrentSchemaVersion => migrator.CurrentVersion;

    public async Task<Result<TDto>> ReadAsync(string path, string itemName, CancellationToken cancellationToken)
    {
        var parsed = await ParseAsync(path, itemName, cancellationToken).ConfigureAwait(false);
        if (!parsed.IsSuccess)
        {
            return parsed.Error!;
        }

        Result migrated;
        try
        {
            migrated = migrator.Migrate(parsed.Value, itemName);
        }
        catch (ArgumentException exception)
        {
            // JsonObject builds its dictionary lazily; a duplicate key that slipped through surfaces here.
            return Invalid(itemName, exception.Message);
        }

        if (!migrated.IsSuccess)
        {
            return migrated.Error!;
        }

        try
        {
            var dto = parsed.Value.Deserialize<TDto>(JsonOptions.Strict);
            return dto is null ? Invalid(itemName, "document is null") : dto;
        }
        catch (JsonException exception)
        {
            return Invalid(itemName, exception);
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

        try
        {
            return parsed.Value[RevisionProperty] switch
            {
                null => 0L,
                JsonValue value when value.TryGetValue(out long revision) && revision >= 0 => revision,
                _ => Invalid(itemName, "revision is not a non-negative integer"),
            };
        }
        catch (ArgumentException exception)
        {
            return Invalid(itemName, exception.Message);
        }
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

            // Read at most one byte more than allowed: the file may grow between the size check and the read.
            var content = await ReadLimitedAsync(path, options.MaxFileBytes, cancellationToken).ConfigureAwait(false);
            if (content is null)
            {
                return TooLarge(itemName);
            }

            var node = JsonNode.Parse(content, documentOptions: ParseOptions);
            if (node is not JsonObject document)
            {
                return Invalid(itemName, "root is not an object");
            }

            // Force the lazy property dictionary so that duplicate keys fail here and not later.
            _ = document.Count;
            var nullPath = FindExplicitNull(document, string.Empty);
            return nullPath is null ? document : Invalid(itemName, $"null value at {nullPath}");
        }
        catch (JsonException exception)
        {
            return Invalid(itemName, exception);
        }
        catch (ArgumentException exception)
        {
            return Invalid(itemName, exception.Message);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failure(itemName, exception);
        }
    }

    /// <summary>
    /// Finds an explicit null anywhere in the document (threat T7): no list or map entry may be null, and
    /// optional properties are omitted instead of written as null, so an explicit null is always invalid.
    /// </summary>
    private static string? FindExplicitNull(JsonNode node, string path)
    {
        switch (node)
        {
            case JsonArray array:
                for (var index = 0; index < array.Count; index++)
                {
                    var itemPath = $"{path}[{index}]";
                    var found = array[index] is { } item ? FindExplicitNull(item, itemPath) : itemPath;
                    if (found is not null)
                    {
                        return found;
                    }
                }

                return null;
            case JsonObject obj:
                foreach (var (name, value) in obj)
                {
                    var propertyPath = path.Length == 0 ? name : $"{path}.{name}";
                    var found = value is null ? propertyPath : FindExplicitNull(value, propertyPath);
                    if (found is not null)
                    {
                        return found;
                    }
                }

                return null;
            default:
                return null;
        }
    }

    private static async Task<byte[]?> ReadLimitedAsync(string path, long maxBytes, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.Asynchronous);
        var buffer = new byte[maxBytes + 1];
        var total = 0;
        int read;
        while (total < buffer.Length
            && (read = await stream.ReadAsync(buffer.AsMemory(total), cancellationToken).ConfigureAwait(false)) > 0)
        {
            total += read;
        }

        return total > maxBytes ? null : buffer[..total];
    }

    private OperationError TooLarge(string itemName) =>
        OperationError.Create(ErrorKind.TooLarge, StorageMessageKeys.TooLarge, itemName, Text(options.MaxFileBytes));

    private static OperationError Invalid(string itemName, string detail) =>
        OperationError.Create(ErrorKind.Invalid, StorageMessageKeys.InvalidContent, itemName) with { Detail = detail };

    private static OperationError Invalid(string itemName, JsonException exception) =>
        exception.LineNumber is { } line
            ? OperationError.Create(ErrorKind.Invalid, StorageMessageKeys.InvalidContentAtLine, itemName, Text(line + 1)) with { Detail = exception.Message }
            : Invalid(itemName, exception.Message);

    private static OperationError Failure(string itemName, Exception exception) =>
        OperationError.Create(ErrorKind.StorageFailure, StorageMessageKeys.Failure, itemName) with { Detail = exception.Message };

    private static string Text(long value) => value.ToString(CultureInfo.InvariantCulture);
}
