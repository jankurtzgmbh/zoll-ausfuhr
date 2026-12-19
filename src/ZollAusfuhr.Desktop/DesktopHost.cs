using Microsoft.Extensions.Hosting;
using ZollAusfuhr.Composition;
using ZollAusfuhr.Desktop.Presentation.Startup;

namespace ZollAusfuhr.Desktop;

/// <summary>
/// Builds the services of the application with the same composition as the command line (<see cref="ServiceRegistration"/>).
/// The presenters of the next steps (tenant selection, document list, export) take their services from here.
/// </summary>
internal static class DesktopHost
{
    /// <summary>Builds the host for the configuration folder, or returns <see langword="null"/> if there is none to use.</summary>
    public static IHost? Build(StartupOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.ConfigStatus != ConfigFolderStatus.Found)
        {
            return null;
        }

        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Services.AddZollAusfuhr(options.ConfigRoot!);
        return builder.Build();
    }
}
