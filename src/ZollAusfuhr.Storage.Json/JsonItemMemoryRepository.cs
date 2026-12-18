using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Items;
using ZollAusfuhr.Domain.ValueObjects;
using ZollAusfuhr.Storage.Json.Dtos;
using ZollAusfuhr.Storage.Json.Files;
using ZollAusfuhr.Storage.Json.Mapping;
using ZollAusfuhr.Storage.Json.Schema;

namespace ZollAusfuhr.Storage.Json;

/// <summary>The item memory in <c>&lt;root&gt;/tenants/&lt;ID&gt;/data/item-customs-data.json</c>.</summary>
public sealed class JsonItemMemoryRepository : IItemMemoryRepository
{
    // The memory holds up to ItemMemory.MaxEntries items, which needs more room than a settings file.
    private const int SizeFactor = 8;

    private readonly ConfigurationPaths _paths;
    private readonly JsonDocumentStore<ItemMemoryDto> _store;

    /// <summary>Initializes a new instance of the <see cref="JsonItemMemoryRepository"/> class.</summary>
    /// <param name="options">The storage options; the size limit of the file is eight times <see cref="JsonStorageOptions.MaxFileBytes"/>.</param>
    /// <param name="timeProvider">The clock used for lock timeouts.</param>
    /// <param name="migrator">The schema migrator; defaults to <see cref="ConfigurationSchema.ItemMemoryMigrator"/>.</param>
    public JsonItemMemoryRepository(JsonStorageOptions options, TimeProvider timeProvider, SchemaMigrator? migrator = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        _paths = new ConfigurationPaths(options.ConfigRoot);
        _store = new JsonDocumentStore<ItemMemoryDto>(
            options with { MaxFileBytes = options.MaxFileBytes * SizeFactor }, timeProvider, migrator ?? ConfigurationSchema.ItemMemoryMigrator());
    }

    /// <inheritdoc/>
    public async Task<Result<StoredDocument<ItemMemory>>> LoadAsync(TenantId tenant, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        var itemName = ConfigurationPaths.ItemMemoryItemName(tenant);
        var read = await _store.ReadAsync(_paths.ItemMemoryFile(tenant), itemName, cancellationToken).ConfigureAwait(false);
        if (!read.IsSuccess)
        {
            // Nothing is remembered until the first item is stored.
            return read.Error!.Kind == ErrorKind.NotFound
                ? new StoredDocument<ItemMemory>(ItemMemory.Empty, 0, [])
                : read.Error;
        }

        try
        {
            return new StoredDocument<ItemMemory>(ItemMemoryMapper.ToDomain(read.Value), read.Value.Revision, []);
        }
        catch (MappingException exception)
        {
            return OperationError.Create(ErrorKind.Invalid, StorageMessageKeys.InvalidContent, itemName) with { Detail = exception.Field };
        }
    }

    /// <inheritdoc/>
    public Task<Result<long>> SaveAsync(TenantId tenant, ItemMemory memory, long expectedRevision, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        ArgumentNullException.ThrowIfNull(memory);
        return _store.WriteAsync(
            _paths.ItemMemoryFile(tenant),
            ConfigurationPaths.ItemMemoryItemName(tenant),
            expectedRevision,
            revision => ItemMemoryMapper.ToDto(memory, _store.CurrentSchemaVersion, revision),
            cancellationToken);
    }
}
