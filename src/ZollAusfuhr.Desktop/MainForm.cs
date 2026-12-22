using System.ComponentModel;
using ZollAusfuhr.Desktop.Details;
using ZollAusfuhr.Desktop.PdfView;
using ZollAusfuhr.Desktop.Presentation.Corrections;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.Export;
using ZollAusfuhr.Desktop.Presentation.History;
using ZollAusfuhr.Desktop.Presentation.OpenExports;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.SettingsDialog;
using ZollAusfuhr.Desktop.Presentation.Shell;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop;

/// <summary>
/// The main window. It shows the header with the tenant (logo, name, code, „Mandant wechseln …“), a narrow list of the loaded documents
/// with their status (or the empty state), beside it the selected invoice as PDF with the places of the values marked and right of the PDF
/// the data read and the findings (<see cref="DetailsPanel"/>), all three side by side, and the status bar with the summary and the progress
/// of the checks. The list can be folded away to give the invoice more room. The manual entries follow in the next steps
/// (<c>docs/ui-guidelines.md</c> 3). It only lays out <see cref="MainWindowState"/> and <see cref="DocumentListState"/>.
/// </summary>
internal sealed class MainForm : Form
{
    private readonly ToolTip toolTip = new();
    private readonly bool canSwitchTenant;
    private readonly MainWindowState windowState;
    private readonly DocumentList? documents;
    private readonly CancellationTokenSource closing = new();
    private readonly IPdfRenderer? renderer;
    private readonly ICorrectionPreviewer? previewer;
    private readonly IDocumentExporter? exporter;
    private readonly IOpenExports? openExports;
    private readonly IExportHistory? history;
    private readonly Func<SettingsPresenter>? settings;
    private readonly IPresentationDates? dates;
    private readonly System.Windows.Forms.Timer proposalTimer = new() { Interval = 60_000 };
    private ToolStripButton? exportButton;
    private ToolStripMenuItem? exportMenu;
    private ToolStripMenuItem? batchMenu;
    private Control? openExportsBanner;
    private Label? openExportsText;
    private int openExportsRefresh;
    private DateTimePicker? dateBox;
    private ToolStripButton? dateReset;
    private ToolStripLabel? dateInfo;
    private PresentationProposal? proposal;
    private DateOnly? chosenDate;
    private bool dateBlocks;
    private bool settingDate;
    private SplitContainer split = null!;
    private PdfViewer? viewer;
    private DetailsPanel? details;
    private SplitContainer? invoiceSplit;
    private double? pdfShare;
    private bool placingInvoiceSplitter;
    private bool userMovesInvoiceSplitter;
    private bool listFolded;
    private GroupBox documentsArea = null!;
    private ToolStripButton? removeButton;
    private ToolStripMenuItem? removeMenu;
    private ToolStripButton? entriesButton;
    private ToolStripMenuItem? entriesMenu;
    private ToolStripButton? previewButton;
    private ToolStripButton? recheckButton;
    private ToolStripMenuItem? recheckMenu;
    private ToolStripMenuItem? previewMenu;
    private ToolStripButton? listButton;
    private ToolStripMenuItem? listMenu;
    private ListView list = null!;
    private Control emptyState = null!;
    private Label statusSymbol = null!;
    private SingleLineLabel statusText = null!;
    private ProgressBar progress = null!;
    private Button cancelChecking = null!;
    private bool rebuilding;
    private bool showPending;
    private RowKey? shownKey;
    private bool quietInvoiceChange;
    private bool detached;
    private bool disposed;

    /// <summary>Gets the minimum window size of the guidelines in logical pixels. Windows lowers it on a screen that is smaller.</summary>
    public static Size MinimumLogicalSize { get; } = new(1280, 720);

