using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Storage.Json.Dtos;
using ZollAusfuhr.Storage.Json.Files;
using ZollAusfuhr.Storage.Json.Mapping;
using ZollAusfuhr.Storage.Json.Schema;

namespace ZollAusfuhr.Storage.Json;

/// <summary>Global settings in <c>&lt;root&gt;/global.json</c>.</summary>
public sealed class JsonGlobalSettingsRepository : IGlobalSettingsRepository
{
    private readonly ConfigurationPaths _paths;
    private readonly JsonDocumentStore<GlobalSettingsDto> _store;

    /// <summary>Initializes a new instance of the <see cref="JsonGlobalSettingsRepository"/> class.</summary>
    /// <param name="options">The storage options.</param>
    /// <param name="timeProvider">The clock used for lock timeouts.</param>
    /// <param name="migrator">The schema migrator; defaults to <see cref="ConfigurationSchema.GlobalMigrator"/>.</param>
    public JsonGlobalSettingsRepository(JsonStorageOptions options, TimeProvider timeProvider, SchemaMigrator? migrator = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        _paths = new ConfigurationPaths(options.ConfigRoot);
        _store = new JsonDocumentStore<GlobalSettingsDto>(options, timeProvider, migrator ?? ConfigurationSchema.GlobalMigrator());
    }

    /// <inheritdoc/>
    public async Task<Result<StoredDocument<GlobalSettings>>> LoadAsync(CancellationToken cancellationToken)
    {
        var read = await _store.ReadAsync(_paths.GlobalFile, ConfigurationPaths.GlobalFileName, cancellationToken).ConfigureAwait(false);
        return read.IsSuccess
            ? new StoredDocument<GlobalSettings>(GlobalSettingsMapper.ToDomain(read.Value), read.Value.Revision, [])
            : read.Error!;
    }

    /// <inheritdoc/>
    public Task<Result<long>> SaveAsync(GlobalSettings settings, long expectedRevision, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return _store.WriteAsync(
            _paths.GlobalFile,
            ConfigurationPaths.GlobalFileName,
            expectedRevision,
            revision => GlobalSettingsMapper.ToDto(settings, _store.CurrentSchemaVersion, revision),
            cancellationToken);
    }
}
