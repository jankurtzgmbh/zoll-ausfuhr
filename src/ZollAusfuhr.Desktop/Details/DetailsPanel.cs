using System.ComponentModel;
using ZollAusfuhr.Desktop.Presentation.Details;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop.Details;

/// <summary>
/// The data panel right of the PDF (plan D5): the header values of the selected invoice as a form in two columns, below them its items and at
/// the bottom the findings, all at once without tabs like the window of 1.0.3. A value with a
/// finding carries the symbol of the finding (never colour alone); a click on a value or a double click on a finding shows its place in the PDF.
/// It only lays out <see cref="DetailsState"/>; <see cref="DetailsPresenter"/> decides what is shown.
/// </summary>
internal sealed class DetailsPanel : UserControl
{
    private readonly DetailsPresenter presenter = new();
    private readonly ToolTip toolTip = new();
    private readonly Label message;
    private readonly TableLayoutPanel body;
    private readonly ComboBox picker;
    private readonly Label pickerLabel;
    private readonly Label title;
    private readonly DataGridView header;
    private readonly Label itemsHeading;
    private readonly Label itemsSummary;
    private readonly DataGridView items;
    private readonly Label findingsSummary;
    private readonly Label hint;
    private readonly ListView findings;
    private readonly Label note;
    private readonly Label findingText;
    private IReadOnlyList<FieldView> shownHeader = [];
    private FieldView?[,] headerCells = new FieldView?[0, HeaderPairs];
    private IReadOnlyList<ItemRowView> shownItems = [];
    private IReadOnlyList<FindingView> shownFindings = [];
    private IReadOnlyList<string> shownColumns = [];
    // Minimum (in units) and share of the item columns: all of them fill the width, so that nothing has to be scrolled sideways.
    private static readonly int[] ColumnMinimum = [3, 6, 10, 6, 9, 8, 7, 8, 6, 4];
    private static readonly float[] ColumnWeight = [4, 10, 26, 10, 14, 11, 10, 12, 8, 6];

    private bool updating;
    private bool disposed;

