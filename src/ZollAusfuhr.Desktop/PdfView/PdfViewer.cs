using System.ComponentModel;
using System.Drawing.Drawing2D;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.PdfView;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop.PdfView;

/// <summary>
/// The invoice next to the document list (plan D4): one page at a time with page buttons and zoom, the places where the values were read marked
/// on the page. A click on a mark selects its value (<see cref="FieldSelected"/>); <see cref="Reveal"/> goes the other way. It only draws what
/// <see cref="PdfViewPresenter"/> computes.
/// </summary>
internal sealed class PdfViewer : UserControl
{
    // A page is never drawn wider than this; a larger zoom stretches the picture instead of using hundreds of megabytes.
    private const int MaxPictureWidth = 4000;
    private const int MinPictureWidth = 16;

    private readonly IPdfRenderer renderer;
    private readonly PdfViewPresenter presenter = new();
    private readonly ToolTip toolTip = new();
    private readonly PageCanvas canvas;
    private readonly Control toolbar;
    private readonly Button back;
    private readonly Label pageText;
    private readonly Button forward;
    private readonly Button zoomOut;
    private readonly Label zoomText;
    private readonly Button zoomIn;
    private readonly Button fitWidth;
    private readonly Label note;
    private readonly Label message;
    private IRenderedPdf? document;
    private CancellationTokenSource? opening;
    private CancellationTokenSource? rendering;
    private Bitmap? picture;
    private (int Page, int Width) pictureKey;
    private (int Page, int Width) wantedKey;
    private string? shownSelection;
    private DocumentCheck? currentCheck;
    private string? hoveredField;
    private int loads;
    private bool showing;
    private bool showAgain;
    private bool disposed;

    public PdfViewer(IPdfRenderer renderer)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        this.renderer = renderer;
        SuspendLayout();
        Name = "pdfViewer";
        AccessibleName = DesktopText.Get("Pdf_ViewName");
        AccessibleRole = AccessibleRole.Grouping;
        BackColor = Theme.Window;
        Margin = Padding.Empty;

        back = ToolButton("pdfBack", "Pdf_Back", "Pdf_BackName", "Pdf_BackToolTip", presenter.GoBack);
        pageText = ToolLabel("pdfPageText", "Pdf_PageOf");
        forward = ToolButton("pdfForward", "Pdf_Forward", "Pdf_ForwardName", "Pdf_ForwardToolTip", presenter.GoForward);
        zoomOut = ToolButton("pdfZoomOut", "Pdf_ZoomOut", "Pdf_ZoomOutName", "Pdf_ZoomOutToolTip", presenter.ZoomOut);
        zoomText = ToolLabel("pdfZoomText", "Pdf_ZoomName");
        zoomIn = ToolButton("pdfZoomIn", "Pdf_ZoomIn", "Pdf_ZoomInName", "Pdf_ZoomInToolTip", presenter.ZoomIn);
        fitWidth = ToolButton("pdfFitWidth", "Pdf_FitWidth", "Pdf_FitWidthName", "Pdf_FitWidthToolTip", presenter.FitWidth);
        zoomOut.Margin = new Padding(Spacing.Small, 0, 0, 0);
        var bar = new FlowLayoutPanel
        {
            Name = "pdfToolbar",
            AccessibleName = DesktopText.Get("Pdf_ToolbarName"),
            AccessibleRole = AccessibleRole.ToolBar,
            AutoSize = true,
            Dock = DockStyle.Fill,
            WrapContents = false,
            Margin = new Padding(0, 0, 0, Spacing.Small),
        };
        bar.Controls.AddRange([back, pageText, forward, zoomOut, zoomText, zoomIn, fitWidth]);
        toolbar = bar;

