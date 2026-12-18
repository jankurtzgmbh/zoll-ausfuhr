using System.Text.Json.Nodes;
using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Tenants;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Storage.Json.Tests.LocalReference;

/// <summary>
/// Proves with the real tenant settings of the previous solution (local only, never committed) that the
/// configuration model can express every existing tenant. The data folder is taken from
/// ZOLLAUSFUHR_REFERENCE_DATA; tenant files are searched there and in the sibling folder "tenants".
/// Assertions are structural so that no tenant name or number appears in this file.
/// </summary>
[Trait("Category", "LocalReference")]
public sealed class LegacyTenantImportTests
{
    private const string PlaceholderCode = "TEN002";

    [Fact]
    public async Task LegacyTenantsLoadAndValidateAsExpected()
    {
        var tenantFiles = LegacyTenantFiles();
        Assert.SkipWhen(tenantFiles.Count == 0, "ZOLLAUSFUHR_REFERENCE_DATA is not set or contains no legacy tenant file.");

        using var folder = TempFolder.WithSamples();
        Directory.Delete(Path.Combine(folder.Path, "tenants"), recursive: true);
        foreach (var tenant in tenantFiles.SelectMany(LegacyTenantConverter.Convert))
        {
            folder.Write($"tenants/{tenant["id"]!.GetValue<string>()}/tenant.json", tenant.ToJsonString());
        }

        var reports = await ValidateAllAsync(folder);

        reports.Count.ShouldBeGreaterThanOrEqualTo(2);
        // Assert on projections only: failure output must not print real tenant values.
        reports.Select(r => r.LoadError?.MessageKey).ShouldAllBe(key => key == null);
        reports.Count(r => r.IsUsable).ShouldBeGreaterThanOrEqualTo(1);
        foreach (var report in reports.Where(r => !r.IsUsable))
        {
            // An incomplete tenant may only fail because of placeholder values, not because the model lacks something.
            report.Issues.Where(i => i.Severity == Severity.Error).Select(i => i.Code).ShouldAllBe(code => code == PlaceholderCode);
        }
    }

    private static async Task<IReadOnlyList<TenantReport>> ValidateAllAsync(TempFolder folder)
    {
        var service = new TenantService(Stores.Tenants(folder), Stores.Global(folder));
        var global = (await service.LoadGlobalSettingsAsync(CancellationToken.None)).Value.Settings;
        return (await service.ValidateAsync(null, global, CancellationToken.None)).Value;
    }

    private static List<JsonObject> LegacyTenantFiles()
    {
        var root = Environment.GetEnvironmentVariable("ZOLLAUSFUHR_REFERENCE_DATA");
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
        {
            return [];
        }

        string[] folders = [root, Path.Combine(root, "..", "tenants")];
        return [.. folders
            .Where(Directory.Exists)
            .SelectMany(f => Directory.EnumerateFiles(f, "*.json", SearchOption.TopDirectoryOnly))
            .Select(TryParse)
            .OfType<JsonObject>()
            .Where(o => o["mandanten"] is JsonArray)];
    }

    private static JsonObject? TryParse(string file)
    {
        try
        {
            return JsonNode.Parse(File.ReadAllText(file)) as JsonObject;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }
}
