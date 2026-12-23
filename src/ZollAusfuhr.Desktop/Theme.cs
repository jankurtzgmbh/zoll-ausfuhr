using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop;

/// <summary>
/// Colours, fonts and spacing of every form, taken from <see cref="Palette"/> and <see cref="Spacing"/>.
/// Forms never use colour or spacing literals (<c>docs/ui-guidelines.md</c> 7).
/// </summary>
internal static class Theme
{
    public static Color Window { get; } = ToColor(Palette.Window);

    public static Color Surface { get; } = ToColor(Palette.Surface);

    public static Color ReadOnlyField { get; } = ToColor(Palette.ReadOnlyField);

    public static Color Border { get; } = ToColor(Palette.Border);

    public static Color Text { get; } = ToColor(Palette.Text);

    public static Color TextMuted { get; } = ToColor(Palette.TextMuted);

    public static Color Accent { get; } = ToColor(Palette.Accent);

    public static Color AccentPressed { get; } = ToColor(Palette.AccentPressed);

    public static Color TextOnAccent { get; } = ToColor(Palette.TextOnAccent);

    public static Color StatusMissing { get; } = ToColor(Palette.StatusMissing);

    public static Color StatusReady { get; } = ToColor(Palette.StatusReady);

    public static Color StatusCheck { get; } = ToColor(Palette.StatusCheck);

    /// <summary>Gets the fill of a mark in the PDF view: the accent, so light that the text below stays black on nearly white.</summary>
    public static Color MarkFill { get; } = Color.FromArgb(Palette.MarkFillAlpha, Accent);

    /// <summary>Gets the fill of the mark of the selected value, a little stronger; its frame is thicker too.</summary>
    public static Color MarkSelectedFill { get; } = Color.FromArgb(Palette.MarkSelectedFillAlpha, Accent);

    /// <summary>Gets the opaque fill of a selected cell or row in a table: the accent over the window colour, light enough for the text.</summary>
    public static Color SelectionFill { get; } = Color.FromArgb(
        255 - ((255 - Accent.R) * 3 / 10), 255 - ((255 - Accent.G) * 3 / 10), 255 - ((255 - Accent.B) * 3 / 10));

    /// <summary>Gets the colour of the symbol of a document status. The word always stands beside it.</summary>
    public static Color StatusColor(DocumentStatus status) => status switch
    {
        DocumentStatus.Ready or DocumentStatus.Exported => StatusReady,
        DocumentStatus.Review => StatusCheck,
        DocumentStatus.DataMissing or DocumentStatus.Unreadable or DocumentStatus.ExportOpen => StatusMissing,
        _ => TextMuted,
    };

    /// <summary>Gets the font of normal text: Segoe UI 9 pt.</summary>
    public static Font Body { get; } = new("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point);

    /// <summary>Gets the font of names in lists and tiles.</summary>
    public static Font BodyStrong { get; } = new("Segoe UI Semibold", 9f, FontStyle.Regular, GraphicsUnit.Point);

    /// <summary>Gets the font of headings inside a window.</summary>
    public static Font Heading { get; } = new("Segoe UI Semibold", 12f, FontStyle.Regular, GraphicsUnit.Point);

    /// <summary>Gets the font of the product or tenant name in the header.</summary>
    public static Font HeaderTitle { get; } = new("Segoe UI Semibold", 14f, FontStyle.Regular, GraphicsUnit.Point);

    /// <summary>Gets equal padding of <paramref name="units"/> logical pixels on all sides.</summary>
    public static Padding All(int units) => new(units);

    /// <summary>
    /// Gives <paramref name="button"/> the look of the one primary action of a window. Like every button it is a normal Windows button; it
    /// stands out as the default button of its window (blue frame), which the form sets with <c>AcceptButton</c>.
    /// </summary>
    public static void StylePrimary(Button button) => StyleSecondary(button);

    /// <summary>Gives <paramref name="button"/> the neutral look of every other action.</summary>
    public static void StyleSecondary(Button button)
    {
        ArgumentNullException.ThrowIfNull(button);
        button.FlatStyle = FlatStyle.System;
        button.Padding = new Padding(Spacing.Small, Spacing.Half, Spacing.Small, Spacing.Half);
        button.AutoSize = true;
    }

    /// <summary>
    /// Makes buttons that are hidden at first as high as their button row. While hidden they take no part in the scaling to the display, so
    /// above 100 % they would appear lower than the buttons next to them.
    /// </summary>
    /// <param name="buttons">The buttons, in a <see cref="FlowLayoutPanel"/> that has at least one other button.</param>
    public static void FillRowHeight(params Button[] buttons)
    {
        ArgumentNullException.ThrowIfNull(buttons);
        foreach (var button in buttons)
        {
            button.Anchor = AnchorStyles.Top | AnchorStyles.Bottom;
        }
    }

    public static Color ToColor(Rgb rgb) => Color.FromArgb(rgb.R, rgb.G, rgb.B);
}
