using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.Tenants;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Desktop.Presentation.SettingsDialog;

/// <summary>The tab „Mandant“: the code of the tenant and the logo in all its boxes (<c>docs/ui-guidelines.md</c> 2.1). Only shown.</summary>
public sealed class TenantTab : SettingsFormTab
{
    private const string IdField = "id";

    private readonly ITenantLogoSource logos;
    private string? read;

    internal TenantTab(MessageCatalog messages, TenantDraft draft, ITenantLogoSource logos)
        : base("tenant", "Settings_Tenant", messages, draft)
    {
        this.logos = logos;
        Definitions =
        [
            new(IdField, "Settings_Value_id", SettingsInputKind.Text, t => t.Id.Value, (t, _) => t)
            {
                Enabled = _ => false,
                Hint = _ => DesktopText.Get("Settings_IdHint"),
            },
        ];
    }

    /// <summary>Gets the logo of the draft, or <see langword="null"/> if there is none that can be shown.</summary>
    public LogoView? Logo { get; private set; }

    /// <summary>Gets the sentence below the logo: that there is none, or why it cannot be shown.</summary>
    public string LogoNote { get; private set; } = string.Empty;

    /// <summary>Gets the name of the tenant as it is shown beside the logo.</summary>
    public string DisplayName => Tenant.DisplayName.Trim().Length > 0 ? Tenant.DisplayName.Trim() : Tenant.Id.Value;

    private protected override IReadOnlyList<SettingsField<Tenant>> Definitions { get; }

    /// <summary>Reads the logo of the draft, if its file name changed since the last call.</summary>
    /// <param name="cancellationToken">Cancels the reading.</param>
    public async Task ReadLogoAsync(CancellationToken cancellationToken)
    {
        var tenant = Tenant with { Logo = string.IsNullOrWhiteSpace(Tenant.Logo) ? null : Tenant.Logo.Trim() };
        var name = tenant.Logo ?? string.Empty;
        if (name == read)
        {
            return;
        }

        var result = await Task.Run(() => logos.ReadAsync(tenant, cancellationToken), cancellationToken).ConfigureAwait(true);
        var (logo, problem) = !result.IsSuccess ? (null, Messages.Format(result.Error!))
            : result.Value is { } content ? LogoInspector.Inspect(content)
            : (null, DesktopText.Get("Settings_NoLogo"));
        (Logo, LogoNote, read) = (logo, problem ?? string.Empty, name);
    }
}
