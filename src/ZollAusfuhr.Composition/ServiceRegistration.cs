using Microsoft.Extensions.DependencyInjection;
using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Application.Currency;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Application.Items;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Presentation;
using ZollAusfuhr.Application.Tenants;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Export.ZAtlas.ExpDat;
using ZollAusfuhr.Pdf.Fonts;
using ZollAusfuhr.Pdf.Text;
using ZollAusfuhr.Pdf.Writing;
using ZollAusfuhr.Rates.Zoll;
using ZollAusfuhr.Storage.Json;

namespace ZollAusfuhr.Composition;

/// <summary>
/// Wires the ports to their adapters. The command line and the desktop application use the same services,
/// so both hosts behave alike; a host only adds its own front end (commands, presenters, forms).
/// </summary>
public static class ServiceRegistration
{
    /// <summary>Registers all services of the application for the configuration folder <paramref name="configRoot"/>.</summary>
    /// <param name="services">The service collection of the host.</param>
    /// <param name="configRoot">The configuration folder (global settings, tenants, layouts).</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddZollAusfuhr(this IServiceCollection services, string configRoot)
    {
        services.AddSingleton<TimeProvider>(BerlinTimeProvider.Instance);
        services.AddSingleton(new JsonStorageOptions { ConfigRoot = configRoot });
        services.AddSingleton<ITenantRepository>(p => new JsonTenantRepository(p.GetRequiredService<JsonStorageOptions>(), p.GetRequiredService<TimeProvider>()));
        services.AddSingleton<ITenantLogoSource>(p => new JsonTenantLogoSource(p.GetRequiredService<JsonStorageOptions>()));
        services.AddSingleton<IGlobalSettingsRepository>(p => new JsonGlobalSettingsRepository(p.GetRequiredService<JsonStorageOptions>(), p.GetRequiredService<TimeProvider>()));
        services.AddSingleton<ILayoutProfileRepository>(p => new JsonLayoutProfileRepository(p.GetRequiredService<JsonStorageOptions>(), p.GetRequiredService<TimeProvider>()));
        services.AddSingleton<IItemMemoryRepository>(p => new JsonItemMemoryRepository(p.GetRequiredService<JsonStorageOptions>(), p.GetRequiredService<TimeProvider>()));
        services.AddSingleton<IDocumentTextReader>(p => new PdfTextReader(new PdfReaderOptions(), p.GetRequiredService<TimeProvider>()));
        services.AddSingleton<TenantService>();
        services.AddSingleton<ISettingsAuditLog>(p => new JsonSettingsAuditLog(p.GetRequiredService<JsonStorageOptions>()));
        services.AddSingleton<TenantSettingsService>();
        services.AddSingleton<InvoiceReadService>();
        // The customs exchange rates are fetched online at every check and export of an invoice in a foreign currency (nothing is stored).
        services.AddSingleton<IExchangeRateProvider>(_ => new ZollExchangeRateProvider(CreateRatesClient()));
        services.AddSingleton<CurrencyConversionService>();
        services.AddSingleton<InvoiceCheckService>();
        services.AddSingleton<ItemMemoryService>();
        services.AddSingleton<IExportLog>(p => new JsonExportLog(p.GetRequiredService<JsonStorageOptions>()));
        services.AddSingleton(new ExportLogContext(
            Environment.UserName,
            Environment.MachineName,
            AppVersion.Current));
        services.AddSingleton<IDeclarationSerializer, ExpDatSerializer>();
        services.AddSingleton<IDeclarationFileStore>(new DeclarationFileStore(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)));
        services.AddSingleton<IFolderProbe>(p => p.GetRequiredService<IDeclarationFileStore>());
        services.AddSingleton<IPdfCorrectionEngine>(p => new PdfCorrectionEngine(new PdfReaderOptions(), p.GetRequiredService<TimeProvider>(), InstalledFontSource.ForCurrentUser()));
        services.AddSingleton<InvoiceCorrectionService>();
        services.AddSingleton<PresentationDateService>();
        services.AddSingleton<DeclarationExportService>();
        services.AddSingleton<OpenExportService>();
        services.AddSingleton<ExportHistoryService>();
        services.AddSingleton<DeclarationReplayService>();
        services.AddSingleton<MessageCatalog>();
        return services;
    }

    private static HttpClient CreateRatesClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ZollAusfuhr");
        return client;
    }
}
