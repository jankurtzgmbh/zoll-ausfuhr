namespace ZollAusfuhr.Desktop.Presentation.PdfView;

/// <summary>A mark on the page that is shown, in device pixels from the upper left corner of the page.</summary>
/// <param name="Field">The path of the value in the document.</param>
/// <param name="ToolTip">What the tooltip says: the name of the value and the text read.</param>
/// <param name="X">The left edge.</param>
/// <param name="Y">The upper edge.</param>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
/// <param name="IsSelected">Whether the value is the one selected (drawn stronger).</param>
public sealed record MarkView(string Field, string ToolTip, int X, int Y, int Width, int Height, bool IsSelected);

/// <summary>Everything the PDF view shows, as text and sizes in device pixels. The control only lays it out and draws it.</summary>
public sealed record PdfViewState
{
    /// <summary>Gets whether a document is open and a page can be drawn.</summary>
    public bool HasDocument { get; init; }

    /// <summary>Gets the sentence shown instead of a page: nothing selected, loading, or why the invoice cannot be shown.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>Gets whether <see cref="Message"/> reports a problem (shown with the problem symbol).</summary>
    public bool MessageIsProblem { get; init; }

    /// <summary>Gets a note below the toolbar, e.g. that the marks are missing on a turned page. Empty if there is none.</summary>
    public string Note { get; init; } = string.Empty;

    /// <summary>Gets the page shown, starting at 1; 0 without a document.</summary>
    public int PageNumber { get; init; }

    /// <summary>Gets the number of pages.</summary>
    public int PageCount { get; init; }

    /// <summary>Gets the page text, e.g. „Seite 1 von 2“.</summary>
    public string PageText { get; init; } = string.Empty;

    /// <summary>Gets whether there is a page before the one shown.</summary>
    public bool CanGoBack { get; init; }

    /// <summary>Gets whether there is a page after the one shown.</summary>
    public bool CanGoForward { get; init; }

    /// <summary>Gets whether the page can be shown larger.</summary>
    public bool CanZoomIn { get; init; }

    /// <summary>Gets whether the page can be shown smaller.</summary>
    public bool CanZoomOut { get; init; }

    /// <summary>Gets whether the page follows the width of the view.</summary>
    public bool IsFitWidth { get; init; }

    /// <summary>Gets the size as text, e.g. „100 %“ (100 % is the printed size).</summary>
    public string ZoomText { get; init; } = string.Empty;

    /// <summary>Gets the device pixels per point.</summary>
    public double Scale { get; init; }

    /// <summary>Gets the width of the page in device pixels.</summary>
    public int PageWidth { get; init; }

    /// <summary>Gets the height of the page in device pixels.</summary>
    public int PageHeight { get; init; }

    /// <summary>Gets the space around the page in device pixels.</summary>
    public int Margin { get; init; }

    /// <summary>Gets the marks on the page shown.</summary>
    public IReadOnlyList<MarkView> Marks { get; init; } = [];

    /// <summary>Gets the accessible name of the page area, e.g. „Rechnung, Seite 1 von 2, 12 markierte Werte“.</summary>
    public string AccessibleName { get; init; } = string.Empty;
}