        note = new Label
        {
            Name = "pdfNote",
            AccessibleName = DesktopText.Get("Main_StatusProblemSymbolName"),
            ForeColor = Theme.Text,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, Spacing.Small),
            Visible = false,
        };

        canvas = new PageCanvas
        {
            Name = "pdfPage",
            AccessibleName = DesktopText.Get("Pdf_ViewName"),
            AccessibleRole = AccessibleRole.Graphic,
            Dock = DockStyle.Fill,
            BackColor = Theme.Surface,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = Padding.Empty,
        };
        canvas.Paint += PaintPage;
        canvas.Resize += (_, _) => TellViewport();
        canvas.MouseMove += (_, e) => Hover(e.Location);
        canvas.MouseLeave += (_, _) => Hover(null);
        canvas.MouseDown += (_, e) => ClickPage(e);
        canvas.MouseWheel += Wheel;

        message = new Label
        {
            Name = "pdfMessage",
            AccessibleName = DesktopText.Get("Pdf_ViewName"),
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Surface,
            BorderStyle = BorderStyle.FixedSingle,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Padding = Theme.All(Spacing.Large),
            Margin = Padding.Empty,
        };

        // Page and message share one panel instead of one table cell; only one of them is visible.
        var stage = new Panel { Name = "pdfStage", AccessibleName = DesktopText.Get("Pdf_ViewName"), Dock = DockStyle.Fill, Margin = Padding.Empty };
        stage.Controls.Add(canvas);
        stage.Controls.Add(message);

        var layout = new TableLayoutPanel
        {
            Name = "pdfLayout",
            AccessibleName = DesktopText.Get("Pdf_ViewName"),
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        layout.Controls.Add(toolbar, 0, 0);
        layout.Controls.Add(note, 0, 1);
        layout.Controls.Add(stage, 0, 2);
        Controls.Add(layout);

        presenter.Changed += (_, _) => ShowState();
        ShowState();
        ResumeLayout(performLayout: true);
    }

    /// <summary>Raised when the user clicked the mark of a value. The argument is the path of the value, e.g. <c>invoices[0].number</c>.</summary>
    public event EventHandler<string>? FieldSelected;

    /// <summary>Gets the path of the PDF shown, or <see langword="null"/>.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? DocumentPath { get; private set; }

    /// <summary>Gets whether a document is being opened or a page drawn. The screenshot tool waits until it is done.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsBusy => opening is not null || rendering is not null;

    /// <summary>Gets the page and the width in pixels of the picture that is drawn now, for the tests.</summary>
    internal (int Page, int Width) DrawnPicture => pictureKey;

    /// <summary>Gets the presenter, for the screenshot tool and the tests.</summary>
    internal PdfViewPresenter Presenter => presenter;

    /// <summary>Opens a PDF and shows its first page with the marks of the check.</summary>
    /// <param name="path">The full path of the PDF.</param>
    /// <param name="check">What the check found, or <see langword="null"/> while it is not checked yet.</param>
    public async Task ShowDocumentAsync(string path, DocumentCheck? check)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        CloseDocument();
        DocumentPath = path;
        currentCheck = check;
        var load = ++loads;
        var cancellation = new CancellationTokenSource();
        opening = cancellation;
        presenter.ShowLoading();
        try
        {
            var opened = await renderer.OpenAsync(path, cancellation.Token).ConfigureAwait(true);
            if (load != loads || disposed)
            {
                opened.Dispose();
                return;
            }

            document = opened;
            opening = null;
            // A check that finished while the file was being opened (UpdateCheck) is newer than the one the call started with.
            presenter.ShowDocument(opened.Pages, currentCheck);
        }
        catch (OperationCanceledException)
        {
            // Another document was selected meanwhile, or the window closed.
        }
#pragma warning disable CA1031 // Whatever the renderer of Windows reports (missing, locked, damaged, password), the view says it in German.
        catch (Exception)
