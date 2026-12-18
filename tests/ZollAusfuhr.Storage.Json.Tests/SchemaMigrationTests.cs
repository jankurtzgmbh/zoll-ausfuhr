using System.Text.Json.Nodes;
using Shouldly;
using Xunit;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.ValueObjects;
using ZollAusfuhr.Storage.Json.Schema;

namespace ZollAusfuhr.Storage.Json.Tests;

public sealed class SchemaMigrationTests
{
    [Fact]
    public async Task OlderFileIsMigratedOnLoadAndWrittenInCurrentVersion()
    {
        using var folder = new TempFolder();
        folder.Write("tenants/ALT/tenant.json", """{"schemaVersion":0,"revision":4,"id":"ALT","name":"Alt GmbH"}""");
        var repository = Stores.Tenants(folder, new SchemaMigrator(1, [new RenameNameMigration()]));
        var id = TenantId.TryCreate("ALT").Value;

        var stored = (await repository.LoadAsync(id, CancellationToken.None)).Value;
        await repository.SaveAsync(stored.Value, stored.Revision, CancellationToken.None);

        stored.Value.DisplayName.ShouldBe("Alt GmbH");
        var written = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(folder.Path, "tenants", "ALT", "tenant.json"), TestContext.Current.CancellationToken))!;
        written["schemaVersion"]!.GetValue<int>().ShouldBe(1);
        written["revision"]!.GetValue<long>().ShouldBe(5);
    }

    [Fact]
    public void MissingMigrationStepIsUnsupported()
    {
        var migrator = new SchemaMigrator(3, [new RenameNameMigration()]);

        var result = migrator.Migrate(new JsonObject { ["schemaVersion"] = 0 }, "x.json");

        result.Error!.Kind.ShouldBe(ErrorKind.Unsupported);
        result.Error.Arguments.ShouldBe(["x.json", "1"]);
    }

    [Fact]
    public void ProductSchemasAreAtVersionOne()
    {
        ConfigurationSchema.TenantMigrator().CurrentVersion.ShouldBe(1);
        ConfigurationSchema.GlobalMigrator().CurrentVersion.ShouldBe(1);
    }

    /// <summary>A synthetic version 0 that called the display name "name".</summary>
    private sealed class RenameNameMigration : ISchemaMigration
    {
        public int FromVersion => 0;

        public void Apply(JsonObject document)
        {
            var name = document["name"];
            document.Remove("name");
            document["displayName"] = name?.DeepClone();
        }
    }
}
