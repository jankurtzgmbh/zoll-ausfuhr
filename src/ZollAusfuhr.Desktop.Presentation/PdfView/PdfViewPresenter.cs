using System.Globalization;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop.Presentation.PdfView;

/// <summary>
/// The PDF view next to the document list: which page is shown, how large, and where the marks of the values lie (plan D4, ADR 0008).
/// The control renders the page and draws what <see cref="State"/> says; it computes nothing itself.
/// </summary>
/// <remarks>
/// The marks come from the reading of the PDF (<see cref="SourceMark"/>, in points from the upper left corner). They are only drawn on a page
/// whose size as rendered matches the size the reading saw; a turned or cropped page shows no marks and a note instead, never a mark beside
/// the value.
/// </remarks>
public sealed class PdfViewPresenter
{
    /// <summary>The sizes the zoom buttons step through, in percent of the printed size.</summary>
    public static readonly IReadOnlyList<int> ZoomSteps = [50, 75, 100, 125, 150, 200, 300];

    // Sizes that differ by less than this (in points) are the same page; the reading rounds differently from the renderer.
    private const double SizeTolerance = 1.0;
    private const double PointsPerInch = 72.0;

    private IReadOnlyList<PageSize> pages = [];
    private IReadOnlyList<PageSize> readPages = [];
    private IReadOnlyList<SourceMark> marks = [];
    private string message = DesktopText.Get("Pdf_NothingSelected");
    private bool messageIsProblem;
    private int page;
    private int? zoomPercent;
    private int viewportWidth = 800;
    private int dpi = 96;

    /// <summary>Raised when <see cref="State"/> changed.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets the path of the value selected, or <see langword="null"/>.</summary>
    public string? SelectedField { get; private set; }

    /// <summary>Gets what the view shows now.</summary>
    public PdfViewState State => BuildState();

    /// <summary>Shows the sentence for an empty view: no document selected.</summary>
    public void Clear() => ShowMessage(DesktopText.Get("Pdf_NothingSelected"), problem: false);

    /// <summary>Shows that the document is being opened.</summary>
    public void ShowLoading() => ShowMessage(DesktopText.Get("Pdf_Loading"), problem: false);

    /// <summary>Shows that the document cannot be shown. The list says why it cannot be read, if it cannot.</summary>
    public void ShowProblem() => ShowMessage(DesktopText.Get("Pdf_CannotShow"), problem: true);

    /// <summary>Shows that the document is too large to be shown (too many pages, a page too big, or a file too large).</summary>
    public void ShowTooLarge() => ShowMessage(DesktopText.Get("Pdf_TooLarge"), problem: true);

    /// <summary>Shows an opened document on its first page.</summary>
    /// <param name="shownPages">The size of every page as the renderer shows it, in points.</param>
    /// <param name="check">What the check found, with the marks, or <see langword="null"/> while it is not checked yet.</param>
    public void ShowDocument(IReadOnlyList<PageSize> shownPages, DocumentCheck? check)
    {
        ArgumentNullException.ThrowIfNull(shownPages);
        if (shownPages.Count == 0)
        {
            ShowProblem();
            return;
        }

        if (!PdfLimits.AreShowable(shownPages))
        {
            ShowTooLarge();
            return;
        }

        pages = shownPages;
        page = 1;
        SelectedField = null;
        message = string.Empty;
        messageIsProblem = false;
        TakeMarks(check);
        OnChanged();
    }

    /// <summary>Takes the marks of a check that finished while the document was already shown. Page and size stay.</summary>
    /// <param name="check">What the check found.</param>
    public void UpdateCheck(DocumentCheck? check)
    {
        TakeMarks(check);
        OnChanged();
    }

    /// <summary>Tells the presenter how wide the visible area is, so that „Seitenbreite“ fits, and how many pixels an inch has.</summary>
    /// <param name="width">The width of the visible area in device pixels, without the vertical scroll bar.</param>
    /// <param name="dotsPerInch">The DPI of the screen (96 at 100 %).</param>
    public void SetViewport(int width, int dotsPerInch)
    {
        width = Math.Max(width, 1);
        dotsPerInch = Math.Max(dotsPerInch, 1);
        if (width == viewportWidth && dotsPerInch == dpi)
        {
            return;
        }

        viewportWidth = width;
        dpi = dotsPerInch;
        OnChanged();
    }

    /// <summary>Shows the page before.</summary>
    public void GoBack() => GoTo(page - 1);

    /// <summary>Shows the page after.</summary>
    public void GoForward() => GoTo(page + 1);

    /// <summary>Shows a page; a number outside the document is ignored.</summary>
    /// <param name="number">The page, starting at 1.</param>
    public void GoTo(int number)
    {
        if (pages.Count == 0 || number < 1 || number > pages.Count || number == page)
        {
            return;
        }

        page = number;
        OnChanged();
    }

    /// <summary>Shows the page one step larger.</summary>
    public void ZoomIn()
    {
        if (NextStep(up: true) is { } step)
        {
            zoomPercent = step;
            OnChanged();
        }
    }

    /// <summary>Shows the page one step smaller.</summary>
    public void ZoomOut()
    {
        if (NextStep(up: false) is { } step)
        {
            zoomPercent = step;
            OnChanged();
        }
    }

    /// <summary>Lets the page follow the width of the view (the start setting).</summary>
    public void FitWidth()
    {
        if (zoomPercent is not null)
        {
            zoomPercent = null;
            OnChanged();
        }
    }

