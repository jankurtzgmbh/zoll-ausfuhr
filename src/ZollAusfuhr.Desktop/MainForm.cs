using System.ComponentModel;
using ZollAusfuhr.Desktop.Details;
using ZollAusfuhr.Desktop.PdfView;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.Shell;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop;

/// <summary>
/// The main window. It shows the header with the tenant (logo, name, code, „Mandant wechseln …“), the list of loaded documents with their
/// status (or the empty state), beside it the selected invoice as PDF with the places of the values marked, and the status bar with the
/// summary and the progress of the checks, and right of the PDF the data read and the findings (<see cref="DetailsPanel"/>); the manual entries follow in the next steps (<c>docs/ui-guidelines.md</c> 3). It only lays out <see cref="MainWindowState"/> and <see cref="DocumentListState"/>.
/// </summary>
internal sealed class MainForm : Form
{
    private readonly ToolTip toolTip = new();
    private readonly bool canSwitchTenant;
    private readonly MainWindowState windowState;
    private readonly DocumentList? documents;
    private readonly CancellationTokenSource closing = new();
    private readonly IPdfRenderer? renderer;
    private SplitContainer split = null!;
    private PdfViewer? viewer;
    private DetailsPanel? details;
    private SplitContainer? invoiceSplit;
    private Control? viewSwitch;
    private RadioButton? showInvoiceButton;
    private RadioButton? showDataButton;
    private bool dataShown;
    private int? logicalWidthOverride;
    private ListView list = null!;
    private Control emptyState = null!;
    private Control toolbar = null!;
    private Button removeButton = null!;
    private Label statusSymbol = null!;
    private SingleLineLabel statusText = null!;
    private ProgressBar progress = null!;
    private Button cancelChecking = null!;
    private bool rebuilding;
    private bool showPending;
    private (string Path, int? Invoice)? shownSelection;
    private bool disposed;

    /// <summary>Gets the minimum window size of the guidelines in logical pixels. Windows lowers it on a screen that is smaller.</summary>
    public static Size MinimumLogicalSize { get; } = new(1280, 720);

    /// <param name="state">What the window shows besides the list.</param>
    /// <param name="documents">The list of loaded documents, or <see langword="null"/> without a tenant (nothing can be loaded then).</param>
    /// <param name="renderer">Draws the PDF pages; the renderer of Windows if <see langword="null"/> (ADR 0008).</param>
    public MainForm(MainWindowState state, DocumentList? documents = null, IPdfRenderer? renderer = null)
    {
        ArgumentNullException.ThrowIfNull(state);

        windowState = state;
        this.documents = documents;
        this.renderer = documents is null ? null : renderer ?? new WindowsPdfRenderer();
        canSwitchTenant = state.Tenant is not null;
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = state.WindowTitle;
        AccessibleName = state.WindowTitle;
        Font = Theme.Body;
        BackColor = Theme.Window;
        ForeColor = Theme.Text;
        MinimumSize = MinimumLogicalSize;
        Size = MinimumSize;
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;

        var root = new TableLayoutPanel
        {
            Name = "root",
            AccessibleName = state.WindowTitle,
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 1f));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 1f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(BuildHeader(state), 0, 0);
        root.Controls.Add(Separator("headerLine"), 0, 1);
        root.Controls.Add(BuildContent(state), 0, 2);
        root.Controls.Add(Separator("statusLine"), 0, 3);
        root.Controls.Add(BuildStatusBar(state), 0, 4);
        Controls.Add(root);
        if (documents is not null)
        {
            documents.Changed += (_, _) => ShowList();
            EnableDrop(this);
            Shown += (_, _) => ShowList();
        }

        HandleCreated += (_, _) =>
        {
            PlaceSplitter();
            PlaceInvoiceSplitter();
        };
        DpiChanged += (_, _) =>
        {
            PlaceSplitter();
            PlaceInvoiceSplitter();
        };
        SizeChanged += (_, _) => PlaceInvoiceSplitter();

