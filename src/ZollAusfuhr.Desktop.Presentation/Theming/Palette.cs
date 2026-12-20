namespace ZollAusfuhr.Desktop.Presentation.Theming;

/// <summary>
/// The one colour scheme of the desktop application (<c>docs/ui-guidelines.md</c> section 2): the look of a normal Windows program, grey
/// window surfaces with white lists and fields, black text, one neutral blue for marks, selection and focus. The same for every tenant.
/// The desktop maps these values to drawing colours in its <c>Theme</c>; nothing else defines colours.
/// </summary>
public static class Palette
{
    /// <summary>Background of windows, lists and input fields.</summary>
    public static readonly Rgb Window = Rgb.FromHex("#FFFFFF");

    /// <summary>Background of the window itself, its frames, toolbar and status bar: the grey of Windows controls.</summary>
    public static readonly Rgb Surface = Rgb.FromHex("#F0F0F0");

    /// <summary>Background of a field that can be read but not changed, a little lighter than the window, so that it still reads as a field.</summary>
    public static readonly Rgb ReadOnlyField = Rgb.FromHex("#F7F7F7");

    /// <summary>Lines between areas and around fields. Decoration only, never the only sign of anything.</summary>
    public static readonly Rgb Border = Rgb.FromHex("#C8C8C8");

    /// <summary>Normal text.</summary>
    public static readonly Rgb Text = Rgb.FromHex("#000000");

    /// <summary>Secondary text: hints, captions, the status bar.</summary>
    public static readonly Rgb TextMuted = Rgb.FromHex("#5C5C5C");

    /// <summary>The accent: background of the one primary action per window, focus frame.</summary>
    public static readonly Rgb Accent = Rgb.FromHex("#005FB8");

    /// <summary>The accent while the primary action is pressed or hovered.</summary>
    public static readonly Rgb AccentPressed = Rgb.FromHex("#004A8F");

    /// <summary>Text on the accent.</summary>
    public static readonly Rgb TextOnAccent = Rgb.FromHex("#FFFFFF");

    /// <summary>Status „bereit“ (no findings). Always shown with symbol and word.</summary>
    public static readonly Rgb StatusReady = Rgb.FromHex("#0E700E");

    /// <summary>Status „prüfen“ (warnings). Always shown with symbol and word.</summary>
    public static readonly Rgb StatusCheck = Rgb.FromHex("#8A5300");

    /// <summary>Status „Daten fehlen“ (errors). Always shown with symbol and word.</summary>
    public static readonly Rgb StatusMissing = Rgb.FromHex("#C42B1C");

    /// <summary>Status „erzeugt“ (declaration created). Always shown with symbol and word.</summary>
    public static readonly Rgb StatusCreated = Rgb.FromHex("#005FB8");

    /// <summary>
    /// Opacity (0–255) of the accent over a mark in the PDF view. The printed text below must keep a contrast of 4.5 : 1 (test), so the
    /// fill stays light; the frame in the accent shows the mark.
    /// </summary>
    public const byte MarkFillAlpha = 36;

    /// <summary>Opacity (0–255) of the accent over the mark of the selected value.</summary>
    public const byte MarkSelectedFillAlpha = 72;

    /// <summary>Gets every text colour on every background it is used on. Each pair must reach <see cref="Contrast.MinimumForText"/>.</summary>
    public static IReadOnlyList<TextColourPair> TextPairs { get; } = BuildTextPairs();

    private static List<TextColourPair> BuildTextPairs()
    {
        var pairs = new List<TextColourPair>
        {
            new("Primary action", TextOnAccent, Accent),
            new("Primary action pressed", TextOnAccent, AccentPressed),
        };
        // Black printed text on a white page below the marks of the PDF view.
        pairs.Add(new("Printed text below a mark", Rgb.FromHex("#000000"), Blend(Accent, Window, MarkFillAlpha)));
        pairs.Add(new("Printed text below the selected mark", Rgb.FromHex("#000000"), Blend(Accent, Window, MarkSelectedFillAlpha)));
        foreach (var (name, background) in new[] { ("window", Window), ("surface", Surface), ("read-only field", ReadOnlyField) })
        {
            pairs.Add(new($"Text on {name}", Text, background));
            pairs.Add(new($"Muted text on {name}", TextMuted, background));
            pairs.Add(new($"Status ready on {name}", StatusReady, background));
            pairs.Add(new($"Status check on {name}", StatusCheck, background));
            pairs.Add(new($"Status missing on {name}", StatusMissing, background));
            pairs.Add(new($"Status created on {name}", StatusCreated, background));
            pairs.Add(new($"Link on {name}", Accent, background));
        }

        return pairs;
    }

    /// <summary>Gets the colour of <paramref name="top"/> laid with the opacity <paramref name="alpha"/> over <paramref name="below"/>.</summary>
    public static Rgb Blend(Rgb top, Rgb below, byte alpha)
    {
        static byte Mix(byte a, byte b, byte alpha) => (byte)Math.Round(((a * alpha) + (b * (255 - alpha))) / 255.0);
        return new Rgb(Mix(top.R, below.R, alpha), Mix(top.G, below.G, alpha), Mix(top.B, below.B, alpha));
    }
}