    /// <summary>Shows the place of a value: goes to its page and selects it. The control scrolls it into view.</summary>
    /// <param name="field">The path of the value, e.g. <c>invoices[0].number</c>.</param>
    /// <returns><see langword="true"/> if the value has a mark; otherwise nothing changes.</returns>
    public bool Reveal(string field)
    {
        ArgumentNullException.ThrowIfNull(field);
        var first = marks.FirstOrDefault(mark => mark.Field == field && ShowsMarks(mark.Page));
        if (first is null)
        {
            return false;
        }

        page = first.Page;
        SelectedField = field;
        OnChanged();
        return true;
    }

    /// <summary>Selects the value whose mark was clicked, or nothing.</summary>
    /// <param name="field">The path of the value, or <see langword="null"/>.</param>
    public void Select(string? field)
    {
        if (field != SelectedField)
        {
            SelectedField = field;
            OnChanged();
        }
    }

    /// <summary>Finds the mark under a point of the page shown; the smallest one if marks lie on top of each other.</summary>
    /// <param name="x">The distance from the left page edge in device pixels.</param>
    /// <param name="y">The distance from the upper page edge in device pixels.</param>
    public MarkView? HitTest(int x, int y) =>
        State.Marks
            .Where(mark => x >= mark.X && x <= mark.X + mark.Width && y >= mark.Y && y <= mark.Y + mark.Height)
            .OrderBy(mark => (long)mark.Width * mark.Height)
            .FirstOrDefault();

    /// <summary>Gets the rectangle around all marks of the selected value on the page shown, in device pixels, to scroll it into view.</summary>
    public (int X, int Y, int Width, int Height)? SelectedBounds()
    {
        var selected = State.Marks.Where(mark => mark.IsSelected).ToList();
        if (selected.Count == 0)
        {
            return null;
        }

        var left = selected.Min(mark => mark.X);
        var top = selected.Min(mark => mark.Y);
        return (left, top, selected.Max(mark => mark.X + mark.Width) - left, selected.Max(mark => mark.Y + mark.Height) - top);
    }

    private void ShowMessage(string text, bool problem)
    {
        pages = [];
        readPages = [];
        marks = [];
        page = 0;
        SelectedField = null;
        message = text;
        messageIsProblem = problem;
        OnChanged();
    }

    private void TakeMarks(DocumentCheck? check)
    {
        marks = check?.Marks ?? [];
        readPages = check?.Pages ?? [];
        if (SelectedField is not null && marks.All(mark => mark.Field != SelectedField))
        {
            SelectedField = null;
        }
    }

    // Marks are only drawn where the page as rendered is the page as read; otherwise they could lie beside the value.
    private bool ShowsMarks(int number)
    {
        if (number < 1 || number > pages.Count || number > readPages.Count)
        {
            return false;
        }

        var shown = pages[number - 1];
        var read = readPages[number - 1];
        return Math.Abs(shown.Width - read.Width) <= SizeTolerance && Math.Abs(shown.Height - read.Height) <= SizeTolerance;
    }

    private double FitScale()
    {
        var margin = 2 * Margin();
        return Math.Max(viewportWidth - margin, 1) / pages[page - 1].Width;
    }

    private double Scale() => zoomPercent is { } percent ? percent / 100.0 * dpi / PointsPerInch : FitScale();

    private double Percent() => Scale() * PointsPerInch / dpi * 100.0;

    private int? NextStep(bool up)
    {
        if (pages.Count == 0)
        {
            return null;
        }

        var current = Percent();
        return up
            ? ZoomSteps.Where(step => step > current + 0.5).Cast<int?>().FirstOrDefault()
            : ZoomSteps.Where(step => step < current - 0.5).Cast<int?>().LastOrDefault();
    }

    private int Margin() => (int)Math.Round(Spacing.Medium * dpi / 96.0);

    private PdfViewState BuildState()
    {
        if (pages.Count == 0)
        {
            return new PdfViewState
            {
                Message = message,
                MessageIsProblem = messageIsProblem,
                AccessibleName = DesktopText.Format("Pdf_AccessibleEmpty", message),
            };
        }

        var scale = Scale();
        var size = pages[page - 1];
        var showsMarks = ShowsMarks(page);
        var views = showsMarks
            ? marks.Where(mark => mark.Page == page).Select(mark => ToView(mark, scale)).ToList()
            : [];
        var hasMarks = marks.Any(mark => mark.Page == page);
        var pageText = DesktopText.Format("Pdf_PageOf", page, pages.Count);
        return new PdfViewState
        {
            HasDocument = true,
            Note = hasMarks && !showsMarks ? DesktopText.Get("Pdf_MarksUnavailable") : string.Empty,
            PageNumber = page,
            PageCount = pages.Count,
            PageText = pageText,
            CanGoBack = page > 1,
            CanGoForward = page < pages.Count,
            CanZoomIn = NextStep(up: true) is not null,
            CanZoomOut = NextStep(up: false) is not null,
            IsFitWidth = zoomPercent is null,
            ZoomText = DesktopText.Format("Pdf_ZoomPercent", Math.Round(Percent()).ToString("0", CultureInfo.GetCultureInfo("de-DE"))),
            Scale = scale,
            PageWidth = (int)Math.Round(size.Width * scale),
            PageHeight = (int)Math.Round(size.Height * scale),
            Margin = Margin(),
            Marks = views,
            AccessibleName = DesktopText.Format("Pdf_AccessiblePage", pageText, views.Count),
        };
    }

    private MarkView ToView(SourceMark mark, double scale)
    {
        var left = (int)Math.Floor(mark.Left * scale);
        var top = (int)Math.Floor(mark.Top * scale);
        var right = (int)Math.Ceiling(mark.Right * scale);
        var bottom = (int)Math.Ceiling(mark.Bottom * scale);
        return new MarkView(
            mark.Field,
            DesktopText.Format("Pdf_MarkToolTip", mark.Label, mark.Text),
            left,
            top,
            right - left,
            bottom - top,
            mark.Field == SelectedField);
    }

    private void OnChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
