namespace ZollAusfuhr.Desktop;

/// <summary>
/// A label that always draws one line and cuts a longer text with „…“ (<c>docs/ui-guidelines.md</c> 7, dense content).
/// A normal label wraps whenever its row gives it the height, so a long path would push other text out of view.
/// The whole text belongs in a tooltip.
/// </summary>
internal sealed class SingleLineLabel : Label
{
    private const TextFormatFlags Flags =
        TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter |
        TextFormatFlags.NoPrefix | TextFormatFlags.Left;

    public SingleLineLabel()
    {
        AutoSize = false;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
    }

    /// <inheritdoc/>
    public override Size GetPreferredSize(Size proposedSize) =>
        new(proposedSize.Width, TextRenderer.MeasureText("Ag", Font, Size.Empty, Flags).Height + Padding.Vertical);

    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        e.Graphics.Clear(BackColor);
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor, BackColor, Flags);
    }
}