        ShowList();
        ResumeLayout(performLayout: true);
    }

    /// <summary>Raised when the user wants to switch to another tenant (button or Strg+M). The host shows the selection.</summary>
    public event EventHandler? SwitchTenantRequested;

    /// <summary>Gets how many documents are in the list. A switch empties it, so the host asks first if there are any.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int OpenDocumentCount => documents?.Entries.Count ?? 0;

    /// <summary>Gets the PDF view beside the list, or <see langword="null"/> without a tenant.</summary>
    internal PdfViewer? PdfView => viewer;

    /// <summary>Gets the data panel right of the PDF view, or <see langword="null"/> without a tenant.</summary>
    internal DetailsPanel? DataPanel => details;

    /// <summary>On a narrow window chooses between the invoice and the data; on a wide one both are shown anyway.</summary>
    /// <param name="data"><see langword="true"/> for the data, <see langword="false"/> for the invoice.</param>
    internal void ChooseDataView(bool data)
    {
        if (showDataButton is not null && showInvoiceButton is not null)
        {
            showDataButton.Checked = data;
            showInvoiceButton.Checked = !data;
        }
    }

    /// <summary>
    /// Takes this width (in logical pixels) instead of the real one to decide between side by side and one at a time. The real width of a small
    /// screen at 200 % never reaches the wide layout; the screenshots and tests of that layout set this.
    /// </summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal int? LogicalWidthOverride
    {
        get => logicalWidthOverride;
        set
        {
            logicalWidthOverride = value;
            PlaceInvoiceSplitter();
        }
    }

    /// <summary>Gets whether the PDF and the data are shown side by side (a wide window) and not one at a time.</summary>
    internal bool ShowsBothViews => viewSwitch is { Visible: false };

    /// <summary>Adds PDFs (the command line, „Senden an“) and starts checking them. If nothing is selected, the first new one is shown.</summary>
    /// <param name="paths">The paths of the files.</param>
    public void OpenFiles(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        if (documents is null)
        {
            return;
        }

        var before = documents.Entries.Count;
        documents.Add(paths.Select(MakeFullPath));
        if (list.SelectedItems.Count == 0 && documents.Entries.Count > before)
        {
            SelectEntry(before);
        }

        StartChecks();
    }

    /// <summary>Selects the line of a document in the list, which shows it in the PDF view; a position without a line selects nothing.</summary>
    /// <param name="entryIndex">The position of the document in the list.</param>
    /// <param name="invoiceIndex">The invoice of a PDF with several invoices, to select its line instead.</param>
    internal void SelectEntry(int entryIndex, int? invoiceIndex = null)
    {
        var item = list.Items.Cast<ListViewItem>().FirstOrDefault(item => item.Tag is DocumentRow row && row.EntryIndex == entryIndex && row.InvoiceIndex == invoiceIndex);
        list.SelectedItems.Clear();
        if (item is null)
        {
            return;
        }

        item.Selected = true;
        item.Focused = true;
        item.EnsureVisible();
    }

    /// <inheritdoc/>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.M) && canSwitchTenant)
        {
            SwitchTenantRequested?.Invoke(this, EventArgs.Empty);
            return true;
        }

        if (keyData == (Keys.Control | Keys.O) && documents is not null)
        {
            ChooseFiles();
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !disposed)
        {
            disposed = true;
            closing.Cancel();
            closing.Dispose();
            toolTip.Dispose();
            viewer?.Dispose();
        }

        base.Dispose(disposing);
    }

    private TableLayoutPanel BuildHeader(MainWindowState state)
    {
        var header = new TableLayoutPanel
        {
            Name = "header",
            AccessibleName = DesktopText.Get("Main_HeaderName"),
            AccessibleRole = AccessibleRole.Grouping,
            Dock = DockStyle.Fill,
            AutoSize = true,
            BackColor = Theme.Surface,
            ColumnCount = 3,
            RowCount = 1,
            Margin = Padding.Empty,
            Padding = new Padding(Spacing.Medium, Spacing.Small, Spacing.Medium, Spacing.Small),
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        // The logo box is 48 px high and at most 200 px wide; without a logo the box is not shown (ui-guidelines 2.1).
        // A file that passed the header check but cannot be decoded is reported like a rejected one.
        var subtitle = state.TenantSubtitle;
        var subtitleIsProblem = state.TenantSubtitleIsProblem;
        if (state.Tenant?.Logo is { } logo)
        {
            var box = new LogoBox(logo, DesktopText.Format("Tenant_LogoAccessible", state.Tenant.DisplayName))
            {
                Name = "headerLogo",
                BackColor = Theme.Surface,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 0, Spacing.Medium, 0),
            };
            if (box.IsDecoded)
            {
                header.Controls.Add(box, 0, 0);
            }
            else
            {
                box.Dispose();
                subtitle = DesktopText.Format(
                    "Tenant_HeaderLogoProblem", state.Tenant.Id, DesktopText.Get("Symbol_Problem"), DesktopText.Get("Tenant_LogoRejected"));
                subtitleIsProblem = true;
                toolTip.SetToolTip(header, DesktopText.Get("Logo_Invalid"));
            }
        }

        var names = new TableLayoutPanel
        {
            Name = "headerNames",
            AccessibleName = state.HeaderTitle,
            AccessibleRole = AccessibleRole.Grouping,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 2,
            Anchor = AnchorStyles.Left,
            Margin = Padding.Empty,
            MinimumSize = new Size(0, Spacing.HeaderLogoHeight),
        };
        names.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        names.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        names.Controls.Add(
            new Label
            {
                Name = "headerTitle",
                Text = state.HeaderTitle,
                AccessibleName = state.HeaderTitle,
                Font = Theme.HeaderTitle,
                ForeColor = Theme.Text,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = Padding.Empty,
            },
            0,
            0);
        if (subtitle.Length > 0)
        {
            names.Controls.Add(
                new Label
                {
                    Name = "headerSubtitle",
                    Text = subtitle,
                    AccessibleName = subtitle,
                    ForeColor = subtitleIsProblem ? Theme.Text : Theme.TextMuted,
                    AutoSize = true,
                    Anchor = AnchorStyles.Left,
                    Margin = Padding.Empty,
                },
                0,
                1);
        }

        header.Controls.Add(names, 1, 0);

        if (state.Tenant is not null)
        {
            var switchButton = new Button
            {
                Name = "switchTenant",
                Text = state.SwitchTenantText,
                AccessibleName = state.SwitchTenantText,
                Anchor = AnchorStyles.Right,
                Margin = new Padding(Spacing.Medium, 0, 0, 0),
            };
            Theme.StyleSecondary(switchButton);
            switchButton.Click += (_, _) => SwitchTenantRequested?.Invoke(this, EventArgs.Empty);
            toolTip.SetToolTip(switchButton, state.SwitchTenantToolTip);
            header.Controls.Add(switchButton, 2, 0);
        }

        return header;
    }

    private TableLayoutPanel BuildContent(MainWindowState state)
    {
        var content = new TableLayoutPanel
        {
            Name = "content",
            AccessibleName = DesktopText.Get("Main_ContentName"),
            AccessibleRole = AccessibleRole.Grouping,
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 1,
            Margin = Padding.Empty,
            Padding = Theme.All(Spacing.Large),
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        // Left the list with its toolbar, right the invoice. Without documents only the empty state is shown, over the whole width.
        var documentsArea = new TableLayoutPanel
        {
            Name = "documentArea",
            AccessibleName = DesktopText.Get("Documents_ListName"),
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        documentsArea.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        documentsArea.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        documentsArea.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        // List and empty state share one panel instead of one table cell; only one of them is visible.
        toolbar = BuildToolbar();
        list = BuildList();
        var stage = new Panel { Name = "documentStage", AccessibleName = DesktopText.Get("Documents_ListName"), Dock = DockStyle.Fill, Margin = Padding.Empty };
        emptyState = BuildEmptyHolder(state);
        stage.Controls.Add(list);
        stage.Controls.Add(emptyState);
        documentsArea.Controls.Add(toolbar, 0, 0);
        documentsArea.Controls.Add(stage, 0, 1);

        split = new SplitContainer
        {
            Name = "contentSplit",
            AccessibleName = DesktopText.Get("Main_ContentName"),
            Dock = DockStyle.Fill,
            FixedPanel = FixedPanel.Panel1,
            Panel2Collapsed = true,
            Margin = Padding.Empty,
        };
        split.Panel1.AccessibleName = DesktopText.Get("Documents_ListName");
        split.Panel2.AccessibleName = DesktopText.Get("Pdf_ViewName");
        split.Panel1.Controls.Add(documentsArea);
        if (renderer is not null)
        {
            viewer = new PdfViewer(renderer) { Dock = DockStyle.Fill };
            details = new DetailsPanel { Dock = DockStyle.Fill };
            details.RevealInPdf = RevealInPdf;
            viewer.FieldSelected += (_, field) => details.SelectFromPdf(field);
            split.Panel2.Padding = new Padding(Spacing.Medium, 0, 0, 0);
            split.Panel2.Controls.Add(BuildInvoiceArea(viewer, details));
        }

        content.Controls.Add(split, 0, 0);
        return content;
    }

    // Right of the list: the PDF and the data side by side. On a narrow window one of them fills the area and a switch above chooses which
    // (plan 3.2: below 1600 px the invoice becomes a tab next to „Daten“). The controls stay where they are; the split only collapses a panel.
    private TableLayoutPanel BuildInvoiceArea(PdfViewer pdf, DetailsPanel data)
    {
        var area = new TableLayoutPanel
        {
            Name = "invoiceArea",
            AccessibleName = DesktopText.Get("Pdf_ViewName"),
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        area.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        area.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        area.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var bar = new FlowLayoutPanel
        {
            Name = "viewSwitch",
            AccessibleName = DesktopText.Get("Details_TabSwitchName"),
            AccessibleRole = AccessibleRole.ToolBar,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, Spacing.Small),
            Visible = false,
        };
        showInvoiceButton = SwitchButton("showInvoice", "Details_TabSwitchInvoice");
        showDataButton = SwitchButton("showData", "Details_TabSwitchData");
        showInvoiceButton.Checked = true;
        showInvoiceButton.CheckedChanged += (_, _) => ChooseView(data: showDataButton.Checked);
        showDataButton.CheckedChanged += (_, _) => ChooseView(data: showDataButton.Checked);
        bar.Controls.Add(showInvoiceButton);
        bar.Controls.Add(showDataButton);
        viewSwitch = bar;

        invoiceSplit = new SplitContainer
        {
            Name = "invoiceSplit",
            AccessibleName = DesktopText.Get("Pdf_ViewName"),
            Dock = DockStyle.Fill,
            FixedPanel = FixedPanel.Panel2,
            Margin = Padding.Empty,
        };
        invoiceSplit.Panel1.AccessibleName = DesktopText.Get("Pdf_ViewName");
        invoiceSplit.Panel2.AccessibleName = DesktopText.Get("Details_PanelName");
        invoiceSplit.Panel2.Padding = new Padding(Spacing.Medium, 0, 0, 0);
        invoiceSplit.Panel1.Controls.Add(pdf);
        invoiceSplit.Panel2.Controls.Add(data);
        invoiceSplit.SizeChanged += (_, _) => PlaceInvoiceSplitter();
        invoiceSplit.HandleCreated += (_, _) => PlaceInvoiceSplitter();
        area.Controls.Add(bar, 0, 0);
        area.Controls.Add(invoiceSplit, 0, 1);
        return area;
    }

    private static RadioButton SwitchButton(string name, string textKey)
    {
        var button = new RadioButton
        {
            Name = name,
            Text = DesktopText.Get(textKey),
            AccessibleName = DesktopText.Get(textKey),
            Appearance = Appearance.Button,
            AutoSize = true,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Window,
            ForeColor = Theme.Text,
            TextAlign = ContentAlignment.MiddleCenter,
            Margin = new Padding(0, 0, Spacing.Small, 0),
            Padding = new Padding(Spacing.Medium, Spacing.Small, Spacing.Medium, Spacing.Small),
        };

        // The chosen view has a filled background and bold text, so that it is not told by colour alone.
        button.FlatAppearance.BorderColor = Theme.Border;
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.CheckedBackColor = Theme.Surface;
        button.CheckedChanged += (_, _) => button.Font = button.Checked ? Theme.BodyStrong : Theme.Body;
        return button;
    }

    private void ChooseView(bool data)
    {
        if (dataShown != data)
        {
            dataShown = data;
            PlaceInvoiceSplitter();
        }
    }

    // Wide enough for both: PDF and data side by side. Otherwise one of them, chosen with the switch.
    private void PlaceInvoiceSplitter()
    {
        if (invoiceSplit is null || viewSwitch is null || !invoiceSplit.IsHandleCreated)
        {
            return;
        }

        var splitter = LogicalToDeviceUnits(Spacing.Half);
        var dataMinimum = LogicalToDeviceUnits(DataMinimumWidth);
        var pdfMinimum = LogicalToDeviceUnits(PdfMinimumWidth);
        var wide = (logicalWidthOverride is { } logical ? LogicalToDeviceUnits(logical) : ClientSize.Width) >= LogicalToDeviceUnits(WideWindowWidth) && invoiceSplit.Width >= dataMinimum + pdfMinimum + splitter;
        viewSwitch.Visible = !wide;
        if (wide)
        {
            invoiceSplit.Panel1Collapsed = false;
            invoiceSplit.Panel2Collapsed = false;
            invoiceSplit.Panel1MinSize = pdfMinimum;
            invoiceSplit.Panel2MinSize = dataMinimum;
            invoiceSplit.SplitterWidth = splitter;
            invoiceSplit.SplitterDistance = Math.Max(pdfMinimum, invoiceSplit.Width - LogicalToDeviceUnits(DataWidth) - splitter);
        }
        else
        {
            invoiceSplit.Panel1MinSize = 0;
            invoiceSplit.Panel2MinSize = 0;
            invoiceSplit.Panel1Collapsed = dataShown;
            invoiceSplit.Panel2Collapsed = !dataShown;
        }
    }

    // Asks the PDF view for the place of a value; the first path that has a mark wins. On a narrow window the invoice is switched to
    // first, so that the jump is seen.
    private bool RevealInPdf(IReadOnlyList<string> paths, bool activated)
    {
        if (viewer is null)
        {
            return false;
        }

        foreach (var path in paths)
        {
            if (viewer.Reveal(path))
            {
                if (activated && viewSwitch is { Visible: true } && showInvoiceButton is not null)
                {
                    showInvoiceButton.Checked = true;
                }

                return true;
            }
        }

        return false;
    }

    // The list keeps its width when the window grows; the invoice gets the rest. Widths in logical pixels, scaled with the DPI.
    private void PlaceSplitter()
    {
        // SplitContainer throws if the minimum sizes do not fit its width; on a screen smaller than the window they are left out.
        var splitter = LogicalToDeviceUnits(Spacing.Half);
        var listMinimum = LogicalToDeviceUnits(ListMinimumWidth);
        var viewerMinimum = LogicalToDeviceUnits(ViewerMinimumWidth);
        split.SplitterWidth = splitter;
        if (split.Width < listMinimum + viewerMinimum + splitter)
        {
            return;
        }

        split.Panel1MinSize = listMinimum;
        split.Panel2MinSize = viewerMinimum;
        split.SplitterDistance = Math.Min(LogicalToDeviceUnits(ListWidth), split.Width - viewerMinimum - splitter);
    }

    private const int DataWidth = 80 * Spacing.Unit;
    private const int DataMinimumWidth = 48 * Spacing.Unit;
    private const int PdfMinimumWidth = 40 * Spacing.Unit;
    private const int WideWindowWidth = 1600;
    private const int ListWidth = 60 * Spacing.Unit;
    private const int ListMinimumWidth = 40 * Spacing.Unit;
    private const int ViewerMinimumWidth = 50 * Spacing.Unit;

    private FlowLayoutPanel BuildToolbar()
    {
        var bar = new FlowLayoutPanel
        {
            Name = "documentToolbar",
            AccessibleName = DesktopText.Get("Documents_ToolbarName"),
            AccessibleRole = AccessibleRole.ToolBar,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, Spacing.Small),
            Visible = false,
        };
        var open = new Button
        {
            Name = "openFiles",
            Text = DesktopText.Get("Documents_Open"),
            AccessibleName = DesktopText.Get("Documents_Open"),
            Margin = new Padding(0, 0, Spacing.Small, 0),
        };
        Theme.StyleSecondary(open);
        open.Click += (_, _) => ChooseFiles();
        toolTip.SetToolTip(open, DesktopText.Get("Documents_OpenToolTip"));
        removeButton = new Button
        {
            Name = "removeDocuments",
            Text = DesktopText.Get("Documents_Remove"),
            AccessibleName = DesktopText.Get("Documents_Remove"),
            Enabled = false,
            Margin = Padding.Empty,
        };
        Theme.StyleSecondary(removeButton);
        removeButton.Click += (_, _) => RemoveSelected();
        toolTip.SetToolTip(removeButton, DesktopText.Get("Documents_RemoveToolTip"));
        bar.Controls.Add(open);
        bar.Controls.Add(removeButton);
        return bar;
    }

    private ListView BuildList()
    {
        var view = new ListView
        {
            Name = "documentList",
            AccessibleName = DesktopText.Get("Documents_ListName"),
            AccessibleRole = AccessibleRole.List,
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = true,
            HideSelection = false,
            HeaderStyle = ColumnHeaderStyle.Nonclickable,
            ShowItemToolTips = true,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Theme.Window,
            ForeColor = Theme.Text,
            Margin = Padding.Empty,
            Visible = false,
        };
        view.Columns.Add(new ColumnHeader { Name = "colSymbol", Text = string.Empty });
        view.Columns.Add(new ColumnHeader { Name = "colStatus", Text = DesktopText.Get("Documents_ColumnStatus") });
        view.Columns.Add(new ColumnHeader { Name = "colDocument", Text = DesktopText.Get("Documents_ColumnDocument") });
        view.Columns.Add(new ColumnHeader { Name = "colFindings", Text = DesktopText.Get("Documents_ColumnFindings") });
        view.SizeChanged += (_, _) => FitColumns();
        view.HandleCreated += (_, _) => FitColumns();
        view.SelectedIndexChanged += (_, _) =>
        {
            removeButton.Enabled = view.SelectedItems.Count > 0;
            if (!rebuilding)
            {
                ShowSelectedSoon();
            }
        };
        view.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Delete && view.SelectedItems.Count > 0)
            {
                e.Handled = true;
                RemoveSelected();
            }
        };
        return view;
    }

    // Status and findings have a fixed width; the document name takes the rest and is cut with „…“ by the list.
    private void FitColumns()
    {
        // The symbol has a column of its own, so that the words of all statuses start at the same edge whatever the symbol is.
        var symbol = LogicalToDeviceUnits(4 * Spacing.Unit);
        var status = LogicalToDeviceUnits(14 * Spacing.Unit);
        var findings = LogicalToDeviceUnits(24 * Spacing.Unit);
        list.Columns[0].Width = symbol;
        list.Columns[1].Width = status;
        list.Columns[3].Width = findings;
        list.Columns[2].Width = Math.Max(LogicalToDeviceUnits(10 * Spacing.Unit), list.ClientSize.Width - symbol - status - findings);
    }

    // The empty state sits in the middle of the area, like in the first version of the window.
    private TableLayoutPanel BuildEmptyHolder(MainWindowState state)
    {
        var holder = new TableLayoutPanel
        {
            Name = "emptyHolder",
            AccessibleName = state.EmptyHeading,
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 3,
            Margin = Padding.Empty,
        };
        holder.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        holder.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        holder.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        holder.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
        holder.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        holder.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
        holder.Controls.Add(BuildEmptyState(state), 1, 1);
        return holder;
    }

    private FlowLayoutPanel BuildEmptyState(MainWindowState state)
    {
        var empty = new FlowLayoutPanel
        {
            Name = "emptyState",
            AccessibleName = state.EmptyHeading,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            Margin = Padding.Empty,
        };
        empty.Controls.Add(new Label
        {
            Name = "emptyHeading",
            Text = state.EmptyHeading,
            AccessibleName = state.EmptyHeading,
            Font = Theme.Heading,
            ForeColor = Theme.Text,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, Spacing.Small),
        });
        empty.Controls.Add(new Label
        {
            Name = "emptyText",
            Text = state.EmptyText,
            AccessibleName = state.EmptyText,
            ForeColor = Theme.TextMuted,
            AutoSize = true,
            MaximumSize = new Size(70 * Spacing.Unit, 0),
            Margin = new Padding(0, 0, 0, Spacing.Medium),
        });
        if (documents is not null)
        {
            // The one clear next action of the empty list, and the one accent of this view.
            var open = new Button
            {
                Name = "emptyOpenFiles",
                Text = DesktopText.Get("Documents_Open"),
                AccessibleName = DesktopText.Get("Documents_Open"),
                Margin = Padding.Empty,
            };
            Theme.StylePrimary(open);
            open.Click += (_, _) => ChooseFiles();
            toolTip.SetToolTip(open, DesktopText.Get("Documents_OpenToolTip"));
            empty.Controls.Add(open);
        }

        return empty;
    }

    // Shows the list with its status, or the empty state, and puts the summary or the progress into the status bar.
    private void ShowList()
    {
        if (rebuilding)
        {
            return;
        }

        rebuilding = true;
        try
        {
            var state = documents?.State ?? new DocumentListState();
            var hasDocuments = state.DocumentCount > 0;
            toolbar.Visible = hasDocuments;
            list.Visible = hasDocuments;
            emptyState.Visible = !hasDocuments;
            split.Panel2Collapsed = !hasDocuments || viewer is null;

            var selected = list.SelectedIndices.Cast<int>().ToHashSet();
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var (row, index) in state.Rows.Select((row, index) => (row, index)))
            {
                var name = row.IsInvoice ? "      " + row.Name : row.Name;
                var item = new ListViewItem(row.Symbol) { UseItemStyleForSubItems = false, ToolTipText = row.ToolTip, Selected = selected.Contains(index) };
                item.SubItems[0].ForeColor = Theme.StatusColor(row.Status);
                item.SubItems.Add(new ListViewItem.ListViewSubItem(item, row.StatusWord) { ForeColor = Theme.StatusColor(row.Status) });
                item.SubItems.Add(new ListViewItem.ListViewSubItem(item, name) { ForeColor = row.IsInvoice ? Theme.TextMuted : Theme.Text });
                item.SubItems.Add(new ListViewItem.ListViewSubItem(item, row.Findings) { ForeColor = Theme.TextMuted });
                item.Tag = row;
                list.Items.Add(item);
            }

            list.EndUpdate();
            ShowStatus(state);
            removeButton.Enabled = list.SelectedItems.Count > 0;
        }
        finally
        {
            rebuilding = false;
        }

        ShowSelected();
    }

    // A click from one line to another first unselects the old line, then selects the new one, each with its own event. The view follows
    // once both are through, so that it does not close the document in between and open it again.
    private void ShowSelectedSoon()
    {
        if (!IsHandleCreated)
        {
            ShowSelected();
            return;
        }

        if (!showPending)
        {
            showPending = true;
            BeginInvoke(() =>
            {
                showPending = false;
                ShowSelected();
            });
        }
    }

    // The view shows the document of the focused (or first) selected line; an invoice line goes to its invoice number on its page.
    // A check that finished meanwhile only brings its marks, the page stays.
    private async void ShowSelected()
    {
        if (viewer is null || documents is null)
        {
            return;
        }

        var item = list.FocusedItem is { Selected: true } focused ? focused : list.SelectedItems.Cast<ListViewItem>().FirstOrDefault();
        if (item?.Tag is not DocumentRow row || row.EntryIndex >= documents.Entries.Count)
        {
            shownSelection = null;
            details?.Presenter.Clear();
            if (viewer.DocumentPath is not null)
            {
                viewer.ShowNothing();
            }

            return;
        }

        var entry = documents.Entries[row.EntryIndex];
        details?.Presenter.Show(entry.Status, entry.Check, row.InvoiceIndex);
        var selection = (entry.Path, row.InvoiceIndex);
        if (selection == shownSelection)
        {
            viewer.UpdateCheck(entry.Check);
            return;
        }

        shownSelection = selection;
        if (viewer.DocumentPath != entry.Path)
        {
            await viewer.ShowDocumentAsync(entry.Path, entry.Check);
            if (shownSelection != selection)
            {
                return;
            }
        }
        else
        {
            viewer.UpdateCheck(entry.Check);
        }

        if (row.InvoiceIndex is { } invoice)
        {
            viewer.Reveal(FieldLabels.InvoiceNumberPath(invoice));
        }
    }

    // Order of what the status bar says: the progress of a run, a note about skipped files, the summary, else the configuration.
    private void ShowStatus(DocumentListState state)
    {
        progress.Visible = state.IsChecking;
        cancelChecking.Visible = state.IsChecking;
        if (state.IsChecking)
        {
            progress.Maximum = state.ProgressMax;
            progress.Value = Math.Min(state.ProgressValue, state.ProgressMax);
        }

        var (text, problem, tip) = state switch
        {
            { IsChecking: true } => (state.ProgressText, false, state.ProgressText),
            { Notice.Length: > 0 } => (state.Notice + "   " + state.Summary, true, state.Notice),
            { Summary.Length: > 0 } => (state.Summary, false, state.Summary),
            _ => (windowState.StatusText, windowState.StatusIsProblem, windowState.StatusToolTip),
        };
        statusSymbol.Visible = problem;
        statusText.Text = text.TrimEnd();
        statusText.AccessibleName = text.TrimEnd();
        statusText.ForeColor = problem ? Theme.Text : Theme.TextMuted;
        toolTip.SetToolTip(statusText, tip);
    }

    private void ChooseFiles()
    {
        using var dialog = new OpenFileDialog
        {
            Title = DesktopText.Get("Documents_OpenDialogTitle"),
            Filter = DesktopText.Get("Documents_OpenFilter"),
            Multiselect = true,
            CheckFileExists = true,
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            OpenFiles(dialog.FileNames);
        }
    }

    private void RemoveSelected()
    {
        if (documents is null)
        {
            return;
        }

        var indexes = list.SelectedItems.Cast<ListViewItem>().Select(item => ((DocumentRow)item.Tag!).EntryIndex).Distinct().OrderDescending().ToList();
        if (indexes.Count == 0 || !ConfirmDialog.Ask(this, DocumentRemovePresenter.Confirmation(indexes.Count)))
        {
            return;
        }

        foreach (var index in indexes)
        {
            documents.Remove(index);
        }
    }

    // The checks run in the background one after the other; the window stays usable and shows progress with „Abbrechen“.
    private async void StartChecks()
    {
        if (documents is null)
        {
            return;
        }

        try
        {
            await documents.CheckPendingAsync(closing.Token);
        }
        catch (OperationCanceledException)
        {
            // The window was closed during the run.
        }
    }

    private static string MakeFullPath(string path)
    {
        try
        {
            return Path.GetFullPath(path);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return path;
        }
    }

    // Files can be dropped onto the window and onto everything in it, not only onto the background.
    private void EnableDrop(Control control)
    {
        control.AllowDrop = true;
        control.DragEnter += (_, e) => e.Effect = e.Data?.GetDataPresent(DataFormats.FileDrop) == true ? DragDropEffects.Copy : DragDropEffects.None;
        control.DragDrop += (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] files)
            {
                OpenFiles(files);
            }
        };
        foreach (Control child in control.Controls)
        {
            EnableDrop(child);
        }
    }

    private TableLayoutPanel BuildStatusBar(MainWindowState state)
    {
        var bar = new TableLayoutPanel
        {
            Name = "statusBar",
            AccessibleName = DesktopText.Get("Main_StatusBarName"),
            AccessibleRole = AccessibleRole.StatusBar,
            Dock = DockStyle.Fill,
            AutoSize = true,
            BackColor = Theme.Surface,
            ColumnCount = 5,
            RowCount = 1,
            Margin = Padding.Empty,
            Padding = new Padding(Spacing.Medium, Spacing.Half, Spacing.Medium, Spacing.Half),
        };
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        // A problem is marked with a symbol and its words, never by colour alone.
        var symbolName = DesktopText.Get("Main_StatusProblemSymbolName");
        statusSymbol = new Label
        {
            Name = "statusSymbol",
            Text = DesktopText.Get("Symbol_Problem"),
            AccessibleName = symbolName,
            ForeColor = Theme.StatusMissing,
            AutoSize = true,
            Visible = state.StatusIsProblem,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 0, Spacing.Half, 0),
        };
        bar.Controls.Add(statusSymbol, 0, 0);

        // Always one line: a long path is cut with „…“, the tooltip shows the whole text.
        statusText = new SingleLineLabel
        {
            Name = "statusText",
            Text = state.StatusText,
            AccessibleName = state.StatusText,
            ForeColor = state.StatusIsProblem ? Theme.Text : Theme.TextMuted,
            BackColor = Theme.Surface,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
        };
        toolTip.SetToolTip(statusText, state.StatusToolTip);
        bar.Controls.Add(statusText, 1, 0);

        // Progress and „Abbrechen“ appear only while documents are being checked.
        progress = new ProgressBar
        {
            Name = "checkProgress",
            AccessibleName = DesktopText.Get("Documents_StatusBarProgressName"),
            Style = ProgressBarStyle.Continuous,
            Width = 20 * Spacing.Unit,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(Spacing.Medium, 0, 0, 0),
            Visible = false,
        };
        bar.Controls.Add(progress, 2, 0);
        cancelChecking = new Button
        {
            Name = "cancelChecking",
            Text = DesktopText.Get("Documents_CancelChecking"),
            AccessibleName = DesktopText.Get("Documents_CancelChecking"),
            Anchor = AnchorStyles.Right,
            Margin = new Padding(Spacing.Small, 0, 0, 0),
            Visible = false,
        };
        Theme.StyleSecondary(cancelChecking);
        cancelChecking.Click += (_, _) => documents?.CancelChecking();
        bar.Controls.Add(cancelChecking, 3, 0);
        bar.Controls.Add(
            new Label
            {
                Name = "versionText",
                Text = state.VersionText,
                AccessibleName = state.VersionText,
                ForeColor = Theme.TextMuted,
                AutoSize = true,
                Anchor = AnchorStyles.Right,
                Margin = new Padding(Spacing.Medium, 0, 0, 0),
            },
            4,
            0);
        return bar;
    }

    private static Panel Separator(string name) => new()
    {
        Name = name,
        AccessibleName = DesktopText.Get("Main_SeparatorName"),
        AccessibleRole = AccessibleRole.Separator,
        Dock = DockStyle.Fill,
        BackColor = Theme.Border,
        Margin = Padding.Empty,
    };
}
