using System.Text.Json.Nodes;

namespace ZollAusfuhr.Storage.Json.Schema;

/// <summary>Upgrades a configuration document by exactly one schema version.</summary>
public interface ISchemaMigration
{
    /// <summary>Gets the schema version this migration reads; it produces <c>FromVersion + 1</c>.</summary>
    int FromVersion { get; }

    /// <summary>Upgrades the document in place.</summary>
    /// <param name="document">The document of version <see cref="FromVersion"/>.</param>
    void Apply(JsonObject document);
}
