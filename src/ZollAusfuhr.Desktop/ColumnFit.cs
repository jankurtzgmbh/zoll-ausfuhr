namespace ZollAusfuhr.Desktop;

/// <summary>Keeps the columns of a list as wide as the list.</summary>
internal static class ColumnFit
{
    /// <summary>
    /// Calls <paramref name="fit"/> when the list is created or resized, but not while it is already running. New column widths can show or
    /// hide a scroll bar, which resizes the list again; in a low list this went on until the program hung.
    /// </summary>
    /// <param name="list">The list.</param>
    /// <param name="fit">Sets the column widths.</param>
    public static void KeepColumnsFitted(this ListView list, Action fit)
    {
        var fitting = false;
        void Fit(object? sender, EventArgs e)
        {
            if (fitting)
            {
                return;
            }

            fitting = true;
            try
            {
                fit();
            }
            finally
            {
                fitting = false;
            }
        }

        list.SizeChanged += Fit;
        list.HandleCreated += Fit;
    }
}
