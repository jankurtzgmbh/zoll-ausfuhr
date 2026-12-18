using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Layouts;
using ZollAusfuhr.Domain.ValueObjects;
using ZollAusfuhr.Storage.Json.Dtos;
using ZollAusfuhr.Storage.Json.Files;
using ZollAusfuhr.Storage.Json.Mapping;
using ZollAusfuhr.Storage.Json.Schema;

namespace ZollAusfuhr.Storage.Json;

/// <summary>Layout profiles in <c>&lt;root&gt;/tenants/&lt;ID&gt;/layouts/&lt;name&gt;.layout.json</c>.</summary>
public sealed class JsonLayoutProfileRepository : ILayoutProfileRepository
{
    private readonly ConfigurationPaths _paths;
    private readonly JsonDocumentStore<LayoutProfileDto> _store;

    /// <summary>Initializes a new instance of the <see cref="JsonLayoutProfileRepository"/> class.</summary>
    /// <param name="options">The storage options.</param>
    /// <param name="timeProvider">The clock used for lock timeouts.</param>
    /// <param name="migrator">The schema migrator; defaults to <see cref="ConfigurationSchema.LayoutMigrator"/>.</param>
    public JsonLayoutProfileRepository(JsonStorageOptions options, TimeProvider timeProvider, SchemaMigrator? migrator = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        _paths = new ConfigurationPaths(options.ConfigRoot);
        _store = new JsonDocumentStore<LayoutProfileDto>(options, timeProvider, migrator ?? ConfigurationSchema.LayoutMigrator());
    }

    /// <inheritdoc/>
    public Task<Result<IReadOnlyList<LayoutProfileId>>> ListAsync(TenantId tenant, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        cancellationToken.ThrowIfCancellationRequested();
        var folder = _paths.LayoutsFolder(tenant);
        try
        {
            if (!Directory.Exists(folder))
            {
                return Task.FromResult(Result.Ok<IReadOnlyList<LayoutProfileId>>([]));
            }

            // Files whose names are not valid profile IDs are ignored: they can never be addressed safely.
            IReadOnlyList<LayoutProfileId> ids = [.. Directory.EnumerateFiles(folder, "*" + ConfigurationPaths.LayoutFileSuffix)
                .Select(file => Path.GetFileName(file)[..^ConfigurationPaths.LayoutFileSuffix.Length])
                .Select(LayoutProfileId.TryCreate)
                .Where(id => id.IsSuccess)
                .Select(id => id.Value)
                .OrderBy(id => id.Value, StringComparer.OrdinalIgnoreCase)];
            return Task.FromResult(Result.Ok(ids));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            var error = OperationError.Create(
                ErrorKind.StorageFailure, StorageMessageKeys.Failure, ConfigurationPaths.LayoutsItemName(tenant));
            return Task.FromResult(Result.Fail<IReadOnlyList<LayoutProfileId>>(error with { Detail = exception.Message }));
        }
    }

    /// <inheritdoc/>
    public async Task<Result<StoredDocument<LayoutProfile>>> LoadAsync(
        TenantId tenant, LayoutProfileId id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        ArgumentNullException.ThrowIfNull(id);
        var itemName = ConfigurationPaths.ItemName(tenant, id);
        var read = await _store.ReadAsync(_paths.LayoutFile(tenant, id), itemName, cancellationToken).ConfigureAwait(false);
        if (!read.IsSuccess)
        {
            return read.Error!;
        }

        var dto = read.Value;
        if (!string.Equals(dto.Id, id.Value, StringComparison.OrdinalIgnoreCase))
        {
            var stored = dto.Id ?? string.Empty;
            return OperationError.Create(
                ErrorKind.Invalid, StorageMessageKeys.LayoutIdMismatch, itemName, stored.Length > 64 ? stored[..64] + "…" : stored);
        }

        try
        {
            // Keep the casing stored in the file, so that a case-insensitive lookup never rewrites the ID.
            var profile = LayoutProfileMapper.ToDomain(dto, LayoutProfileId.TryCreate(dto.Id!).Value);
            return new StoredDocument<LayoutProfile>(profile, dto.Revision, []);
        }
        catch (MappingException exception)
        {
            return OperationError.Create(ErrorKind.Invalid, StorageMessageKeys.InvalidContent, itemName) with { Detail = exception.Field };
        }
    }

    /// <inheritdoc/>
    public Task<Result<long>> SaveAsync(
        TenantId tenant, LayoutProfile profile, long expectedRevision, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        ArgumentNullException.ThrowIfNull(profile);
        return _store.WriteAsync(
            _paths.LayoutFile(tenant, profile.Id),
            ConfigurationPaths.ItemName(tenant, profile.Id),
            expectedRevision,
            revision => LayoutProfileMapper.ToDto(profile, _store.CurrentSchemaVersion, revision),
            cancellationToken);
    }
}