    /// <param name="state">What the window shows besides the list.</param>
    /// <param name="documents">The list of loaded documents, or <see langword="null"/> without a tenant (nothing can be loaded then).</param>
    /// <param name="renderer">Draws the PDF pages; the renderer of Windows if <see langword="null"/> (ADR 0008).</param>
    /// <param name="previewer">Makes the corrected invoice for „Korrekturvorschau“; without it the command is not offered.</param>
    /// <param name="exporter">Reviews and releases the export for „Exportieren“; without it the command is not offered.</param>
    /// <param name="dates">Proposes and checks the presentation date shown in the toolbar; without it the date is not shown and the export follows the proposal.</param>
    /// <param name="openExports">Lists and clears the open exports for „Offene Exporte klären“ and the banner; without it neither is offered.</param>
    /// <param name="history">Reads the export log for „Verlauf“; without it the command is not offered.</param>
    /// <param name="settings">Opens the settings of the tenant for „Einstellungen“; without it the command is not offered.</param>
    public MainForm(MainWindowState state, DocumentList? documents = null, IPdfRenderer? renderer = null, ICorrectionPreviewer? previewer = null,
        IDocumentExporter? exporter = null, IPresentationDates? dates = null, IOpenExports? openExports = null, IExportHistory? history = null,
        Func<SettingsPresenter>? settings = null)
    {
        ArgumentNullException.ThrowIfNull(state);

        windowState = state;
        this.documents = documents;
        this.renderer = documents is null ? null : renderer ?? new WindowsPdfRenderer();
        this.previewer = documents is null ? null : previewer;
        this.exporter = documents is null || state.Tenant is null ? null : exporter;
        this.dates = documents is null || state.Tenant is null ? null : dates;
        this.openExports = documents is null || state.Tenant is null ? null : openExports;
        this.history = documents is null || state.Tenant is null ? null : history;
        this.settings = documents is null || state.Tenant is null ? null : settings;
        canSwitchTenant = state.Tenant is not null;
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = state.WindowTitle;
        AccessibleName = state.WindowTitle;
        Font = Theme.Body;
        BackColor = Theme.Surface;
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
            RowCount = 7,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 1f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 1f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // Like a normal Windows program: menu, toolbar (with the tenant on its right), the work area, the status bar.
        var menu = BuildMenu();
        MainMenuStrip = menu;
        root.Controls.Add(menu, 0, 0);
        root.Controls.Add(BuildHeader(state), 0, 1);
        root.Controls.Add(Separator("headerLine"), 0, 2);
        root.Controls.Add(BuildOpenExportsBanner(), 0, 3);
        root.Controls.Add(BuildContent(state), 0, 4);
        root.Controls.Add(Separator("statusLine"), 0, 5);
        root.Controls.Add(BuildStatusBar(state), 0, 6);
        Controls.Add(root);
        if (documents is not null)
        {
            documents.Changed += OnListChanged;
            EnableDrop(this);
            Shown += (_, _) => ShowList();
            if (this.openExports is not null)
            {
                Shown += async (_, _) => await RefreshOpenExportsAsync().ConfigureAwait(true);
            }
            if (this.dates is not null)
            {
                Shown += async (_, _) => await RefreshProposalAsync().ConfigureAwait(true);
                proposalTimer.Tick += async (_, _) => await RefreshProposalAsync().ConfigureAwait(true);
                proposalTimer.Start();
            }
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
        SizeChanged += (_, _) =>
        {
            PlaceInvoiceSplitter();
            UpdateBannerWidth();
        };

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

    /// <summary>Gets whether the document list is hidden („Ansicht“ › „Dokumentliste“ or the toolbar).</summary>
    internal bool ListFolded => listFolded;

    /// <summary>Hides the document list, so that invoice and data get the whole width, or shows it again.</summary>
    /// <param name="folded"><see langword="true"/> to hide it.</param>
    internal void FoldList(bool folded)
    {
        listButton?.Checked = !folded;
        listMenu?.Checked = !folded;
        if (listFolded == folded)
        {
            return;
        }

        listFolded = folded;
        split.Panel1Collapsed = folded;
        PlaceSplitter();
        PlaceInvoiceSplitter();
        if (!folded && list.Visible)
        {
            list.Focus();
        }
    }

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

        // A shown file that is checked again was replaced: the view opens it again with the next change of the list.
        foreach (var entry in documents.Entries.Where(entry => entry.Status == DocumentStatus.Queued))
        {
            ReloadViewerOf(entry.Path);
        }

        StartChecks();
    }

    // The PDF view reads the file when it opens it; a file replaced under the same path is shown again from the start.
    private void ReloadViewerOf(string path)
    {
        if (viewer is { DocumentPath: { } shown } && string.Equals(shown, path, StringComparison.OrdinalIgnoreCase))
        {
            shownKey = null;
            viewer.ShowNothing();
        }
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

        if (keyData == Keys.F2 && documents is not null)
        {
            EditEntries();
            return true;
        }

        if (keyData == Keys.F5 && documents is not null)
        {
            RecheckSelected();
            return true;
        }

        if (keyData == (Keys.Control | Keys.K) && previewer is not null)
        {
            ShowPreview();
            return true;
        }

        if (keyData == (Keys.Control | Keys.E) && exporter is not null)
        {
            ExportSelected();
            return true;
        }

        if (keyData == (Keys.Control | Keys.Shift | Keys.A) && exporter is not null)
        {
            ExportAllReady();
            return true;
        }

        if (keyData == (Keys.Control | Keys.Shift | Keys.E) && openExports is not null)
        {
            ShowOpenExports();
            return true;
        }

        if (keyData == (Keys.Control | Keys.H) && history is not null)
        {
            ShowHistory(string.Empty);
            return true;
        }

        if (keyData == (Keys.Control | Keys.Oemcomma) && settings is not null)
        {
            ShowSettings();
            return true;
        }

        if (keyData == (Keys.Control | Keys.O) && documents is not null)
        {
            ChooseFiles();
            return true;
        }

        // The zoom keys work wherever the focus is (the menu shows them for the whole window), not only inside the PDF view.
        Action<Presentation.PdfView.PdfViewPresenter>? zoom = keyData switch
        {
            Keys.Control | Keys.Add or Keys.Control | Keys.Oemplus => presenter => presenter.ZoomIn(),
            Keys.Control | Keys.Subtract or Keys.Control | Keys.OemMinus => presenter => presenter.ZoomOut(),
            Keys.Control | Keys.D0 or Keys.Control | Keys.NumPad0 => presenter => presenter.FitWidth(),
            _ => null,
        };
        if (zoom is not null && viewer is { } pdf && pdf.Presenter.State.HasDocument)
        {
            zoom(pdf.Presenter);
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    /// <inheritdoc/>
    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        // A check that is still running reports to the list after the window is gone (a tenant switch opens the next window meanwhile);
        // it must not reach this one any more.
        Detach();
        base.OnFormClosed(e);
    }

    // Stops listening to the list and cancels what is running for this window. Safe to call twice (closing and disposing).
    private void Detach()
    {
        if (detached)
        {
            return;
        }

        detached = true;
        if (documents is not null)
        {
            documents.Changed -= OnListChanged;
        }

        proposalTimer.Stop();
        closing.Cancel();
    }

    private void OnListChanged(object? sender, EventArgs e) => ShowList();

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !disposed)
        {
            disposed = true;
            Detach();
            closing.Dispose();
            proposalTimer.Dispose();
            toolTip.Dispose();
            viewer?.Dispose();
        }

        base.Dispose(disposing);
    }

