using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;
using ZollAusfuhr.Storage.Json.Dtos;
using ZollAusfuhr.Storage.Json.Files;
using ZollAusfuhr.Storage.Json.Mapping;
using ZollAusfuhr.Storage.Json.Schema;

namespace ZollAusfuhr.Storage.Json;

/// <summary>Tenant settings in <c>&lt;root&gt;/tenants/&lt;ID&gt;/tenant.json</c>.</summary>
public sealed class JsonTenantRepository : ITenantRepository
{
    private readonly ConfigurationPaths _paths;
    private readonly JsonDocumentStore<TenantDto> _store;

    /// <summary>Initializes a new instance of the <see cref="JsonTenantRepository"/> class.</summary>
    /// <param name="options">The storage options.</param>
    /// <param name="timeProvider">The clock used for lock timeouts.</param>
    /// <param name="migrator">The schema migrator; defaults to <see cref="ConfigurationSchema.TenantMigrator"/>.</param>
    public JsonTenantRepository(JsonStorageOptions options, TimeProvider timeProvider, SchemaMigrator? migrator = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        _paths = new ConfigurationPaths(options.ConfigRoot);
        _store = new JsonDocumentStore<TenantDto>(options, timeProvider, migrator ?? ConfigurationSchema.TenantMigrator());
    }

    /// <inheritdoc/>
    public Task<Result<IReadOnlyList<TenantId>>> ListAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            if (!Directory.Exists(_paths.TenantsFolder))
            {
                return Task.FromResult(Result.Ok<IReadOnlyList<TenantId>>([]));
            }

            // Folders whose names are not valid tenant IDs are ignored: they can never be addressed safely.
            IReadOnlyList<TenantId> ids = [.. Directory.EnumerateDirectories(_paths.TenantsFolder)
                .Select(folder => TenantId.TryCreate(Path.GetFileName(folder)))
                .Where(id => id.IsSuccess && File.Exists(_paths.TenantFile(id.Value)))
                .Select(id => id.Value)
                .OrderBy(id => id.Value, StringComparer.OrdinalIgnoreCase)];
            return Task.FromResult(Result.Ok(ids));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Task.FromResult(Result.Fail<IReadOnlyList<TenantId>>(
                OperationError.Create(ErrorKind.StorageFailure, StorageMessageKeys.Failure, ConfigurationPaths.TenantsFolderName)
                    with
                { Detail = exception.Message }));
        }
    }

    /// <inheritdoc/>
    public async Task<Result<StoredDocument<Tenant>>> LoadAsync(TenantId id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(id);
        var itemName = ConfigurationPaths.ItemName(id);
        var read = await _store.ReadAsync(_paths.TenantFile(id), itemName, cancellationToken).ConfigureAwait(false);
        if (!read.IsSuccess)
        {
            return read.Error!;
        }

        var dto = read.Value;
        if (!string.Equals(dto.Id, id.Value, StringComparison.OrdinalIgnoreCase))
        {
            var stored = dto.Id ?? string.Empty;
            return OperationError.Create(
                ErrorKind.Invalid, StorageMessageKeys.TenantIdMismatch, id.Value, stored.Length > 32 ? stored[..32] + "…" : stored);
        }

        try
        {
            // Keep the casing stored in the file, so that a case-insensitive lookup never rewrites the ID.
            var tenant = TenantMapper.ToDomain(dto, TenantId.TryCreate(dto.Id!).Value);
            return new StoredDocument<Tenant>(tenant, dto.Revision, LogoIssues(tenant));
        }
        catch (MappingException exception)
        {
            return OperationError.Create(ErrorKind.Invalid, StorageMessageKeys.InvalidContent, itemName) with { Detail = exception.Field };
        }
    }

    /// <inheritdoc/>
    public Task<Result<long>> SaveAsync(Tenant tenant, long expectedRevision, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        return _store.WriteAsync(
            _paths.TenantFile(tenant.Id),
            ConfigurationPaths.ItemName(tenant.Id),
            expectedRevision,
            revision => TenantMapper.ToDto(tenant, _store.CurrentSchemaVersion, revision),
            cancellationToken);
    }

    private IReadOnlyList<ValidationIssue> LogoIssues(Tenant tenant)
    {
        if (tenant.Logo is null)
        {
            return [];
        }

        var path = _paths.FileInTenantFolder(tenant.Id, tenant.Logo);
        return path is not null && File.Exists(path) ? [] : [TenantIssues.LogoMissing.For("logo", tenant.Logo)];
    }
}
