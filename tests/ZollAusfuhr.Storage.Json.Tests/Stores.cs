using ZollAusfuhr.Storage.Json.Schema;

namespace ZollAusfuhr.Storage.Json.Tests;

internal static class Stores
{
    public static JsonStorageOptions Options(TempFolder folder) => new()
    {
        ConfigRoot = folder.Path,
        LockTimeout = TimeSpan.FromMilliseconds(300),
        LockRetryDelay = TimeSpan.FromMilliseconds(20),
    };

    public static JsonTenantRepository Tenants(TempFolder folder, SchemaMigrator? migrator = null) =>
        new(Options(folder), TimeProvider.System, migrator);

    public static JsonGlobalSettingsRepository Global(TempFolder folder) => new(Options(folder), TimeProvider.System);
}