    // The menu offers every command of the window with its shortcut; the shortcuts themselves are handled in ProcessCmdKey and by the controls,
    // the menu only shows them, so that a key never runs a command twice.
    private MenuStrip BuildMenu()
    {
        var menu = new MenuStrip
        {
            Name = "mainMenu",
            AccessibleName = DesktopText.Get("Main_MenuName"),
            RenderMode = ToolStripRenderMode.System,
            BackColor = Theme.Surface,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
        };
        var file = new ToolStripMenuItem(DesktopText.Get("Menu_File")) { Name = "menuFile" };
        if (documents is not null)
        {
            file.DropDownItems.Add(MenuItem("menuOpen", "Menu_Open", "Menu_OpenKeys", ChooseFiles));
            removeMenu = MenuItem("menuRemove", "Menu_Remove", "Menu_RemoveKeys", RemoveSelected);
            removeMenu.Enabled = false;
            file.DropDownItems.Add(removeMenu);
            entriesMenu = MenuItem("menuEntries", "Menu_Entries", "Menu_EntriesKeys", EditEntries);
            entriesMenu.Enabled = false;
            file.DropDownItems.Add(entriesMenu);
            recheckMenu = MenuItem("menuRecheck", "Menu_Recheck", "Menu_RecheckKeys", RecheckSelected);
            recheckMenu.Enabled = false;
            file.DropDownItems.Add(recheckMenu);
            if (previewer is not null)
            {
                previewMenu = MenuItem("menuPreview", "Menu_Preview", "Menu_PreviewKeys", ShowPreview);
                previewMenu.Enabled = false;
                file.DropDownItems.Add(previewMenu);
            }

            if (exporter is not null)
            {
                exportMenu = MenuItem("menuExport", "Menu_Export", "Menu_ExportKeys", ExportSelected);
                exportMenu.Enabled = false;
                file.DropDownItems.Add(exportMenu);
                batchMenu = MenuItem("menuBatchExport", "Menu_Batch", "Menu_BatchKeys", ExportAllReady);
                batchMenu.Enabled = false;
                file.DropDownItems.Add(batchMenu);
            }

            if (openExports is not null)
            {
                file.DropDownItems.Add(MenuItem("menuOpenExports", "Menu_OpenExports", "Menu_OpenExportsKeys", ShowOpenExports));
            }

            if (history is not null)
            {
                file.DropDownItems.Add(MenuItem("menuHistory", "Menu_History", "Menu_HistoryKeys", () => ShowHistory(string.Empty)));
            }

            if (settings is not null)
            {
                file.DropDownItems.Add(MenuItem("menuSettings", "Menu_Settings", "Menu_SettingsKeys", ShowSettings));
            }

            file.DropDownItems.Add(new ToolStripSeparator());
        }

        if (canSwitchTenant)
        {
            file.DropDownItems.Add(MenuItem("menuSwitchTenant", "Menu_SwitchTenant", "Menu_SwitchTenantKeys", () => SwitchTenantRequested?.Invoke(this, EventArgs.Empty)));
            file.DropDownItems.Add(new ToolStripSeparator());
        }

        file.DropDownItems.Add(MenuItem("menuExit", "Menu_Exit", "Menu_ExitKeys", Close));
        menu.Items.Add(file);
        if (documents is not null && renderer is not null)
        {
            var view = new ToolStripMenuItem(DesktopText.Get("Menu_View")) { Name = "menuView" };
            listMenu = MenuItem("menuList", "Menu_List", string.Empty, () => FoldList(!listFolded));
            listMenu.Checked = true;
            listMenu.Enabled = false;
            view.DropDownItems.Add(listMenu);
            view.DropDownItems.Add(new ToolStripSeparator());
            view.DropDownItems.Add(MenuItem("menuZoomIn", "Menu_ZoomIn", "Menu_ZoomInKeys", () => Zoom(presenter => presenter.ZoomIn())));
            view.DropDownItems.Add(MenuItem("menuZoomOut", "Menu_ZoomOut", "Menu_ZoomOutKeys", () => Zoom(presenter => presenter.ZoomOut())));
            view.DropDownItems.Add(MenuItem("menuFitWidth", "Menu_FitWidth", "Menu_FitWidthKeys", () => Zoom(presenter => presenter.FitWidth())));
            menu.Items.Add(view);
        }

        return menu;
    }

    private void Zoom(Action<Presentation.PdfView.PdfViewPresenter> zoom)
    {
        if (viewer is { } pdf && pdf.Presenter.State.HasDocument)
        {
            zoom(pdf.Presenter);
        }
    }

    private static ToolStripMenuItem MenuItem(string name, string textKey, string keysKey, Action action)
    {
        var item = new ToolStripMenuItem(DesktopText.Get(textKey))
        {
            Name = name,
            ShortcutKeyDisplayString = keysKey.Length > 0 ? DesktopText.Get(keysKey) : null,
        };
        item.Click += (_, _) => action();
        return item;
    }

    private static ToolStripButton ToolButton(string name, string textKey, string toolTipKey, Action action)
    {
        var button = new ToolStripButton(DesktopText.Get(textKey))
        {
            Name = name,
            AccessibleName = DesktopText.Get(textKey),
            ToolTipText = DesktopText.Get(toolTipKey),
            DisplayStyle = ToolStripItemDisplayStyle.Text,
            Padding = new Padding(Spacing.Half, 0, Spacing.Half, 0),
        };
        button.Click += (_, _) => action();
        return button;
    }