    public DetailsPanel()
    {
        SuspendLayout();
        Name = "detailsPanel";
        AccessibleName = DesktopText.Get("Details_PanelName");
        AccessibleRole = AccessibleRole.Grouping;
        BackColor = Theme.Window;
        Margin = Padding.Empty;

        message = new Label
        {
            Name = "detailsMessage",
            AccessibleName = DesktopText.Get("Details_PanelName"),
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Surface,
            BorderStyle = BorderStyle.FixedSingle,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Padding = Theme.All(Spacing.Large),
            Margin = Padding.Empty,
        };

        title = new Label
        {
            Name = "detailsTitle",
            AccessibleName = DesktopText.Get("Details_PanelName"),
            AutoSize = true,
            Font = Theme.Heading,
            ForeColor = Theme.Text,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 0, Spacing.Medium, 0),
        };
        pickerLabel = new Label
        {
            Name = "detailsPickerLabel",
            Text = DesktopText.Get("Details_InvoicePicker"),
            AccessibleName = DesktopText.Get("Details_InvoicePicker"),
            AutoSize = true,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0, 0, Spacing.Small, 0),
        };
        picker = new ComboBox
        {
            Name = "detailsInvoicePicker",
            AccessibleName = DesktopText.Get("Details_InvoicePicker"),
            DropDownStyle = ComboBoxStyle.DropDownList,
            Anchor = AnchorStyles.Right,
            Width = 32 * Spacing.Unit,
            Margin = Padding.Empty,
        };
        picker.SelectedIndexChanged += (_, _) =>
        {
            if (!updating && picker.SelectedIndex >= 0)
            {
                presenter.SelectInvoice(picker.SelectedIndex);
            }
        };

        var titleRow = new TableLayoutPanel
        {
            Name = "detailsTitleRow",
            AccessibleName = DesktopText.Get("Details_PanelName"),
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 3,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, Spacing.Small),
        };
        titleRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        titleRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        titleRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        titleRow.Controls.Add(title, 0, 0);
        titleRow.Controls.Add(pickerLabel, 1, 0);
        titleRow.Controls.Add(picker, 2, 0);

        header = BuildHeaderGrid();
        items = BuildItemGrid();
        itemsHeading = Heading("detailsItemsHeading", "Details_ItemsName");
        itemsSummary = new Label
        {
            Name = "detailsItemsSummary",
            AccessibleName = DesktopText.Get("Details_ItemsName"),
            AutoSize = true,
            ForeColor = Theme.TextMuted,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, Spacing.Small, 0, Spacing.Half),
        };
        var itemsHead = HeadRow("detailsItemsHead", "Details_ItemsName", itemsHeading, itemsSummary);

        findingsSummary = Heading("detailsFindingsSummary", "Details_FindingsName");
        hint = new Label
        {
            Name = "detailsFindingsHint",
            Text = DesktopText.Get("Details_FindingsHint"),
            AccessibleName = DesktopText.Get("Details_FindingsHint"),
            AutoSize = true,
            ForeColor = Theme.TextMuted,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, Spacing.Small, 0, Spacing.Half),
        };
        var findingsHead = HeadRow("detailsFindingsHead", "Details_FindingsName", findingsSummary, hint);
        findings = BuildFindingList();
        note = new Label
        {
            Name = "detailsNote",
            AccessibleName = DesktopText.Get("Details_FindingsName"),
            ForeColor = Theme.Text,
            AutoSize = true,
            Margin = new Padding(0, Spacing.Half, 0, 0),
            Visible = false,
        };

        // The full text of the finding selected: the list cuts long texts with „…“.
        findingText = new Label
        {
            Name = "detailsFindingText",
            AccessibleName = DesktopText.Get("Details_FindingsName"),
            ForeColor = Theme.Text,
            AutoSize = true,
            Margin = new Padding(0, Spacing.Half, 0, 0),
            Visible = false,
        };

        // From top to bottom: title (and the picker of a document with several invoices), header, items, findings. Header and findings
        // take the height they need; the items get the rest, so that a long invoice scrolls only in its table.
        body = new TableLayoutPanel
        {
            Name = "detailsBody",
            AccessibleName = DesktopText.Get("Details_PanelName"),
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 9,
            Margin = Padding.Empty,
        };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 0f));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 0f));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.Controls.Add(titleRow, 0, 0);
        body.Controls.Add(Heading("detailsHeaderHeading", "Details_HeaderName", DesktopText.Get("Details_HeaderHeading")), 0, 1);
        body.Controls.Add(header, 0, 2);
        body.Controls.Add(itemsHead, 0, 3);
        body.Controls.Add(items, 0, 4);
        body.Controls.Add(findingsHead, 0, 5);
        body.Controls.Add(findings, 0, 6);
        body.Controls.Add(findingText, 0, 7);
        body.Controls.Add(note, 0, 8);
        body.SizeChanged += (_, _) =>
        {
            var width = Math.Max(body.ClientSize.Width, 1);
            findingText.MaximumSize = new Size(width, 0);
            note.MaximumSize = new Size(width, 0);
        };

        var stage = new Panel { Name = "detailsStage", AccessibleName = DesktopText.Get("Details_PanelName"), Dock = DockStyle.Fill, Margin = Padding.Empty };
        stage.Controls.Add(body);
        stage.Controls.Add(message);
        Controls.Add(stage);

        presenter.Changed += (_, _) => ShowState();
        DpiChangedAfterParent += (_, _) => FitHeights();
        ShowState();
        ResumeLayout(performLayout: true);
    }

    /// <summary>
    /// Asks the PDF view to show the place of a value. It gets the paths whose marks may show it, best first, and whether the user asked for the
    /// jump (a double click on a finding, so the PDF may come to the front) or only selected a value; it answers whether a mark was found. Without a handler the panel does not touch the PDF.
    /// </summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<IReadOnlyList<string>, bool, bool>? RevealInPdf { get; set; }

    /// <summary>Gets the presenter behind the panel.</summary>
    internal DetailsPresenter Presenter => presenter;

    /// <summary>Gets the values of the header as the form shows them: symbol, name and value, two of them in each row.</summary>
    internal DataGridView HeaderGrid => header;

    /// <summary>Gets the items as the grid shows them.</summary>
    internal DataGridView ItemGrid => items;

    /// <summary>Gets the findings as the list shows them.</summary>
    internal ListView FindingList => findings;

    /// <summary>Goes to the place of a finding as a double click on it does: selects the value and shows its place in the PDF.</summary>
    /// <param name="finding">The finding.</param>
    public void JumpTo(FindingView finding) => Reveal(presenter.Jump(finding), activated: true);

    /// <summary>Selects the value whose mark was clicked in the PDF; the PDF already shows it.</summary>
    /// <param name="field">The path of the value.</param>
    public void SelectFromPdf(string field) => presenter.SelectField(field);

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !disposed)
        {
            disposed = true;
            toolTip.Dispose();
        }

        base.Dispose(disposing);
    }

    // The bold heading of a part of the panel.
    private static Label Heading(string name, string accessibleKey, string text = "") => new()
    {
        Name = name,
        Text = text,
        AccessibleName = DesktopText.Get(accessibleKey),
        AutoSize = true,
        Font = Theme.BodyStrong,
        ForeColor = Theme.Text,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(0, Spacing.Small, Spacing.Medium, Spacing.Half),
    };

    // A heading with a muted line beside it.
    private static TableLayoutPanel HeadRow(string name, string accessibleKey, Label heading, Label beside)
    {
        var row = new TableLayoutPanel
        {
            Name = name,
            AccessibleName = DesktopText.Get(accessibleKey),
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty,
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        row.Controls.Add(heading, 0, 0);
        row.Controls.Add(beside, 1, 0);
        return row;
    }

    // Two values in each row, each as symbol, name and value, like the header of 1.0.3. The names take the width they need, the values share
    // the rest and are cut with „…“ (the tooltip has the whole value). A grid and not labels, so that a value can be selected with the keyboard.
    private DataGridView BuildHeaderGrid()
    {
        var grid = Grid("detailsHeaderGrid", "Details_HeaderName");
        grid.ColumnHeadersVisible = false;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.None;
        grid.BorderStyle = BorderStyle.FixedSingle;
        grid.ScrollBars = ScrollBars.None;
        grid.DefaultCellStyle.Padding = new Padding(Spacing.Half, 0, Spacing.Half, 0);
        for (var pair = 0; pair < HeaderPairs; pair++)
        {
            var number = pair.ToString(System.Globalization.CultureInfo.InvariantCulture);
            grid.Columns.Add(HeaderColumn("headerSymbol" + number, DataGridViewAutoSizeColumnMode.AllCells, 100f));
            grid.Columns.Add(HeaderColumn("headerField" + number, DataGridViewAutoSizeColumnMode.AllCells, 100f));
            grid.Columns.Add(HeaderColumn("headerValue" + number, DataGridViewAutoSizeColumnMode.Fill, 100f));
        }

        grid.CellFormatting += (_, e) =>
        {
            if (HeaderField(e.RowIndex, e.ColumnIndex) is { } field)
            {
                e.CellStyle!.ForeColor = (e.ColumnIndex % 3) switch
                {
                    1 => Theme.TextMuted,
                    _ => ColourOf(field),
                };
            }
        };
        grid.CellToolTipTextNeeded += (_, e) =>
        {
            if (HeaderField(e.RowIndex, e.ColumnIndex) is { } field)
            {
                e.ToolTipText = field.ToolTip.Length > 0 ? field.Value + Environment.NewLine + field.ToolTip : field.Value;
            }
        };
        grid.CurrentCellChanged += (_, _) =>
        {
            if (!updating && grid.CurrentCell is { } cell && HeaderField(cell.RowIndex, cell.ColumnIndex) is { } field)
            {
                Reveal(presenter.SelectField(field.Path));
            }
        };
        return grid;
    }

    private static DataGridViewTextBoxColumn HeaderColumn(string name, DataGridViewAutoSizeColumnMode mode, float weight) => new()
    {
        Name = name,
        SortMode = DataGridViewColumnSortMode.NotSortable,
        AutoSizeMode = mode,
        FillWeight = weight,
    };

    private FieldView? HeaderField(int row, int column) =>
        row >= 0 && column >= 0 && row < headerCells.GetLength(0) && column / 3 < HeaderPairs ? headerCells[row, column / 3] : null;

    // The grids of the panel look alike: flat, read only, one cell selected at a time, Tab leaves the grid.
    private static DataGridView Grid(string name, string accessibleKey)
    {
        var grid = new DataGridView
        {
            Name = name,
            AccessibleName = DesktopText.Get(accessibleKey),
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AllowUserToResizeColumns = false,
            ReadOnly = true,
            MultiSelect = false,
            StandardTab = true,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            RowHeadersVisible = false,
            EnableHeadersVisualStyles = false,
            BackgroundColor = Theme.Window,
            GridColor = Theme.Border,
            BorderStyle = BorderStyle.FixedSingle,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
            ShowCellToolTips = true,
            Margin = Padding.Empty,
        };
        grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Surface;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Text;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Surface;
        grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Theme.Text;
        grid.ColumnHeadersDefaultCellStyle.Font = Theme.BodyStrong;
        grid.DefaultCellStyle.BackColor = Theme.Window;
        grid.DefaultCellStyle.ForeColor = Theme.Text;
        grid.DefaultCellStyle.SelectionBackColor = Theme.SelectionFill;
        grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
        foreach (Control inner in grid.Controls)
        {
            // The scroll bars of the grid are controls of their own.
            inner.AccessibleName = DesktopText.Get(accessibleKey);
        }

        return grid;
    }

    // The header shows all its rows without scrolling; the findings list shows up to a few findings and scrolls for more. Heights in pixels
    // of the current DPI, so they are set again when it changes.
    private void FitHeights()
    {
        if (body.RowStyles.Count < 7)
        {
            return;
        }

        var rows = header.Rows.Cast<DataGridViewRow>().Sum(row => row.Height);
        body.RowStyles[2].Height = header.RowCount == 0 ? 0 : rows + LogicalToDeviceUnits(2);
        var shown = Math.Clamp(findings.Items.Count, 0, FindingRowsShown);
        var line = findings.Font.Height + LogicalToDeviceUnits(Spacing.Half);
        body.RowStyles[6].Height = shown == 0 ? 0 : ((shown + 1) * line) + LogicalToDeviceUnits(Spacing.Half);
    }

    private const int HeaderPairs = 2;
    private const int FindingRowsShown = 4;

    private DataGridView BuildItemGrid()
    {
        var grid = Grid("detailsItemGrid", "Details_ItemsName");
        grid.CellFormatting += FormatCell;
        grid.CellToolTipTextNeeded += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.RowIndex < shownItems.Count && e.ColumnIndex >= 0 && e.ColumnIndex < shownItems[e.RowIndex].Cells.Count)
            {
                var cell = shownItems[e.RowIndex].Cells[e.ColumnIndex];
                e.ToolTipText = cell.ToolTip.Length > 0 ? cell.ToolTip : cell.Value;
            }
        };
        grid.CurrentCellChanged += (_, _) =>
        {
            if (!updating && grid.CurrentCell is { } cell && cell.RowIndex < shownItems.Count && cell.ColumnIndex < shownItems[cell.RowIndex].Cells.Count)
            {
                Reveal(presenter.SelectField(shownItems[cell.RowIndex].Cells[cell.ColumnIndex].Path));
            }
        };
        return grid;
    }

    private void FormatCell(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= shownItems.Count || e.ColumnIndex < 0 || e.ColumnIndex >= shownItems[e.RowIndex].Cells.Count)
        {
            return;
        }

        e.CellStyle!.ForeColor = ColourOf(shownItems[e.RowIndex].Cells[e.ColumnIndex]);
    }

    private ListView BuildFindingList()
    {
        var view = new ListView
        {
            Name = "detailsFindingList",
            AccessibleName = DesktopText.Get("Details_FindingsName"),
            AccessibleRole = AccessibleRole.List,
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            HideSelection = false,
            HeaderStyle = ColumnHeaderStyle.Nonclickable,
            ShowItemToolTips = true,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Theme.Window,
            ForeColor = Theme.Text,
            Margin = Padding.Empty,
        };
        view.Columns.Add(new ColumnHeader { Name = "colSymbol", Text = string.Empty });
        view.Columns.Add(new ColumnHeader { Name = "colSeverity", Text = DesktopText.Get("Details_ColumnSeverity") });
        view.Columns.Add(new ColumnHeader { Name = "colPlace", Text = DesktopText.Get("Details_ColumnPlace") });
        view.Columns.Add(new ColumnHeader { Name = "colText", Text = DesktopText.Get("Details_ColumnText") });
        view.SizeChanged += (_, _) => FitFindingColumns();
        view.HandleCreated += (_, _) => FitFindingColumns();
        view.SelectedIndexChanged += (_, _) =>
        {
            var chosen = view.SelectedItems.Count > 0 ? view.SelectedItems[0].Tag as FindingView : null;
            findingText.Visible = chosen is not null;
            findingText.Text = chosen is null ? string.Empty : DesktopText.Format("Details_FindingFull", chosen.Code, chosen.Text);
        };
        view.ItemActivate += (_, _) =>
        {
            if (view.SelectedItems.Count > 0 && view.SelectedItems[0].Tag is FindingView finding)
            {
                Reveal(presenter.Jump(finding), activated: true);
            }
        };
        return view;
    }

    private void FitFindingColumns()
    {
        var symbol = LogicalToDeviceUnits(4 * Spacing.Unit);
        var severity = LogicalToDeviceUnits(9 * Spacing.Unit);
        var place = LogicalToDeviceUnits(24 * Spacing.Unit);
        findings.Columns[0].Width = symbol;
        findings.Columns[1].Width = severity;
        findings.Columns[2].Width = place;
        findings.Columns[3].Width = Math.Max(LogicalToDeviceUnits(12 * Spacing.Unit), findings.ClientSize.Width - symbol - severity - place);
    }

    // Shows the place in the PDF; a value without a mark is said so in the note instead of failing silently.
    private void Reveal(IReadOnlyList<string> paths, bool activated = false)
    {
        if (paths.Count == 0 || RevealInPdf is null)
        {
            return;
        }

        if (!RevealInPdf(paths, activated))
        {
            presenter.NoMarkFound();
        }
    }

    private static Color ColourOf(FieldView field) => field.Finding switch
    {
        FindingLevel.Error => Theme.StatusMissing,
        FindingLevel.Warning => Theme.StatusCheck,
        _ => field.IsMissing ? Theme.TextMuted : Theme.Text,
    };

    private void ShowState()
    {
        if (disposed || updating)
        {
            return;
        }

        updating = true;
        try
        {
            var state = presenter.State;
            AccessibleName = state.AccessibleName.Length > 0 ? state.AccessibleName : DesktopText.Get("Details_PanelName");
            body.Visible = state.HasInvoice;
            message.Visible = !state.HasInvoice;
            message.Text = state.MessageIsProblem ? DesktopText.Format("Details_NoteLine", DesktopText.Get("Symbol_Problem"), state.Message) : state.Message;
            message.AccessibleName = state.Message.Length > 0 ? state.Message : DesktopText.Get("Details_PanelName");
            message.ForeColor = state.MessageIsProblem ? Theme.Text : Theme.TextMuted;
            if (!state.HasInvoice)
            {
                return;
            }

            title.Text = state.Title;
            title.AccessibleName = state.Title;
            itemsHeading.Text = state.ItemsHeading;
            itemsSummary.Text = state.ItemsSummary;
            itemsSummary.AccessibleName = state.ItemsSummary.Length > 0 ? state.ItemsSummary : DesktopText.Get("Details_ItemsName");
            ShowPicker(state);
            ShowHeader(state);
            ShowItems(state);
            ShowFindings(state);
            FitHeights();
            note.Visible = state.Note.Length > 0;
            note.Text = state.Note.Length > 0 ? DesktopText.Format("Details_NoteLine", DesktopText.Get("Symbol_Problem"), state.Note) : string.Empty;
            note.AccessibleName = state.Note.Length > 0 ? state.Note : DesktopText.Get("Details_FindingsName");
        }
        finally
        {
            updating = false;
        }
    }

    private void ShowPicker(DetailsState state)
    {
        var several = state.InvoiceChoices.Count > 1;
        pickerLabel.Visible = several;
        picker.Visible = several;
        if (!several)
        {
            return;
        }

        if (!picker.Items.Cast<string>().SequenceEqual(state.InvoiceChoices))
        {
            picker.Items.Clear();
            picker.Items.AddRange([.. state.InvoiceChoices]);
        }

        picker.SelectedIndex = state.InvoiceIndex;
    }

    private void ShowHeader(DetailsState state)
    {
        if (!ReferenceEquals(shownHeader, state.Header))
        {
            shownHeader = state.Header;
            var rows = (state.Header.Count + HeaderPairs - 1) / HeaderPairs;
            headerCells = new FieldView?[rows, HeaderPairs];
            header.Rows.Clear();
            for (var row = 0; row < rows; row++)
            {
                var cells = new object[3 * HeaderPairs];
                for (var pair = 0; pair < HeaderPairs; pair++)
                {
                    var index = (row * HeaderPairs) + pair;
                    var field = index < state.Header.Count ? state.Header[index] : null;
                    headerCells[row, pair] = field;
                    cells[3 * pair] = field?.Symbol ?? string.Empty;
                    cells[(3 * pair) + 1] = field?.Label ?? string.Empty;
                    cells[(3 * pair) + 2] = field?.Value ?? string.Empty;
                }

                header.Rows.Add(cells);
            }
        }

        // A click on the name selects the value too; the cell stays where the user clicked as long as it is the same value.
        if (header.CurrentCell is { } current && HeaderField(current.RowIndex, current.ColumnIndex)?.Path == state.SelectedField)
        {
            return;
        }

        DataGridViewCell? wanted = null;
        for (var row = 0; row < headerCells.GetLength(0) && wanted is null; row++)
        {
            for (var pair = 0; pair < HeaderPairs; pair++)
            {
                if (state.SelectedField is not null && headerCells[row, pair]?.Path == state.SelectedField)
                {
                    wanted = header.Rows[row].Cells[(3 * pair) + 2];
                    break;
                }
            }
        }

        header.CurrentCell = wanted;
        if (wanted is null)
        {
            header.ClearSelection();
        }
    }

    private void ShowItems(DetailsState state)
    {
        if (!ReferenceEquals(shownItems, state.Items) || !shownColumns.SequenceEqual(state.ItemColumns))
        {
            shownItems = state.Items;
            if (!shownColumns.SequenceEqual(state.ItemColumns))
            {
                shownColumns = state.ItemColumns;
                items.Columns.Clear();
                foreach (var (name, index) in state.ItemColumns.Select((name, index) => (name, index)))
                {
                    var column = new DataGridViewTextBoxColumn
                    {
                        Name = "item" + index.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        HeaderText = name,
                        SortMode = DataGridViewColumnSortMode.NotSortable,
                        AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                        MinimumWidth = LogicalToDeviceUnits(ColumnMinimum[index] * Spacing.Unit),
                        FillWeight = ColumnWeight[index],
                    };
                    if (index is 3 or 4 or 5 or 6)
                    {
                        column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                        column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
                    }

                    items.Columns.Add(column);
                }
            }

            items.Rows.Clear();
            if (items.ColumnCount > 0)
            {
                items.FirstDisplayedScrollingColumnIndex = 0;
            }

            foreach (var row in state.Items)
            {
                items.Rows.Add([.. row.Cells.Select(cell => (object)cell.CellText)]);
            }
        }

        var wanted = state.SelectedField;
        DataGridViewCell? current = null;
        if (wanted is not null)
        {
            for (var row = 0; row < shownItems.Count && current is null; row++)
            {
                var column = shownItems[row].Cells.ToList().FindIndex(field => field.Path == wanted);
                if (column >= 0 && row < items.RowCount)
                {
                    current = items.Rows[row].Cells[column];
                }
            }
        }

        if (items.CurrentCell != current)
        {
            items.CurrentCell = current;
        }

        items.Invalidate();
    }

    private void ShowFindings(DetailsState state)
    {
        findingsSummary.Text = state.FindingsSummary;
        findingsSummary.AccessibleName = state.FindingsSummary;
        hint.Visible = state.Findings.Count > 0;
        if (shownFindings.SequenceEqual(state.Findings))
        {
            return;
        }

        shownFindings = state.Findings;
        findings.BeginUpdate();
        findings.Items.Clear();
        foreach (var finding in state.Findings)
        {
            var colour = finding.Severity switch
            {
                FindingLevel.Error => Theme.StatusMissing,
                FindingLevel.Warning => Theme.StatusCheck,
                _ => Theme.TextMuted,
            };
            var item = new ListViewItem(finding.Symbol)
            {
                UseItemStyleForSubItems = false,
                ToolTipText = finding.Code + ": " + finding.Text,
                Tag = finding,
            };
            item.SubItems[0].ForeColor = colour;
            item.SubItems.Add(new ListViewItem.ListViewSubItem(item, finding.Word) { ForeColor = colour });
            item.SubItems.Add(new ListViewItem.ListViewSubItem(item, finding.Place) { ForeColor = Theme.Text });
            item.SubItems.Add(new ListViewItem.ListViewSubItem(item, finding.Text) { ForeColor = Theme.Text });
            findings.Items.Add(item);
        }

        findings.EndUpdate();
    }
}
