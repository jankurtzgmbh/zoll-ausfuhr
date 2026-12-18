using Microsoft.Extensions.DependencyInjection;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Application.Items;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Presentation;
using ZollAusfuhr.Application.Tenants;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Export.ZAtlas.ExpDat;
using ZollAusfuhr.Pdf.Text;
using ZollAusfuhr.Storage.Json;

namespace ZollAusfuhr.Cli;

/// <summary>Composition root: wires ports to their JSON adapters.</summary>
internal static class ServiceRegistration
{
    public static IServiceCollection AddZollAusfuhr(this IServiceCollection services, string configRoot)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(new JsonStorageOptions { ConfigRoot = configRoot });
        services.AddSingleton<ITenantRepository>(p => new JsonTenantRepository(p.GetRequiredService<JsonStorageOptions>(), p.GetRequiredService<TimeProvider>()));
        services.AddSingleton<IGlobalSettingsRepository>(p => new JsonGlobalSettingsRepository(p.GetRequiredService<JsonStorageOptions>(), p.GetRequiredService<TimeProvider>()));
        services.AddSingleton<ILayoutProfileRepository>(p => new JsonLayoutProfileRepository(p.GetRequiredService<JsonStorageOptions>(), p.GetRequiredService<TimeProvider>()));
        services.AddSingleton<IItemMemoryRepository>(p => new JsonItemMemoryRepository(p.GetRequiredService<JsonStorageOptions>(), p.GetRequiredService<TimeProvider>()));
        services.AddSingleton<IDocumentTextReader>(p => new PdfTextReader(new PdfReaderOptions(), p.GetRequiredService<TimeProvider>()));
        services.AddSingleton<TenantService>();
        services.AddSingleton<InvoiceReadService>();
        services.AddSingleton<InvoiceCheckService>();
        services.AddSingleton<ItemMemoryService>();
        services.AddSingleton<IExportLog>(p => new JsonExportLog(p.GetRequiredService<JsonStorageOptions>()));
        services.AddSingleton(new ExportLogContext(
            Environment.UserName,
            Environment.MachineName,
            typeof(ServiceRegistration).Assembly.GetName().Version?.ToString(3) ?? "0.0.0"));
        services.AddSingleton<IDeclarationSerializer, ExpDatSerializer>();
        services.AddSingleton<IDeclarationFileStore>(new DeclarationFileStore(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)));
        services.AddSingleton<PresentationDateService>();
        services.AddSingleton<DeclarationExportService>();
        services.AddSingleton<DeclarationReplayService>();
        services.AddSingleton<MessageCatalog>();
        return services;
    }
}
