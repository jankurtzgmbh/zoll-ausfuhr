using System.Text.Json.Nodes;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Storage.Json.Schema;

/// <summary>Brings a configuration document to the current schema version on load.</summary>
/// <param name="currentVersion">The schema version this program writes.</param>
/// <param name="migrations">The available one-step migrations.</param>
public sealed class SchemaMigrator(int currentVersion, IEnumerable<ISchemaMigration> migrations)
{
    /// <summary>The name of the version property in every configuration file.</summary>
    public const string VersionProperty = "schemaVersion";

    private readonly Dictionary<int, ISchemaMigration> _migrations = migrations.ToDictionary(m => m.FromVersion);

    /// <summary>Gets the schema version this program writes.</summary>
    public int CurrentVersion => currentVersion;

    /// <summary>Upgrades a document to <see cref="CurrentVersion"/>.</summary>
    /// <param name="document">The parsed document; changed in place.</param>
    /// <param name="itemName">The file name used in error messages.</param>
    /// <returns>Success, or an error if the version is missing, newer than supported, or cannot be migrated.</returns>
    public Result Migrate(JsonObject document, string itemName)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!TryReadVersion(document, out var version))
        {
            return OperationError.Create(ErrorKind.Invalid, StorageMessageKeys.InvalidContent, itemName) with { Detail = "schemaVersion missing" };
        }

        while (version < currentVersion)
        {
            if (!_migrations.TryGetValue(version, out var migration))
            {
                return Unsupported(itemName, version);
            }

            migration.Apply(document);
            version++;
            document[VersionProperty] = version;
        }

        return version == currentVersion ? Result.Success : Unsupported(itemName, version);
    }

    private static bool TryReadVersion(JsonObject document, out int version)
    {
        version = 0;
        return document[VersionProperty] is JsonValue value && value.TryGetValue(out version);
    }

    private static OperationError Unsupported(string itemName, int version) =>
        OperationError.Create(
            ErrorKind.Unsupported,
            StorageMessageKeys.UnsupportedSchema,
            itemName,
            version.ToString(System.Globalization.CultureInfo.InvariantCulture));
}
