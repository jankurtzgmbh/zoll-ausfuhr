using ZollAusfuhr.Desktop.Presentation.Tenants;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop;

/// <summary>
/// The logo box of the header (<c>docs/ui-guidelines.md</c> 2.1): 48 logical pixels high, at most 200 wide, as large as the logo needs,
/// the logo whole and not stretched.
/// </summary>
internal sealed class LogoBox : Control
{
    private readonly LogoImage image;
    private readonly int logicalHeight;
    private readonly int logicalMaxWidth;

    /// <param name="logo">The logo.</param>
    /// <param name="accessibleName">What a screen reader says.</param>
    /// <param name="logicalHeight">The height of the box in logical pixels; the header box by default, smaller in the toolbar.</param>
    /// <param name="logicalMaxWidth">The greatest width in logical pixels; that of the header by default.</param>
    public LogoBox(LogoView logo, string accessibleName, int logicalHeight = Spacing.HeaderLogoHeight, int logicalMaxWidth = Spacing.HeaderLogoMaxWidth)
    {
        this.logicalHeight = logicalHeight;
        this.logicalMaxWidth = logicalMaxWidth;
        image = new LogoImage(logo);
        AccessibleName = accessibleName;
        AccessibleRole = AccessibleRole.Graphic;
        // A plain control has no size of its own: it asks for the size of its logo, so that the header and tile layouts give it room.
        AutoSize = true;
        TabStop = false;
        Margin = Padding.Empty;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    /// <summary>Gets whether the logo could be decoded. If not, the box is not shown and the header says so.</summary>
    public bool IsDecoded => image.IsDecoded;

    /// <inheritdoc/>
    public override Size GetPreferredSize(Size proposedSize) =>
        image.Fit(new Size(LogicalToDeviceUnits(logicalMaxWidth), LogicalToDeviceUnits(logicalHeight)));

    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        e.Graphics.Clear(BackColor);
        image.Draw(e.Graphics, ClientRectangle);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            image.Dispose();
        }

        base.Dispose(disposing);
    }
}
