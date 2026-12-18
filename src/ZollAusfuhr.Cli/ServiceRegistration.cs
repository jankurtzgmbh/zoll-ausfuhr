using Microsoft.Extensions.DependencyInjection;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Tenants;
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
        services.AddSingleton<TenantService>();
        services.AddSingleton<MessageCatalog>();
        return services;
    }
}
