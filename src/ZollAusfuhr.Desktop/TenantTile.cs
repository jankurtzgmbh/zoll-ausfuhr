using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.Tenants;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop;

/// <summary>
/// One tile of the tenant selection: the logo in its 96 px box, the name and the code below, and a note with a symbol if something is
/// wrong. Enter, Space or a click chooses it. A tenant that cannot be opened stays focusable, so that keyboard and screen reader users
/// learn why, but does not react.
/// </summary>
internal sealed class TenantTile : Control
{
    private const TextFormatFlags NameFlags = TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
    private const TextFormatFlags LineFlags = TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;

    private readonly TenantTileState state;
    private readonly LogoImage logo;
    private bool hot;

    public TenantTile(TenantTileState state, ToolTip toolTip)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(toolTip);
        this.state = state;
        Name = "tile_" + state.Id;
        AccessibleName = state.AccessibleName;
        AccessibleDescription = state.ToolTip;
        AccessibleRole = AccessibleRole.PushButton;
        Font = Theme.Body;
        AutoSize = true;
        TabStop = true;
        Cursor = state.IsEnabled ? Cursors.Hand : Cursors.Default;
        Margin = Theme.All(Spacing.Small);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);

        logo = new LogoImage(state.Logo);
        toolTip.SetToolTip(this, LogoDamaged ? state.ToolTip + Environment.NewLine + DesktopText.Get("Logo_Invalid") : state.ToolTip);
    }

    /// <summary>Raised when the user chooses the tile.</summary>
    public event EventHandler? Chosen;

    /// <summary>Gets the tile's tenant, or <see langword="null"/> if it cannot be opened.</summary>
    public ActiveTenant? Tenant => state.Tenant;

    /// <summary>Gets the code of the tenant.</summary>
    public string TenantId => state.Id;

    /// <summary>Gets whether the logo could be decoded.</summary>
    public bool LogoDecoded => logo.IsDecoded;

    // A file that passed the header check but cannot be decoded is as unusable as a rejected one.
    private bool LogoDamaged => state.Logo is not null && !logo.IsDecoded;

    /// <inheritdoc/>
    public override Size GetPreferredSize(Size proposedSize) =>
        new(LogicalToDeviceUnits(Spacing.TileWidth), LogicalToDeviceUnits(Spacing.TileHeight));

    /// <summary>Chooses the tile if its tenant can be opened.</summary>
    public void Choose()
    {
        if (state.IsEnabled)
        {
            Chosen?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <inheritdoc/>
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Enter or Keys.Space || base.IsInputKey(keyData);

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Enter or Keys.Space)
        {
            e.Handled = true;
            Choose();
        }
    }

    /// <inheritdoc/>
    protected override void OnMouseUp(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location))
        {
            Focus();
            Choose();
        }
    }

    /// <inheritdoc/>
    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        hot = true;
        Invalidate();
    }

    /// <inheritdoc/>
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hot = false;
        Invalidate();
    }

    /// <inheritdoc/>
    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    /// <inheritdoc/>
    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        var graphics = e.Graphics;
        var background = hot && state.IsEnabled ? Theme.Surface : Theme.Window;
        graphics.Clear(background);

        // Border; the focus frame is the accent, two logical pixels wide, so that the focus is visible without colour perception too.
        var frameWidth = Focused ? Math.Max(2, LogicalToDeviceUnits(2)) : 1;
        using (var pen = new Pen(Focused ? Theme.Accent : Theme.Border, frameWidth))
        {
            var half = frameWidth / 2;
            graphics.DrawRectangle(pen, half, half, ClientSize.Width - frameWidth, ClientSize.Height - frameWidth);
        }

        var pad = LogicalToDeviceUnits(Spacing.Medium);
        var box = LogicalToDeviceUnits(Spacing.TileLogoSize);
        var logoArea = new Rectangle((ClientSize.Width - box) / 2, pad, box, box);
        if (logo.IsDecoded)
        {
            logo.Draw(graphics, logoArea);
        }
        else
        {
            // No logo: the box stays, with the code in it, so that the tiles look alike.
            TextRenderer.DrawText(
                graphics, state.Id, Font, logoArea, Theme.TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        var textColour = state.IsEnabled ? Theme.Text : Theme.TextMuted;
        var textWidth = ClientSize.Width - (2 * pad);
        var y = pad + box + LogicalToDeviceUnits(Spacing.Small);
        var nameHeight = TextRenderer.MeasureText(graphics, "Ag", Theme.BodyStrong).Height * 2;
        TextRenderer.DrawText(graphics, state.DisplayName, Theme.BodyStrong, new Rectangle(pad, y, textWidth, nameHeight), textColour, NameFlags | TextFormatFlags.Top);
        y += nameHeight + LogicalToDeviceUnits(Spacing.Half);
        var line = TextRenderer.MeasureText(graphics, "Ag", Font).Height;
        if (!string.Equals(state.DisplayName, state.Id, StringComparison.Ordinal))
        {
            TextRenderer.DrawText(graphics, state.Id, Font, new Rectangle(pad, y, textWidth, line), Theme.TextMuted, LineFlags);
        }

        y += line;
        if (state.HasProblem || LogoDamaged)
        {
            // Symbol and words, never colour alone.
            var note = state.HasProblem ? state.Note : DesktopText.Get("Tenant_LogoRejected");
            TextRenderer.DrawText(
                graphics, DesktopText.Get("Symbol_Problem") + " " + note, Font, new Rectangle(pad, y, textWidth, line), Theme.Text, LineFlags);
        }
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            logo.Dispose();
        }

        base.Dispose(disposing);
    }
}