    // The toolbar row: the commands on the left, the tenant (small logo, name and code) on the right.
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
            ColumnCount = 4,
            RowCount = 1,
            Margin = Padding.Empty,
            Padding = new Padding(Spacing.Half, Spacing.Half, Spacing.Small, Spacing.Half),
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var tools = new ToolStrip
        {
            Name = "mainToolbar",
            AccessibleName = DesktopText.Get("Main_ToolbarName"),
            GripStyle = ToolStripGripStyle.Hidden,
            RenderMode = ToolStripRenderMode.System,
            BackColor = Theme.Surface,
            Dock = DockStyle.Fill,
            AutoSize = true,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        if (documents is not null)
        {
            tools.Items.Add(ToolButton("openFiles", "Documents_Open", "Documents_OpenToolTip", ChooseFiles));
            removeButton = ToolButton("removeDocuments", "Documents_Remove", "Documents_RemoveToolTip", RemoveSelected);
            removeButton.Enabled = false;
            tools.Items.Add(removeButton);
            entriesButton = ToolButton("editEntries", "Menu_Entries", "Entries_ToolTip", EditEntries);
            entriesButton.Enabled = false;
            tools.Items.Add(entriesButton);
            recheckButton = ToolButton("recheckDocument", "Menu_Recheck", "Recheck_ToolTip", RecheckSelected);
            recheckButton.Enabled = false;
            tools.Items.Add(recheckButton);
            if (previewer is not null)
            {
                previewButton = ToolButton("showPreview", "Menu_Preview", "Preview_ToolTip", ShowPreview);
                previewButton.Enabled = false;
                tools.Items.Add(previewButton);
            }
            if (exporter is not null)
            {
                exportButton = ToolButton("exportDocument", "Menu_Export", "Export_ToolTip", ExportSelected);
                exportButton.Enabled = false;
                tools.Items.Add(exportButton);
            }

            if (dates is not null)
            {
                AddDateControls(tools);
            }

            if (renderer is not null)
            {
                tools.Items.Add(new ToolStripSeparator());
                listButton = ToolButton("toggleList", "Documents_ListToggle", "Documents_ListToggleToolTip", () => FoldList(!listFolded));
                listButton.Checked = true;
                listButton.Enabled = false;
                tools.Items.Add(listButton);
            }
        }

        if (state.Tenant is not null)
        {
            tools.Items.Add(new ToolStripSeparator());
            var switchButton = new ToolStripButton(state.SwitchTenantText)
            {
                Name = "switchTenant",
                AccessibleName = state.SwitchTenantText,
                ToolTipText = state.SwitchTenantToolTip,
                DisplayStyle = ToolStripItemDisplayStyle.Text,
                Padding = new Padding(Spacing.Half, 0, Spacing.Half, 0),
            };
            switchButton.Click += (_, _) => SwitchTenantRequested?.Invoke(this, EventArgs.Empty);
            tools.Items.Add(switchButton);
        }

        header.Controls.Add(tools, 0, 0);

        // The logo box is small in the toolbar; without a logo it is not shown (ui-guidelines 2.1).
        // A file that passed the header check but cannot be decoded is reported like a rejected one.
        var subtitle = state.TenantSubtitle;
        var subtitleIsProblem = state.TenantSubtitleIsProblem;
        if (state.Tenant?.Logo is { } logo)
        {
            var box = new LogoBox(logo, DesktopText.Format("Tenant_LogoAccessible", state.Tenant.DisplayName), Spacing.ToolbarLogoHeight)
            {
                Name = "headerLogo",
                BackColor = Theme.Window,
                Anchor = AnchorStyles.Right,
                Margin = new Padding(Spacing.Medium, 0, Spacing.Small, 0),
            };
            if (box.IsDecoded)
            {
                header.Controls.Add(box, 2, 0);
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

        var names = new FlowLayoutPanel
        {
            Name = "headerNames",
            AccessibleName = state.HeaderTitle,
            AccessibleRole = AccessibleRole.Grouping,
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Anchor = AnchorStyles.Right,
            Margin = Padding.Empty,
        };
        names.Controls.Add(new Label
        {
            Name = "headerTitle",
            Text = state.HeaderTitle,
            AccessibleName = state.HeaderTitle,
            Font = Theme.BodyStrong,
            ForeColor = Theme.Text,
            AutoSize = true,
            Margin = Padding.Empty,
        });
        if (subtitle.Length > 0)
        {
            names.Controls.Add(new Label
            {
                Name = "headerSubtitle",
                Text = subtitle,
                AccessibleName = subtitle,
                ForeColor = subtitleIsProblem ? Theme.Text : Theme.TextMuted,
                AutoSize = true,
                Margin = new Padding(Spacing.Small, 0, 0, 0),
            });
        }

        header.Controls.Add(names, 3, 0);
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
            Padding = Theme.All(Spacing.Small),
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        // Left the list in a frame, right the invoice. Without documents only the empty state is shown, over the whole width.
        documentsArea = Frame("documentArea", DesktopText.Get("Documents_Group"), DesktopText.Get("Documents_ListName"));

        // List and empty state share one panel instead of one table cell; only one of them is visible.
        list = BuildList();
        var stage = new Panel { Name = "documentStage", AccessibleName = DesktopText.Get("Documents_ListName"), Dock = DockStyle.Fill, Margin = Padding.Empty };
        emptyState = BuildEmptyHolder(state);
        stage.Controls.Add(list);
        stage.Controls.Add(emptyState);
        documentsArea.Controls.Add(stage);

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
            viewer.FieldSelected += (_, field) => SelectFromPdf(field);
            details.Presenter.InvoiceChosen += OnInvoiceChosen;
            split.Panel2.Padding = new Padding(Spacing.Small, 0, 0, 0);
            split.Panel2.Controls.Add(BuildInvoiceArea(viewer, details));
        }

        content.Controls.Add(split, 0, 0);
        return content;
    }

    // Right of the list: the PDF and the data, always side by side, so that the invoice and what was read from it are seen together. The
    // splitter between them can be moved; the window keeps the share while it is open.
    private SplitContainer BuildInvoiceArea(PdfViewer pdf, DetailsPanel data)
    {
        invoiceSplit = new SplitContainer
        {
            Name = "invoiceSplit",
            AccessibleName = DesktopText.Get("Pdf_ViewName"),
            Dock = DockStyle.Fill,
            FixedPanel = FixedPanel.None,
            Margin = Padding.Empty,
        };
        invoiceSplit.Panel1.AccessibleName = DesktopText.Get("Pdf_ViewName");
        invoiceSplit.Panel2.AccessibleName = DesktopText.Get("Details_PanelName");
        invoiceSplit.Panel2.Padding = new Padding(Spacing.Small, 0, 0, 0);
        var pdfFrame = Frame("pdfGroup", DesktopText.Get("Pdf_Group"), DesktopText.Get("Pdf_ViewName"));
        pdfFrame.Controls.Add(pdf);
        invoiceSplit.Panel1.Controls.Add(pdfFrame);
        invoiceSplit.Panel2.Controls.Add(data);
        invoiceSplit.SizeChanged += (_, _) => PlaceInvoiceSplitter();
        invoiceSplit.HandleCreated += (_, _) => PlaceInvoiceSplitter();
        // Only a move by the user counts as a chosen share; the split also reports moves of its own while the window is laid out.
        invoiceSplit.SplitterMoving += (_, _) => userMovesInvoiceSplitter = !placingInvoiceSplitter;
        invoiceSplit.SplitterMoved += (_, _) =>
        {
            if (userMovesInvoiceSplitter && invoiceSplit.Width > 0)
            {
                pdfShare = (double)invoiceSplit.SplitterDistance / invoiceSplit.Width;
            }

            userMovesInvoiceSplitter = false;
        };
        return invoiceSplit;
    }

    // The data get a bit more than half (the items need the width), the PDF the rest; a share the user chose is kept. Neither gets less than
    // its minimum. On a screen too small for both minimums the split is left as it is.
    private void PlaceInvoiceSplitter()
    {
        if (invoiceSplit is null || !invoiceSplit.IsHandleCreated)
        {
            return;
        }

        var splitter = LogicalToDeviceUnits(Spacing.Half);
        var dataMinimum = LogicalToDeviceUnits(DataMinimumWidth);
        var pdfMinimum = LogicalToDeviceUnits(PdfMinimumWidth);
        var width = invoiceSplit.Width;
        if (width < dataMinimum + pdfMinimum + splitter)
        {
            return;
        }

        placingInvoiceSplitter = true;
        try
        {
            invoiceSplit.SplitterWidth = splitter;
            invoiceSplit.Panel1MinSize = pdfMinimum;
            invoiceSplit.Panel2MinSize = dataMinimum;
            var pdf = (int)(width * (pdfShare ?? PdfShare));
            invoiceSplit.SplitterDistance = Math.Clamp(pdf, pdfMinimum, width - dataMinimum - splitter);
        }
        finally
        {
            placingInvoiceSplitter = false;
        }
    }

    // Asks the PDF view for the place of a value; the first path that has a mark wins. The PDF is always in view, so a jump asked for and a
    // value only selected are handled alike.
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
                return true;
            }
        }

        return false;
    }

    // The list keeps its narrow width when the window grows; the invoice gets the rest. Hidden, the split shows only the invoice.
    // Widths in logical pixels, scaled with the DPI.
    private void PlaceSplitter()
    {
        // SplitContainer throws if the minimum sizes do not fit its width; on a screen smaller than the window they are left out.
        var splitter = LogicalToDeviceUnits(Spacing.Half);
        var listMinimum = LogicalToDeviceUnits(ListMinimumWidth);
        var viewerMinimum = LogicalToDeviceUnits(PdfMinimumWidth + DataMinimumWidth + Spacing.Small + Spacing.Half);
        split.SplitterWidth = splitter;
        if (listFolded || split.Width < listMinimum + viewerMinimum + splitter)
        {
            return;
        }

        split.Panel1MinSize = listMinimum;
        split.Panel2MinSize = viewerMinimum;
        split.SplitterDistance = Math.Min(LogicalToDeviceUnits(ListWidth), split.Width - viewerMinimum - splitter);
    }

    // A frame with a title around a part of the window, like the group boxes of other Windows programs.
    private static GroupBox Frame(string name, string title, string accessibleName) => new()
    {
        Name = name,
        Text = title,
        AccessibleName = accessibleName,
        Dock = DockStyle.Fill,
        BackColor = Theme.Surface,
        ForeColor = Theme.Text,
        Margin = Padding.Empty,
        Padding = new Padding(Spacing.Small, Spacing.Half, Spacing.Small, Spacing.Small),
    };

    private const double PdfShare = 0.44;
    private const int DataMinimumWidth = 68 * Spacing.Unit;
    private const int PdfMinimumWidth = 40 * Spacing.Unit;
    private const int ListWidth = 33 * Spacing.Unit;
    private const int ListMinimumWidth = 24 * Spacing.Unit;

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
        view.KeepColumnsFitted(FitColumns);
        view.SelectedIndexChanged += (_, _) =>
        {
            UpdateCommands();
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

    // The status has a fixed width; the document name takes the rest and is cut with „…“ by the list. The findings are in the tooltip and
    // beside the invoice, so the list stays narrow.
    private void FitColumns()
    {
        // The symbol has a column of its own, so that the words of all statuses start at the same edge whatever the symbol is.
        var symbol = LogicalToDeviceUnits(3 * Spacing.Unit);
        var status = LogicalToDeviceUnits(12 * Spacing.Unit);
        list.Columns[0].Width = symbol;
        list.Columns[1].Width = status;
        list.Columns[2].Width = Math.Max(LogicalToDeviceUnits(8 * Spacing.Unit), list.ClientSize.Width - symbol - status);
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
        if (rebuilding || disposed)
        {
            return;
        }

        rebuilding = true;
        try
        {
            var state = documents?.State ?? new DocumentListState();
            var hasDocuments = state.DocumentCount > 0;
            list.Visible = hasDocuments;
            emptyState.Visible = !hasDocuments;
            if (!hasDocuments)
            {
                FoldList(false);
            }

            split.Panel2Collapsed = !hasDocuments || viewer is null;
            documentsArea.Text = hasDocuments ? DesktopText.Format("Documents_GroupCount", state.DocumentCount) : DesktopText.Get("Documents_Group");

            // The selection is kept by the keys of the lines, not by their positions: a document checked meanwhile gets invoice lines, which
            // shifts every line below it.
            var selected = state.Find(list.SelectedItems.Cast<ListViewItem>().Select(item => ((DocumentRow)item.Tag!).Key));
            var focusedKey = list.FocusedItem?.Tag is DocumentRow focusedRow ? focusedRow.Key : (RowKey?)null;
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var (row, index) in state.Rows.Select((row, index) => (row, index)))
            {
                var name = row.IsInvoice ? "      " + row.Name : row.Name;
                var tip = row.Findings.Length > 0 ? row.ToolTip + Environment.NewLine + row.Findings : row.ToolTip;
                var item = new ListViewItem(row.Symbol) { UseItemStyleForSubItems = false, ToolTipText = tip, Selected = selected.Contains(index) };
                item.SubItems[0].ForeColor = Theme.StatusColor(row.Status);
                item.SubItems.Add(new ListViewItem.ListViewSubItem(item, row.StatusWord) { ForeColor = Theme.StatusColor(row.Status) });
                item.SubItems.Add(new ListViewItem.ListViewSubItem(item, name) { ForeColor = row.IsInvoice ? Theme.TextMuted : Theme.Text });
                item.Tag = row;
                list.Items.Add(item);
                if (selected.Contains(index) && focusedKey == row.Key)
                {
                    item.Focused = true;
                }
            }

            list.EndUpdate();
            ShowStatus(state);
            UpdateCommands();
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
        UpdateCommands();
        if (item?.Tag is not DocumentRow row || documents.Find(row.EntryId) is not { } entry)
        {
            shownKey = null;
            details?.Presenter.Clear();
            if (viewer.DocumentPath is not null)
            {
                viewer.ShowNothing();
            }

            return;
        }

        details?.Presenter.Show(entry.Status, entry.Check, row.InvoiceIndex);
        var selection = row.Key;
        if (selection == shownKey)
        {
            viewer.UpdateCheck(entry.Check);
            return;
        }

        shownKey = selection;
        if (viewer.DocumentPath != entry.Path)
        {
            await viewer.ShowDocumentAsync(entry.Path, entry.Check);
            if (shownKey != selection)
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

    // One invoice is active for list, PDF and data. The picker of the data panel chose another one: the list goes to its line, the PDF to its
    // invoice number. A click on a value of another invoice in the PDF does the same, without moving the page.
    private void OnInvoiceChosen(object? sender, int invoice)
    {
        if (documents is null || viewer is null || shownKey is not { } current || documents.Find(current.EntryId) is not { } entry)
        {
            return;
        }

        var key = new RowKey(current.EntryId, entry.Check is { Invoices.Count: > 1 } ? invoice : null);
        var item = list.Items.Cast<ListViewItem>().FirstOrDefault(candidate => candidate.Tag is DocumentRow row && row.Key == key);
        rebuilding = true;
        try
        {
            list.SelectedItems.Clear();
            if (item is not null)
            {
                item.Selected = true;
                item.Focused = true;
                item.EnsureVisible();
            }
        }
        finally
        {
            rebuilding = false;
        }

        shownKey = key;
        UpdateCommands();
        if (!quietInvoiceChange)
        {
            viewer.Reveal(FieldLabels.InvoiceNumberPath(invoice));
        }
    }

    // A mark of another invoice was clicked in the PDF: that invoice becomes the active one before its value is selected.
    private void SelectFromPdf(string field)
    {
        if (details is null)
        {
            return;
        }

        if (FieldLabels.InvoiceOfField(field) is { } invoice && details.Presenter.ActiveInvoice is { } active && active != invoice)
        {
            quietInvoiceChange = true;
            try
            {
                details.Presenter.SelectInvoice(invoice);
            }
            finally
            {
                quietInvoiceChange = false;
            }
        }

        details.SelectFromPdf(field);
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

    // „Entfernen“ needs a selected document; the list can only be hidden while there is something beside it.
    private void UpdateCommands()
    {
        var selected = list.SelectedItems.Count > 0;
        removeButton?.Enabled = selected;
        removeMenu?.Enabled = selected;
        var canEdit = SelectedEntry() is { Check.Hints: not null };
        entriesButton?.Enabled = canEdit;
        entriesMenu?.Enabled = canEdit;
        var canRecheck = SelectedEntry() is not null;
        recheckButton?.Enabled = canRecheck;
        recheckMenu?.Enabled = canRecheck;
        var canPreview = canEdit && windowState.Tenant is not null;
        previewButton?.Enabled = canPreview;
        previewMenu?.Enabled = canPreview;
        var several = SelectedDocuments() is { Count: > 1 } chosen ? chosen : null;
        var exportReason = several is null ? ExportBlockReason(SelectedEntry()) : BatchBlockReason(several);
        exportButton?.Enabled = exportReason.Length == 0;
        exportMenu?.Enabled = exportReason.Length == 0;
        exportButton?.ToolTipText = exportReason.Length > 0 ? exportReason
            : DesktopText.Get(several is null ? "Export_ToolTip" : "Export_SelectedToolTip");
        var batchReason = BatchBlockReason(documents?.Entries);
        batchMenu?.Enabled = batchReason.Length == 0;
        batchMenu?.ToolTipText = batchReason.Length == 0 ? DesktopText.Get("Batch_ToolTip") : batchReason;
        var hasDocuments = list.Items.Count > 0;
        listButton?.Enabled = hasDocuments;
        listMenu?.Enabled = hasDocuments;
    }

    // The document of the focused (or first) selected line, or null.
    private DocumentEntry? SelectedEntry()
    {
        var item = list.FocusedItem is { Selected: true } focused ? focused : list.SelectedItems.Cast<ListViewItem>().FirstOrDefault();
        return item?.Tag is DocumentRow row ? documents?.Find(row.EntryId) : null;
    }

    // „Angaben ergänzen“ (F2): the entries by hand for the selected document; afterwards it is checked again with them.
    private void EditEntries()
    {
        if (documents is null || SelectedEntry() is not { Check.Hints: not null } entry)
        {
            return;
        }

        using var form = new ManualEntriesForm(ManualEntriesPresenter.Layout(entry.FileName, entry.Check, entry.Manual));
        if (form.ShowDialog(this) != DialogResult.OK || form.Result is not { } input)
        {
            return;
        }

        documents.SetManual(documents.Entries.ToList().IndexOf(entry), input);
        StartChecks();
    }

    // „Neu prüfen“ (F5): the selected document is read and checked again, for example after the PDF was replaced under the same name.
    private void RecheckSelected()
    {
        if (documents is null || SelectedEntry() is not { } entry)
        {
            return;
        }

        documents.Recheck(entry.Id);
        ReloadViewerOf(entry.Path);
        StartChecks();
    }

    // „Korrekturvorschau“ (Strg+K): the corrected invoice of the selected document next to the original; nothing is saved.
    private void ShowPreview()
    {
        if (SelectedEntry() is { Check.Hints: not null } entry)
        {
            ShowPreviewOf(entry, chosenDate);
        }
    }

    // From the export dialog the date is the one of its review: without a chosen day a new proposal could be another day by now.
    private void ShowPreviewOf(DocumentEntry entry, DateOnly? date)
    {
        if (previewer is null || renderer is null || windowState.Tenant is not { } tenant)
        {
            return;
        }

        using var form = new CorrectionPreviewForm(
            entry.FileName, entry.Path, token => previewer.PreviewAsync(tenant.Id, entry.Path, entry.Manual, date, token), renderer);
        form.ShowDialog(this);
    }

    // Why „Exportieren“ is not possible now; empty if it is. Only a document that is ready or has warnings is exported, and never one that is
    // exported already; a presentation date that is refused blocks the export at the date.
    private string ExportBlockReason(DocumentEntry? entry)
    {
        if (exporter is null)
        {
            return string.Empty;
        }

        if (entry is null)
        {
            return DesktopText.Get("Export_NotReady");
        }

        return entry.Status switch
        {
            DocumentStatus.Ready or DocumentStatus.Review => dateBlocks ? DesktopText.Get("Export_DateBlocked") : string.Empty,
            DocumentStatus.Exported or DocumentStatus.ExportOpen => DesktopText.Get("Export_AlreadyDone"),
            _ => DesktopText.Get("Export_NotReady"),
        };
    }

    // „Exportieren“ (Strg+E): the dialog reviews the export, asks for every warning and writes the files; afterwards the document says
    // „erzeugt“ (or „Export offen“, if the follow-up failed) and is no longer offered.
    private void ExportSelected()
    {
        // With several documents selected, the command means all of them: the batch export, limited to the selection.
        if (SelectedDocuments() is { Count: > 1 } several)
        {
            ExportBatch(several, selectedOnly: true);
            return;
        }

        if (exporter is null || documents is null || windowState.Tenant is not { } tenant
            || SelectedEntry() is not { } entry || ExportBlockReason(entry).Length > 0)
        {
            return;
        }

        var dialog = new ExportDialogPresenter(exporter, tenant.Id, entry.Path, entry.Manual, chosenDate);
        using var form = new ExportForm(entry.FileName, dialog, previewer is null || renderer is null ? null : date => ShowPreviewOf(entry, date));
        form.ShowDialog(this);
        switch (form.Result?.Kind)
        {
            case ExportResultKind.Created:
                documents.MarkExported(entry.Id, DocumentStatus.Exported);
                break;
            case ExportResultKind.Open:
            case null when form.OutcomeUnknown:
                documents.MarkExported(entry.Id, DocumentStatus.ExportOpen);
                break;
            default:
                break;
        }

        // An export that ended open, or one stopped by an open export, goes straight to clearing; otherwise the banner is brought up to date.
        if (form.OpenExportsRequested)
        {
            ShowOpenExports();
        }
        else if (form.HistoryInvoice.Length > 0)
        {
            // An invoice exported before (EXP013): the history shows that export.
            ShowHistory(form.HistoryInvoice);
        }
        else
        {
            _ = RefreshOpenExportsAsync();
        }
    }

    // The documents of the selected lines, each once (a PDF with several invoices has several lines), in the order of the list.
    private List<DocumentEntry> SelectedDocuments()
    {
        var ids = list.SelectedItems.Cast<ListViewItem>().Select(item => ((DocumentRow)item.Tag!).EntryId).ToHashSet();
        return documents?.Entries.Where(entry => ids.Contains(entry.Id)).ToList() ?? [];
    }

    // Why „Alle bereiten exportieren“ is not possible now; empty if it is. Only documents that are ready or have warnings are exported.
    private string BatchBlockReason(IReadOnlyList<DocumentEntry>? among)
    {
        if (exporter is null || among is null)
        {
            return string.Empty;
        }

        if (dateBlocks)
        {
            return DesktopText.Get("Export_DateBlocked");
        }

        // Without a day every document would get its own proposal, and a cut-off time in the middle of the batch another day.
        if (dates is not null && chosenDate is null && proposal?.Date is null)
        {
            return DesktopText.Get("Batch_NoDate");
        }

        return among.Any(entry => entry.Status is DocumentStatus.Ready or DocumentStatus.Review) ? string.Empty
            : DesktopText.Get(among.Count == documents!.Entries.Count ? "Batch_NoCandidates" : "Batch_NoCandidatesSelected");
    }

    // „Alle bereiten exportieren …“ (Strg+Umschalt+A, plan D9): every document that is „bereit“ or „prüfen“ is reviewed and, with its box
    // „Warnungen gesehen“ where it has warnings, exported one after the other. Documents already exported are not offered at all. The date of
    // the presentation is fixed once for all documents, so that a cut-off time in the middle of the batch cannot give them different dates.
    private void ExportAllReady() => ExportBatch(documents?.Entries, selectedOnly: false);

    private void ExportBatch(IReadOnlyList<DocumentEntry>? among, bool selectedOnly)
    {
        if (exporter is null || documents is null || among is null || windowState.Tenant is not { } tenant || BatchBlockReason(among).Length > 0)
        {
            return;
        }

        var date = chosenDate ?? proposal?.Date;
        var candidates = among
            .Where(entry => entry.Status is not (DocumentStatus.Exported or DocumentStatus.ExportOpen))
            .Select(entry => new BatchDocument(entry.Id, entry.FileName, entry.Path, entry.Manual, entry.Status))
            .ToList();
        var dateText = date is { } day
            ? day.ToString("dd.MM.yyyy", System.Globalization.CultureInfo.GetCultureInfo("de-DE")) + (chosenDate is null ? " (Vorschlag)" : " (selbst gewählt)")
            : DesktopText.Get("Export_DateName");
        var batch = new BatchExportPresenter(exporter, tenant.Id, candidates, date) { SelectedOnly = selectedOnly };
        using var form = new BatchExportForm(batch, dateText);
        form.ShowDialog(this);
        foreach (var item in batch.Items)
        {
            switch (item.End)
            {
                case BatchEnd.Created:
                    documents.MarkExported(item.Document.EntryId, DocumentStatus.Exported);
                    break;
                case BatchEnd.Open or BatchEnd.Unknown:
                    documents.MarkExported(item.Document.EntryId, DocumentStatus.ExportOpen);
                    break;
                default:
                    break;
            }
        }

        if (form.OpenExportsRequested)
        {
            ShowOpenExports();
        }
        else
        {
            _ = RefreshOpenExportsAsync();
        }
    }

    // „Verlauf …“ (Strg+H): the declarations of the export log of the tenant; an open export can be sent on to „Offene Exporte klären …“.
    private void ShowHistory(string search)
    {
        if (history is null || windowState.Tenant is not { } tenant)
        {
            return;
        }

        var presenter = new HistoryPresenter(history, tenant.Id, search);
        using var form = new HistoryForm(presenter);
        form.ShowDialog(this);
        if (presenter.NotImported.Count > 0 && documents is not null)
        {
            documents.ApplyNotImported(presenter.NotImported);
            StartChecks();
        }

        if (form.OpenExportsRequested)
        {
            ShowOpenExports();
        }
        else
        {
            _ = RefreshOpenExportsAsync();
        }
    }

    // „Einstellungen …“ (Strg+Komma, plan D11): after a save the loaded documents are checked again with the new settings, and the date of the
    // presentation follows them (the default goods location decides which public holidays count).
    private void ShowSettings()
    {
        if (settings is null || documents is null)
        {
            return;
        }

        var presenter = settings();
        using (var form = new SettingsForm(presenter))
        {
            form.ShowDialog(this);
        }

        if (!presenter.WasSaved)
        {
            return;
        }

        documents.RecheckAll();
        StartChecks();
        _ = RefreshDateAsync();
    }

    private async Task RefreshDateAsync()
    {
        await RefreshProposalAsync().ConfigureAwait(true);
        if (chosenDate is not null)
        {
            await OnDateChosenAsync().ConfigureAwait(true);
        }
    }

    // „Offene Exporte klären …“ (Strg+Umschalt+E): the exports that began and never ended, and the answer from Z-ATLAS for each.
    private void ShowOpenExports()
    {
        if (openExports is null || windowState.Tenant is not { } tenant)
        {
            return;
        }

        var clearing = new OpenExportsPresenter(openExports, tenant.Id);
        using var form = new OpenExportsForm(clearing);
        form.ShowDialog(this);
        if (clearing.Cleared.Count > 0 && documents is not null)
        {
            documents.ApplyClearing(clearing.Cleared, clearing.StillOpen);
            StartChecks();
        }

        _ = RefreshOpenExportsAsync();
    }

    // The banner under the toolbar says that exports are open as long as there are some, for every tenant window at its start.
    private TableLayoutPanel BuildOpenExportsBanner()
    {
        var banner = new TableLayoutPanel
        {
            Name = "openExportsBanner",
            AccessibleName = DesktopText.Get("Menu_OpenExports"),
            AccessibleRole = AccessibleRole.Grouping,
            Dock = DockStyle.Fill,
            AutoSize = true,
            BackColor = Theme.Surface,
            ColumnCount = 3,
            RowCount = 1,
            Margin = Padding.Empty,
            Padding = new Padding(Spacing.Small, Spacing.Half, Spacing.Small, Spacing.Half),
            Visible = false,
        };
        banner.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        banner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        banner.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var symbol = new Label
        {
            Name = "openExportsSymbol",
            Text = DesktopText.Get("Symbol_Problem"),
            AccessibleName = DesktopText.Get("Symbol_Problem"),
            AutoSize = true,
            ForeColor = Theme.StatusMissing,
            Font = Theme.BodyStrong,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 0, Spacing.Small, 0),
        };
        openExportsText = new Label { Name = "openExportsText", AccessibleName = DesktopText.Get("Menu_OpenExports"), AutoSize = true, Anchor = AnchorStyles.Left, Margin = Padding.Empty };
        var button = new Button { Name = "clearOpenExportsButton", Text = DesktopText.Get("OpenExports_BannerButton"), AccessibleName = DesktopText.Get("Menu_OpenExports") };
        Theme.StyleSecondary(button);
        button.Click += (_, _) => ShowOpenExports();
        banner.Controls.Add(symbol, 0, 0);
        banner.Controls.Add(openExportsText, 1, 0);
        banner.Controls.Add(button, 2, 0);
        openExportsBanner = banner;
        return banner;
    }

    // Looks in the export log of the tenant and shows or hides the banner. Runs at the start, after every export and after „Offene Exporte
    // klären“; of several runs at once only the last one shows its result.
    private async Task RefreshOpenExportsAsync()
    {
        if (openExports is null || openExportsBanner is null || openExportsText is null || windowState.Tenant is not { } tenant)
        {
            return;
        }

        var run = ++openExportsRefresh;
        string text;
        try
        {
            var view = await openExports.ListAsync(tenant.Id, closing.Token).ConfigureAwait(true);
            text = view.Problem is not null ? DesktopText.Get("OpenExports_BannerFailed") : OpenExportsPresenter.BannerText(view.Rows.Count);
        }
        catch (OperationCanceledException)
        {
            return;
        }
#pragma warning disable CA1031 // The banner is a hint; a log that cannot be read is said so, it never stops the window.
        catch (Exception)
#pragma warning restore CA1031
        {
            text = DesktopText.Get("OpenExports_BannerFailed");
        }

        if (disposed || IsDisposed || run != openExportsRefresh)
        {
            return;
        }

        openExportsText.Text = text;
        openExportsText.AccessibleName = text.Length > 0 ? text : DesktopText.Get("Menu_OpenExports");
        openExportsBanner.Visible = text.Length > 0;
        UpdateBannerWidth();
    }

    private void UpdateBannerWidth()
    {
        if (openExportsText is not null && openExportsBanner is not null)
        {
            openExportsText.MaximumSize = new Size(Math.Max(ClientSize.Width - LogicalToDeviceUnits(30 * Spacing.Unit), LogicalToDeviceUnits(30 * Spacing.Unit)), 0);
        }
    }

    // The date of the presentation, once for all documents (like 1.0.3): it follows the proposal of the tenant's rules until the user picks a day.
    private void AddDateControls(ToolStrip tools)
    {
        tools.Items.Add(new ToolStripSeparator());
        tools.Items.Add(new ToolStripLabel(DesktopText.Get("Export_DateLabel")) { Name = "dateLabel", Padding = new Padding(Spacing.Half, 0, 0, 0) });
        dateBox = new DateTimePicker
        {
            Name = "presentationDate",
            AccessibleName = DesktopText.Get("Export_DateName"),
            Format = DateTimePickerFormat.Short,
            Width = LogicalToDeviceUnits(14 * Spacing.Unit),
            Enabled = false,
        };
        dateBox.ValueChanged += async (_, _) => await OnDateChosenAsync().ConfigureAwait(true);
        tools.Items.Add(new ToolStripControlHost(dateBox) { Name = "presentationDateHost", AccessibleName = DesktopText.Get("Export_DateName") });
        dateReset = new ToolStripButton(DesktopText.Get("Export_DateReset"))
        {
            Name = "presentationDateReset",
            AccessibleName = DesktopText.Get("Export_DateReset"),
            ToolTipText = DesktopText.Get("Export_DateResetToolTip"),
            DisplayStyle = ToolStripItemDisplayStyle.Text,
            Enabled = false,
        };
        dateReset.Click += async (_, _) =>
        {
            chosenDate = null;
            dateBlocks = false;
            await RefreshProposalAsync().ConfigureAwait(true);
        };
        tools.Items.Add(dateReset);
        dateInfo = new ToolStripLabel { Name = "presentationDateInfo", ForeColor = Theme.TextMuted };
        tools.Items.Add(dateInfo);
    }

    // The proposal depends on the time of day (cut-off time): it is worked out again every minute until the user has chosen a day.
    private async Task RefreshProposalAsync()
    {
        if (dates is null || windowState.Tenant is not { } tenant || dateBox is null)
        {
            return;
        }

        try
        {
            proposal = await dates.ProposeAsync(tenant.Id, closing.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return;
        }
#pragma warning disable CA1031 // The date is a convenience; a failure shows as „kein Vorschlag“, the export still checks the date itself.
        catch (Exception)
#pragma warning restore CA1031
        {
            proposal = new PresentationProposal(null, string.Empty, DesktopText.Get("Export_ReviewFailed"));
        }

        if (IsDisposed || chosenDate is not null)
        {
            return;
        }

        settingDate = true;
        try
        {
            dateBox.Enabled = true;
            if (proposal.Date is { } day)
            {
                dateBox.Value = day.ToDateTime(TimeOnly.MinValue);
            }
        }
        finally
        {
            settingDate = false;
        }

        dateReset?.Enabled = false;
        dateInfo?.Text = proposal.Problem.Length > 0
            ? DesktopText.Format("Export_DateFinding", DesktopText.Get("Symbol_Problem"), string.Empty, string.Empty, proposal.Problem).Trim()
            : DesktopText.Format("Export_DateFollows", proposal.Window);
        UpdateCommands();
    }

    // The user picked a day: it stays until „Vorschlag“. A day the rules refuse (past, no working day, too far ahead) blocks the export at the date.
    private async Task OnDateChosenAsync()
    {
        if (settingDate || dates is null || windowState.Tenant is not { } tenant || dateBox is null)
        {
            return;
        }

        var day = DateOnly.FromDateTime(dateBox.Value);
        chosenDate = day;
        dateReset?.Enabled = true;
        IReadOnlyList<PresentationFinding> findings;
        try
        {
            findings = await dates.CheckAsync(tenant.Id, day, closing.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return;
        }
#pragma warning disable CA1031 // A failed check is shown as a block: the export would refuse the date as well.
        catch (Exception)
#pragma warning restore CA1031
        {
            findings = [new PresentationFinding(true, DesktopText.Get("Export_ReviewFailed"))];
        }

        if (IsDisposed || chosenDate != day)
        {
            return;
        }

        dateBlocks = findings.Any(finding => finding.IsError);
        dateInfo?.Text = findings.Count > 0 ? findings[0].Text : DesktopText.Format("Export_DateChosen", proposal?.Window ?? string.Empty);
        dateInfo?.ToolTipText = string.Join(Environment.NewLine, findings.Select(finding => finding.Text));
        dateInfo?.ForeColor = findings.Count > 0 ? Theme.Text : Theme.TextMuted;
        UpdateCommands();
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

        // By identity: while the confirmation is open the checks go on and the positions may move.
        var ids = list.SelectedItems.Cast<ListViewItem>().Select(item => ((DocumentRow)item.Tag!).EntryId).Distinct().ToList();
        if (ids.Count == 0 || !ConfirmDialog.Ask(this, DocumentRemovePresenter.Confirmation(ids.Count)))
        {
            return;
        }

        foreach (var id in ids)
        {
            documents.RemoveEntry(id);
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
