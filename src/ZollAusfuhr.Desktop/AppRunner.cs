using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Presentation;
using ZollAusfuhr.Application.Tenants;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Desktop.Presentation.Corrections;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Export;
using ZollAusfuhr.Desktop.Presentation.History;
using ZollAusfuhr.Desktop.Presentation.OpenExports;
using ZollAusfuhr.Desktop.Presentation.Settings;
using ZollAusfuhr.Desktop.Presentation.SettingsDialog;
using ZollAusfuhr.Desktop.Presentation.Shell;
using ZollAusfuhr.Desktop.Presentation.Startup;
using ZollAusfuhr.Desktop.Presentation.Tenants;

namespace ZollAusfuhr.Desktop;

/// <summary>
/// Runs the windows of the application in their order: the tenant (given with <c>--tenant</c>, or chosen in the selection), then the main
/// window of that tenant, and again the selection if the user switches. Without a usable configuration folder only the main window with
/// the problem is shown. It decides nothing about tenants itself; that is the presenters' work.
/// </summary>
internal sealed class AppRunner(StartupOptions options, IHost? host, IDesktopSettingsStore settings, string version)
{
    /// <summary>Runs the application until the user ends it.</summary>
    /// <returns>The exit code.</returns>
    public int Run()
    {
        if (host is null)
        {
            using var problem = new MainForm(MainWindowPresenter.Initial(options, version));
            System.Windows.Forms.Application.Run(problem);
            return 0;
        }

        var presenter = new TenantSelectionPresenter(
            host.Services.GetRequiredService<ITenantRepository>(),
            host.Services.GetRequiredService<ITenantLogoSource>(),
            host.Services.GetRequiredService<MessageCatalog>());

        using var windows = new WindowSwitcher();
        if (OpenRequestedTenant(presenter, out var notice) is { } requested)
        {
            ShowMainWindow(windows, presenter, requested, openFiles: true);
        }
        else
        {
            // The main window opens behind the selection, which closes only then.
            Select(presenter, owner: null, switching: false, notice, chosen => ShowMainWindow(windows, presenter, chosen, openFiles: true));
        }

        if (windows.MainForm is { } main)
        {
            main.Activate();
            System.Windows.Forms.Application.Run(windows);
        }

        return 0;
    }

    // --tenant skips the selection. If that tenant cannot be opened, the selection comes with the reason.
    private ActiveTenant? OpenRequestedTenant(TenantSelectionPresenter presenter, out string? notice)
    {
        notice = null;
        if (options.Tenant is null)
        {
            return null;
        }

        var opening = Task.Run(() => presenter.OpenAsync(options.Tenant, CancellationToken.None)).GetAwaiter().GetResult();
        notice = opening.Problem;
        return opening.Tenant;
    }

    // Opens the main window of one tenant in place of the one before, if there is one.
    private void ShowMainWindow(WindowSwitcher windows, TenantSelectionPresenter presenter, ActiveTenant tenant, bool openFiles)
    {
        settings.Save(settings.Load() with { LastTenant = tenant.Id });
        var documents = new DocumentList(
            new InvoiceDocumentChecker(host!.Services.GetRequiredService<InvoiceCheckService>(), host.Services.GetRequiredService<MessageCatalog>()),
            tenant.Id,
            new FileStampSource());
        var previewer = new InvoiceCorrectionPreviewer(host.Services.GetRequiredService<DeclarationExportService>(), host.Services.GetRequiredService<MessageCatalog>());
        var messages = host.Services.GetRequiredService<MessageCatalog>();
        var exporter = new DocumentExporter(host.Services.GetRequiredService<DeclarationExportService>(), messages);
        var dates = new PresentationDates(
            host.Services.GetRequiredService<ITenantRepository>(), host.Services.GetRequiredService<PresentationDateService>(), messages);
        var openExports = new OpenExportsAdapter(host.Services.GetRequiredService<OpenExportService>(), messages);
        var history = new ExportHistoryAdapter(
            host.Services.GetRequiredService<ExportHistoryService>(), host.Services.GetRequiredService<OpenExportService>(), messages);
#pragma warning disable CA2000 // A window that is shown disposes itself when it is closed.
        var main = new MainForm(
            MainWindowPresenter.Initial(options, version, tenant), documents, previewer: previewer, exporter: exporter, dates: dates, openExports: openExports, history: history,
            settings: () => new SettingsPresenter(
                host.Services.GetRequiredService<TenantSettingsService>(), messages, host.Services.GetRequiredService<ITenantLogoSource>(),
                host.Services.GetRequiredService<IDocumentTextReader>(), tenant.Id));
#pragma warning restore CA2000
        if (openFiles)
        {
            // Files from the command line or „Senden an“ are loaded once the window is open, for the first tenant only.
            main.Shown += (_, _) => main.OpenFiles(options.Files);
        }

        main.SwitchTenantRequested += (_, _) =>
        {
            var chosen = Select(presenter, main, switching: true, notice: null);
            if (chosen is null || string.Equals(chosen.Id, tenant.Id, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            // A switch empties the list: nothing is lost without asking (ui-guidelines 4).
            var confirmation = TenantSwitchPresenter.Confirmation(main.OpenDocumentCount);
            if (confirmation is not null && !ConfirmDialog.Ask(main, confirmation))
            {
                return;
            }

            ShowMainWindow(windows, presenter, chosen, openFiles: false);
        };
        windows.Show(main);
    }

    // Shows the selection; the tenants are read while it is open and shows „Mandanten werden gelesen …“.
    private ActiveTenant? Select(
        TenantSelectionPresenter presenter, IWin32Window? owner, bool switching, string? notice, Action<ActiveTenant>? beforeClose = null)
    {
        using var cancellation = new CancellationTokenSource();
        using var form = new TenantSelectionForm(TenantSelectionPresenter.Loading(version, switching, notice)) { BeforeClose = beforeClose };
        if (owner is null)
        {
            form.StartPosition = FormStartPosition.CenterScreen;
            form.ShowInTaskbar = true;
        }

        form.FormClosed += (_, _) => cancellation.Cancel();
        form.Shown += async (_, _) =>
        {
            try
            {
                var state = await presenter.LoadAsync(version, settings.Load().LastTenant, switching, notice, cancellation.Token);
                form.SetState(state);
            }
            catch (OperationCanceledException)
            {
                // The selection was closed while the tenants were being read.
            }
        };
        return form.ShowDialog(owner) == DialogResult.OK ? form.Chosen : null;
    }
}