#pragma warning restore CA1031
        {
            if (load == loads && !disposed)
            {
                opening = null;
                presenter.ShowProblem();
            }
        }
        finally
        {
            if (load == loads)
            {
                opening = null;
            }

            cancellation.Dispose();
        }
    }

    /// <summary>Takes the marks of a check that finished while the document is shown.</summary>
    /// <param name="check">What the check found.</param>
    public void UpdateCheck(DocumentCheck? check)
    {
        if (DocumentPath is null)
        {
            return;
        }

        // While the file is still being opened the marks are kept for it; the opening takes them when it is through.
        currentCheck = check;
        if (document is not null)
        {
            presenter.UpdateCheck(check);
        }
    }

    /// <summary>Closes the document and asks to select one.</summary>
    public void ShowNothing()
    {
        CloseDocument();
        DocumentPath = null;
        currentCheck = null;
        presenter.Clear();
    }

    /// <summary>Goes to the place of a value and selects it.</summary>
    /// <param name="field">The path of the value, e.g. <c>invoices[1].number</c>.</param>
    /// <returns><see langword="true"/> if the value has a mark.</returns>
    public bool Reveal(string field) => presenter.Reveal(field);

    /// <inheritdoc/>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        Action? action = keyData switch
        {
            Keys.PageUp => presenter.GoBack,
            Keys.PageDown => presenter.GoForward,
            Keys.Control | Keys.Add or Keys.Control | Keys.Oemplus => presenter.ZoomIn,
            Keys.Control | Keys.Subtract or Keys.Control | Keys.OemMinus => presenter.ZoomOut,
            Keys.Control | Keys.D0 or Keys.Control | Keys.NumPad0 => presenter.FitWidth,
            Keys.Up when canvas.Focused => () => canvas.ScrollBy(-Step()),
            Keys.Down when canvas.Focused => () => canvas.ScrollBy(Step()),
            _ => null,
        };
        if (action is null || !presenter.State.HasDocument)
        {
            return base.ProcessCmdKey(ref msg, keyData);
        }

        action();
        return true;
    }

    /// <inheritdoc/>
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        TellViewport();
    }

    /// <inheritdoc/>
    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        TellViewport();
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !disposed)
        {
            disposed = true;
            CloseDocument();
            toolTip.Dispose();
        }

        base.Dispose(disposing);
    }

    private void CloseDocument()
    {
        // The opening that is still going on must not show its document any more, however it ends.
        loads++;
        opening?.Cancel();
        opening = null;
        rendering?.Cancel();
        rendering = null;
        document?.Dispose();
        document = null;
        picture?.Dispose();
        picture = null;
        pictureKey = default;
        wantedKey = default;
        shownSelection = null;
    }

    // The width the page may take: the area without the vertical scroll bar, whether it is shown or not, so that „Seitenbreite“ does not jump.
    private void TellViewport()
    {
        var bar = SystemInformation.GetVerticalScrollBarWidthForDpi(DeviceDpi);
        presenter.SetViewport(canvas.ClientSize.Width - bar, DeviceDpi);
    }

    // Showing a control creates its window, which resizes the page area and changes the presenter again. That change is shown after the
    // current one instead of inside it: WinForms does not allow to change the visibility of a control while its window is being created.
    private void ShowState()
    {
        if (showing)
        {
            showAgain = true;
            return;
        }

        showing = true;
        try
        {
            for (var round = 0; round < 5; round++)
            {
                showAgain = false;
                ShowStateNow();
                if (!showAgain)
                {
                    break;
                }
            }
        }
        finally
        {
            showing = false;
        }
    }

    private void ShowStateNow()
    {
        var state = presenter.State;
        toolbar.Visible = state.HasDocument;
        canvas.Visible = state.HasDocument;
        message.Visible = !state.HasDocument;
        message.Text = state.MessageIsProblem ? DesktopText.Get("Symbol_Problem") + " " + state.Message : state.Message;
        message.AccessibleName = state.AccessibleName;
        message.ForeColor = state.MessageIsProblem ? Theme.Text : Theme.TextMuted;
        note.Visible = state.Note.Length > 0;
        note.Text = DesktopText.Get("Symbol_Problem") + " " + state.Note;
        pageText.Text = state.PageText;
        pageText.AccessibleName = state.PageText;
        zoomText.Text = state.ZoomText;
        zoomText.AccessibleName = DesktopText.Get("Pdf_ZoomName") + " " + state.ZoomText;
        back.Enabled = state.CanGoBack;
        forward.Enabled = state.CanGoForward;
        zoomIn.Enabled = state.CanZoomIn;
        zoomOut.Enabled = state.CanZoomOut;
        fitWidth.Enabled = !state.IsFitWidth;
        canvas.AccessibleName = state.AccessibleName;
        if (!state.HasDocument)
        {
            return;
        }

        canvas.AutoScrollMinSize = new Size(state.PageWidth + (2 * state.Margin), state.PageHeight + (2 * state.Margin));
        // While the view has no width yet (the list was just filled), nothing is drawn; the resize that follows draws the page.
        var wanted = (state.PageNumber, state.PageWidth);
        if (wanted == pictureKey)
        {
            // The page asked for is the one drawn already (paging 1 → 2 → 1): a picture of another page that is still being drawn is not
            // wanted any more and must not replace this one.
            rendering?.Cancel();
            rendering = null;
            wantedKey = default;
        }
        else if (wanted != wantedKey && state.PageWidth >= MinPictureWidth)
        {
            Render(state);
        }

        if (presenter.SelectedField != shownSelection)
        {
            shownSelection = presenter.SelectedField;
            ScrollToSelection(state);
        }

        canvas.Invalidate();
    }

    private async void Render(PdfViewState state)
    {
        if (document is null)
        {
            return;
        }

        rendering?.Cancel();
        var cancellation = new CancellationTokenSource();
        rendering = cancellation;
        var key = (state.PageNumber, state.PageWidth);
        wantedKey = key;
        var width = Math.Min(state.PageWidth, MaxPictureWidth);
        var height = (int)Math.Round((double)state.PageHeight * width / Math.Max(state.PageWidth, 1));
        try
        {
            var drawn = await document.RenderAsync(state.PageNumber, width, height, cancellation.Token).ConfigureAwait(true);
            if (cancellation.IsCancellationRequested || disposed || wantedKey != key)
            {
                drawn.Dispose();
                return;
            }

            picture?.Dispose();
            picture = drawn;
            pictureKey = key;
            canvas.Invalidate();
        }
        catch (OperationCanceledException)
        {
            // A newer page or size was asked for.
        }
#pragma warning disable CA1031 // A page that Windows cannot draw is reported in German, never as a crash.
        catch (Exception)
#pragma warning restore CA1031
        {
            if (!cancellation.IsCancellationRequested && !disposed)
            {
                rendering = null;
                ShowNothingWithProblem();
            }
        }
        finally
        {
            if (rendering == cancellation)
            {
                rendering = null;
            }

            cancellation.Dispose();
        }
    }

    private void ShowNothingWithProblem()
    {
        var path = DocumentPath;
        CloseDocument();
        DocumentPath = path;
        presenter.ShowProblem();
    }

    // The upper left corner of the page in the canvas: centred when the page is narrower than the view, otherwise at the margin.
    private Point PageOrigin(PdfViewState state)
    {
        var x = Math.Max(state.Margin, (canvas.ClientSize.Width - state.PageWidth) / 2);
        return new Point(x + canvas.AutoScrollPosition.X, state.Margin + canvas.AutoScrollPosition.Y);
    }

    private void PaintPage(object? sender, PaintEventArgs e)
    {
        var state = presenter.State;
        if (!state.HasDocument)
        {
            return;
        }

        var origin = PageOrigin(state);
        var page = new Rectangle(origin, new Size(state.PageWidth, state.PageHeight));
        var graphics = e.Graphics;
        using (var white = new SolidBrush(Theme.Window))
        {
            graphics.FillRectangle(white, page);
        }

        // A picture of the same page in another size is stretched until the new one is drawn, so zooming never shows an empty page.
        if (picture is not null && pictureKey.Page == state.PageNumber)
        {
            graphics.InterpolationMode = picture.Width == page.Width ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
            graphics.DrawImage(picture, page);
        }

        using (var border = new Pen(Theme.Border))
        {
            graphics.DrawRectangle(border, page.X - 1, page.Y - 1, page.Width + 1, page.Height + 1);
        }

        using var fill = new SolidBrush(Theme.MarkFill);
        using var selectedFill = new SolidBrush(Theme.MarkSelectedFill);
        using var line = new Pen(Theme.Accent, 1);
        using var selectedLine = new Pen(Theme.Accent, Math.Max(2, LogicalToDeviceUnits(2)));
        foreach (var mark in state.Marks.OrderBy(mark => mark.IsSelected))
        {
            var box = new Rectangle(origin.X + mark.X, origin.Y + mark.Y, mark.Width, mark.Height);
            graphics.FillRectangle(mark.IsSelected ? selectedFill : fill, box);
            graphics.DrawRectangle(mark.IsSelected ? selectedLine : line, box);
        }
    }

    private void ScrollToSelection(PdfViewState state)
    {
        if (presenter.SelectedBounds() is not { } bounds)
        {
            return;
        }

        // Scroll positions are counted from the page area, without the current scroll offset; the value gets some room above it.
        var x = Math.Max(state.Margin, (canvas.ClientSize.Width - state.PageWidth) / 2) + bounds.X;
        var y = state.Margin + bounds.Y;
        var room = LogicalToDeviceUnits(Spacing.Large * 2);
        var visible = new Rectangle(-canvas.AutoScrollPosition.X, -canvas.AutoScrollPosition.Y, canvas.ClientSize.Width, canvas.ClientSize.Height);
        if (!visible.Contains(new Rectangle(x, y, bounds.Width, bounds.Height)))
        {
            canvas.AutoScrollPosition = new Point(Math.Max(0, x - room), Math.Max(0, y - room));
        }
    }

    private MarkView? MarkAt(Point location)
    {
        var state = presenter.State;
        if (!state.HasDocument)
        {
            return null;
        }

        var origin = PageOrigin(state);
        return presenter.HitTest(location.X - origin.X, location.Y - origin.Y);
    }

    private void Hover(Point? location)
    {
        var mark = location is { } point ? MarkAt(point) : null;
        canvas.Cursor = mark is null ? Cursors.Default : Cursors.Hand;
        if (mark?.Field != hoveredField)
        {
            hoveredField = mark?.Field;
            toolTip.SetToolTip(canvas, mark?.ToolTip ?? string.Empty);
        }
    }

    private void ClickPage(MouseEventArgs e)
    {
        canvas.Focus();
        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        var mark = MarkAt(e.Location);
        presenter.Select(mark?.Field);
        if (mark is not null)
        {
            FieldSelected?.Invoke(this, mark.Field);
        }
    }

    // Strg and the wheel zoom, as in other PDF programs; the wheel alone scrolls.
    private void Wheel(object? sender, MouseEventArgs e)
    {
        if ((ModifierKeys & Keys.Control) == 0)
        {
            return;
        }

        if (e is HandledMouseEventArgs handled)
        {
            handled.Handled = true;
        }

        if (e.Delta > 0)
        {
            presenter.ZoomIn();
        }
        else if (e.Delta < 0)
        {
            presenter.ZoomOut();
        }
    }

    private int Step() => LogicalToDeviceUnits(5 * Spacing.Unit);

    private Button ToolButton(string name, string text, string accessibleName, string toolTipText, Action action)
    {
        var button = new Button
        {
            Name = name,
            Text = DesktopText.Get(text),
            AccessibleName = DesktopText.Get(accessibleName),
            Margin = new Padding(0, 0, Spacing.Half, 0),
        };
        Theme.StyleSecondary(button);

        // Compact like the buttons of a toolbar, so that the whole bar fits in one line beside a narrow page.
        button.Padding = new Padding(Spacing.Half, 0, Spacing.Half, 0);
        button.MinimumSize = new Size(3 * Spacing.Unit, 0);
        button.Click += (_, _) => action();
        toolTip.SetToolTip(button, DesktopText.Get(toolTipText));
        return button;
    }

    private static Label ToolLabel(string name, string accessibleNameKey) => new()
    {
        Name = name,
        AccessibleName = DesktopText.Get(accessibleNameKey),
        ForeColor = Theme.Text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        TextAlign = ContentAlignment.MiddleLeft,
        Margin = new Padding(Spacing.Half, 0, Spacing.Half, 0),
    };

    /// <summary>The area the page is drawn in: scrolls, takes the focus, and paints without flicker.</summary>
    private sealed class PageCanvas : Panel
    {
        public PageCanvas()
        {
            AutoScroll = true;
            TabStop = true;
            DoubleBuffered = true;
            SetStyle(ControlStyles.Selectable | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        public void ScrollBy(int delta) =>
            AutoScrollPosition = new Point(-AutoScrollPosition.X, Math.Max(0, -AutoScrollPosition.Y + delta));

        // Arrow keys reach the canvas instead of moving the focus, so that the page scrolls with them.
        protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down || base.IsInputKey(keyData);

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            base.OnMouseDown(e);
        }

        protected override void OnScroll(ScrollEventArgs se)
        {
            base.OnScroll(se);
            Invalidate();
        }
    }
}
