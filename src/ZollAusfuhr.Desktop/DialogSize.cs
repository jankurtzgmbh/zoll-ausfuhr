namespace ZollAusfuhr.Desktop;

/// <summary>
/// Sizes the resizable dialogs so that they always lie inside the working area of their screen (a laptop at 200 % leaves about
/// 1500 × 950 logical pixels): the wanted size where there is room, else as much as there is, centred over the owner.
/// </summary>
internal static class DialogSize
{
    /// <summary>
    /// Sizes the dialog when it is loaded. Not in its constructor: a size set there is scaled a second time with the DPI of the screen,
    /// and the dialog gets larger than the screen. A dialog that was placed by hand (<see cref="FormStartPosition.Manual"/>) is left alone.
    /// </summary>
    /// <param name="form">The dialog.</param>
    /// <param name="preferredClient">The wanted size of the content in logical pixels.</param>
    /// <param name="minimum">The smallest window size in logical pixels.</param>
    public static void FitToScreen(this Form form, Size preferredClient, Size minimum) => form.Load += (_, _) =>
    {
        if (form.StartPosition == FormStartPosition.Manual)
        {
            return;
        }

        var area = Screen.FromControl(form.Owner ?? form).WorkingArea;
        var (bounds, smallest) = Place(
            form.LogicalToDeviceUnits(preferredClient), form.LogicalToDeviceUnits(minimum), form.Size - form.ClientSize, form.Owner?.Bounds ?? area, area);
        form.StartPosition = FormStartPosition.Manual;
        form.MinimumSize = smallest;
        form.Bounds = bounds;
    };

    /// <summary>Places a dialog. All sizes are device pixels.</summary>
    /// <param name="preferredClient">The wanted size of the content.</param>
    /// <param name="minimum">The wanted smallest window size.</param>
    /// <param name="frame">What frame and title bar add to the content.</param>
    /// <param name="owner">The window the dialog is centred over.</param>
    /// <param name="workingArea">The screen without the taskbar.</param>
    internal static (Rectangle Bounds, Size Minimum) Place(Size preferredClient, Size minimum, Size frame, Rectangle owner, Rectangle workingArea)
    {
        var width = Math.Min(preferredClient.Width + frame.Width, workingArea.Width);
        var height = Math.Min(preferredClient.Height + frame.Height, workingArea.Height);
        var x = Math.Clamp(owner.Left + ((owner.Width - width) / 2), workingArea.Left, workingArea.Right - width);
        var y = Math.Clamp(owner.Top + ((owner.Height - height) / 2), workingArea.Top, workingArea.Bottom - height);
        return (new Rectangle(x, y, width, height), new Size(Math.Min(minimum.Width, width), Math.Min(minimum.Height, height)));
    }
}
