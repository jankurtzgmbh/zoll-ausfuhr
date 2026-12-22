namespace ZollAusfuhr.Desktop;

/// <summary>
/// Keeps the application running while one main window replaces another (tenant switch): the next window is shown where the current one
/// is, and only then the current one is closed, so that the application never disappears from the screen. It ends with the last window.
/// </summary>
internal sealed class WindowSwitcher : ApplicationContext
{
    /// <summary>Shows <paramref name="next"/> as the main window and closes the one before it.</summary>
    /// <param name="next">The new main window.</param>
    public void Show(Form next)
    {
        ArgumentNullException.ThrowIfNull(next);
        var previous = MainForm;
        if (previous is not null)
        {
            next.StartPosition = FormStartPosition.Manual;
            next.Bounds = previous.WindowState == FormWindowState.Normal ? previous.Bounds : previous.RestoreBounds;
            if (previous.WindowState == FormWindowState.Maximized)
            {
                next.WindowState = FormWindowState.Maximized;
            }
        }

        // Before the old window closes: closing the main window would end the application.
        MainForm = next;
        next.Show();
        previous?.Close();
        next.Activate();
    }
}
