using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Domain.Layouts;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;
using ZollAusfuhr.Pdf.Text;
using ZollAusfuhr.Storage.Json;

namespace ZollAusfuhr.Pdf.Tests.Extraction;

/// <summary>Reads the synthetic sample invoices with the sample configuration of the repository.</summary>
internal static class SampleDocuments
{
    private static string Root => Path.Combine(AppContext.BaseDirectory, "samples");

    public static async Task<LayoutProfile> Profile()
    {
        var repository = new JsonLayoutProfileRepository(Options(), TimeProvider.System);
        var profile = await repository.LoadAsync(
            TenantId.TryCreate("MUSTER").Value, LayoutProfileId.TryCreate("standard-invoice-v1").Value, TestContext.Current.CancellationToken);
        profile.IsSuccess.ShouldBeTrue();
        return profile.Value.Value;
    }

    public static async Task<ExtractionSettings> Settings()
    {
        var options = Options();
        var global = await new JsonGlobalSettingsRepository(options, TimeProvider.System).LoadAsync(TestContext.Current.CancellationToken);
        var tenant = await new JsonTenantRepository(options, TimeProvider.System)
            .LoadAsync(TenantId.TryCreate("MUSTER").Value, TestContext.Current.CancellationToken);
        global.IsSuccess.ShouldBeTrue();
        tenant.IsSuccess.ShouldBeTrue();
        return new ExtractionSettings(global.Value.Value) { FreightItemPattern = tenant.Value.Value.Rules.FreightItemPattern };
    }

    public static async Task<Tenant> Tenant()
    {
        var tenant = await new JsonTenantRepository(Options(), TimeProvider.System)
            .LoadAsync(TenantId.TryCreate("MUSTER").Value, TestContext.Current.CancellationToken);
        tenant.IsSuccess.ShouldBeTrue();
        return tenant.Value.Value;
    }

    public static async Task<ExtractedDocument> Extract(string file)
    {
        var text = await new PdfTextReader(new PdfReaderOptions(), TimeProvider.System).ReadAsync(Path.Combine(Root, "invoices", file), TestContext.Current.CancellationToken);
        text.IsSuccess.ShouldBeTrue();
        var document = InvoiceExtractor.Extract(text.Value, await Profile(), await Settings());
        document.IsSuccess.ShouldBeTrue();
        return document.Value;
    }

    private static JsonStorageOptions Options() => new() { ConfigRoot = Path.Combine(Root, "config") };
}
