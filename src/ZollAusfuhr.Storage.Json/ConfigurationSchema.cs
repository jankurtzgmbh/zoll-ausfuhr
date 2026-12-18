using ZollAusfuhr.Storage.Json.Schema;

namespace ZollAusfuhr.Storage.Json;

/// <summary>Schema versions written by this program and the migrations from older versions.</summary>
public static class ConfigurationSchema
{
    /// <summary>The schema version of tenant.json.</summary>
    public const int TenantVersion = 1;

    /// <summary>The schema version of global.json.</summary>
    public const int GlobalVersion = 1;

    /// <summary>The schema version of layout profile files.</summary>
    public const int LayoutVersion = 1;

    /// <summary>The schema version of the item memory file.</summary>
    public const int ItemMemoryVersion = 1;

    /// <summary>Creates the migrator for tenant files. Version 1 is the first version; no migrations exist yet.</summary>
    /// <returns>The migrator.</returns>
    public static SchemaMigrator TenantMigrator() => new(TenantVersion, []);

    /// <summary>Creates the migrator for the global settings file.</summary>
    /// <returns>The migrator.</returns>
    public static SchemaMigrator GlobalMigrator() => new(GlobalVersion, []);

    /// <summary>Creates the migrator for layout profile files.</summary>
    /// <returns>The migrator.</returns>
    public static SchemaMigrator LayoutMigrator() => new(LayoutVersion, []);

    /// <summary>Creates the migrator for item memory files.</summary>
    /// <returns>The migrator.</returns>
    public static SchemaMigrator ItemMemoryMigrator() => new(ItemMemoryVersion, []);
}
