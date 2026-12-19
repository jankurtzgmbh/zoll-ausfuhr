using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Desktop.Presentation.Tenants;

/// <summary>
/// Reads the tenants and prepares the tenant selection: one tile per tenant with logo and name. A tenant whose file cannot be read stays
/// visible with the reason but cannot be opened; a logo that is rejected only means that the tile and the header show the name alone.
/// </summary>
/// <param name="tenants">The tenant repository.</param>
/// <param name="logos">The source of the logo files.</param>
/// <param name="messages">The German texts of errors.</param>
public sealed class TenantSelectionPresenter(ITenantRepository tenants, ITenantLogoSource logos, MessageCatalog messages)
{
    /// <summary>Gets the state that is shown while the tenants are being read.</summary>
    /// <param name="version">The version of the application for the title.</param>
    /// <param name="switching">Whether the user switches from another tenant (the cancel button then says „Abbrechen“).</param>
    /// <param name="notice">A problem to report above the tiles, or <see langword="null"/>.</param>
    public static TenantSelectionState Loading(string version, bool switching, string? notice = null) => Frame(version, switching, notice) with
    {
        Message = DesktopText.Get("Tenant_Loading"),
        IsLoading = true,
    };

    /// <summary>Reads all tenants.</summary>
    /// <param name="version">The version of the application for the title.</param>
    /// <param name="lastTenant">The code of the tenant that was open last, or <see langword="null"/>.</param>
    /// <param name="switching">Whether the user switches from another tenant.</param>
    /// <param name="notice">A problem to report above the tiles, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    public async Task<TenantSelectionState> LoadAsync(
        string version, string? lastTenant, bool switching, string? notice, CancellationToken cancellationToken)
    {
        var frame = Frame(version, switching, notice);
        var listed = await tenants.ListAsync(cancellationToken).ConfigureAwait(false);
        if (!listed.IsSuccess)
        {
            return frame with
            {
                Message = DesktopText.Format("Tenant_ListFailed", messages.Format(listed.Error!)),
                MessageIsProblem = true,
            };
        }

        if (listed.Value.Count == 0)
        {
            return frame with { Message = DesktopText.Get("Tenant_None"), MessageIsProblem = true };
        }

        var tiles = new List<TenantTileState>();
        foreach (var id in listed.Value)
        {
            tiles.Add(await BuildTileAsync(id, cancellationToken).ConfigureAwait(false));
        }

        var initial = tiles.FirstOrDefault(t => t.IsEnabled && string.Equals(t.Id, lastTenant, StringComparison.OrdinalIgnoreCase))
            ?? tiles.FirstOrDefault(t => t.IsEnabled);
        return frame with { Tiles = tiles, InitialId = initial?.Id };
    }

    /// <summary>Opens the tenant with the given code without a selection (<c>--tenant</c>).</summary>
    /// <param name="code">The tenant code as typed.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    public async Task<TenantOpening> OpenAsync(string code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(code);
        var id = TenantId.TryCreate(code);
        if (!id.IsSuccess)
        {
            return new TenantOpening(null, DesktopText.Format("Tenant_InvalidCode", code));
        }

        var tile = await BuildTileAsync(id.Value, cancellationToken).ConfigureAwait(false);
        return tile.Tenant is not null
            ? new TenantOpening(tile.Tenant, null)
            : new TenantOpening(null, DesktopText.Format("Tenant_CannotOpen", tile.Id, tile.Detail));
    }

    private static TenantSelectionState Frame(string version, bool switching, string? notice) => new()
    {
        Notice = notice,
        WindowTitle = DesktopText.Format("Tenant_SelectWindowTitle", version),
        Heading = DesktopText.Get("Tenant_SelectHeading"),
        Text = DesktopText.Get("Tenant_SelectText"),
        CancelButton = DesktopText.Get(switching ? "Common_Cancel" : "Tenant_CancelExit"),
    };

    private async Task<TenantTileState> BuildTileAsync(TenantId id, CancellationToken cancellationToken)
    {
        var loaded = await tenants.LoadAsync(id, cancellationToken).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Tile(id.Value, id.Value, tenant: null, DesktopText.Get("Tenant_Unreadable"), messages.Format(loaded.Error!));
        }

        var tenant = loaded.Value.Value;
        var name = string.IsNullOrWhiteSpace(tenant.DisplayName) ? id.Value : tenant.DisplayName;
        var (logo, problem) = await ReadLogoAsync(tenant, cancellationToken).ConfigureAwait(false);
        var active = new ActiveTenant { Id = id.Value, DisplayName = name, Logo = logo, LogoProblem = problem };
        return problem is null
            ? Tile(id.Value, name, active, note: string.Empty, detail: string.Empty)
            : Tile(id.Value, name, active, DesktopText.Get("Tenant_LogoRejected"), problem);
    }

    private async Task<(LogoView? Logo, string? Problem)> ReadLogoAsync(Domain.Tenants.Tenant tenant, CancellationToken cancellationToken)
    {
        var read = await logos.ReadAsync(tenant, cancellationToken).ConfigureAwait(false);
        if (!read.IsSuccess)
        {
            return (null, read.Error!.Kind switch
            {
                ErrorKind.NotFound => DesktopText.Format("Logo_Missing", tenant.Logo ?? string.Empty),
                ErrorKind.TooLarge => DesktopText.Get("Logo_TooLarge"),
                _ => DesktopText.Get("Logo_Unreadable"),
            });
        }

        return read.Value is null ? (null, null) : LogoInspector.Inspect(read.Value);
    }

    private static TenantTileState Tile(string id, string name, ActiveTenant? tenant, string note, string detail)
    {
        var hasProblem = note.Length > 0;
        var heading = name == id ? id : DesktopText.Format("Tenant_TileTitle", name, id);
        var toolTip = detail.Length > 0 ? heading + Environment.NewLine + detail : heading;
        var accessible = hasProblem
            ? DesktopText.Format("Tenant_TileAccessibleWithNote", name, id, note)
            : DesktopText.Format("Tenant_TileAccessible", name, id);
        return new TenantTileState
        {
            Tenant = tenant,
            Id = id,
            DisplayName = name,
            Note = note,
            HasProblem = hasProblem,
            Detail = detail,
            ToolTip = toolTip,
            AccessibleName = accessible,
        };
    }
}
