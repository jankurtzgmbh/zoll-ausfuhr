using System.ComponentModel;
using ZollAusfuhr.Desktop.Presentation.Details;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop.Details;

/// <summary>
/// The data panel right of the PDF (plan D5): the header values and the items of the selected invoice, below them the findings. A value with a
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
    private readonly TabControl tabs;
    private readonly TabPage headerPage;
    private readonly TabPage itemsPage;
    private readonly ListView header;
    private readonly DataGridView items;
    private readonly Label findingsSummary;
    private readonly Label hint;
    private readonly ListView findings;
    private readonly Label note;
    private readonly Label findingText;
    private IReadOnlyList<FieldView> shownHeader = [];
    private IReadOnlyList<ItemRowView> shownItems = [];
    private IReadOnlyList<FindingView> shownFindings = [];
    private IReadOnlyList<string> shownColumns = [];
    // Minimum (in units) and share of the item columns: all of them fill the width, so that nothing has to be scrolled sideways.
    private static readonly int[] ColumnMinimum = [4, 7, 12, 7, 10, 9, 8, 9, 7, 5];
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

        pickerLabel = new Label
        {
            Name = "detailsPickerLabel",
            Text = DesktopText.Get("Details_InvoicePicker"),
            AccessibleName = DesktopText.Get("Details_InvoicePicker"),
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 0, Spacing.Small, 0),
        };
        picker = new ComboBox
        {
            Name = "detailsInvoicePicker",
            AccessibleName = DesktopText.Get("Details_InvoicePicker"),
            DropDownStyle = ComboBoxStyle.DropDownList,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
        };
        picker.SelectedIndexChanged += (_, _) =>
        {
            if (!updating && picker.SelectedIndex >= 0)
            {
                presenter.SelectInvoice(picker.SelectedIndex);
            }
        };

        header = BuildHeaderList();
        items = BuildItemGrid();
        headerPage = new TabPage(DesktopText.Get("Details_TabHeader")) { Name = "detailsHeaderPage", AccessibleName = DesktopText.Get("Details_HeaderName"), Padding = Padding.Empty, BackColor = Theme.Window };
        headerPage.Controls.Add(header);
        itemsPage = new TabPage(DesktopText.Get("Details_TabItems")) { Name = "detailsItemsPage", AccessibleName = DesktopText.Get("Details_ItemsName"), Padding = Padding.Empty, BackColor = Theme.Window };
        itemsPage.Controls.Add(items);
        tabs = new TabControl
        {
            Padding = new Point(Spacing.Medium, Spacing.Small),
            Name = "detailsTabs",
            AccessibleName = DesktopText.Get("Details_PanelName"),
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
        };
        tabs.TabPages.Add(headerPage);
        tabs.TabPages.Add(itemsPage);
        tabs.SelectedIndexChanged += (_, _) =>
        {
            if (!updating)
            {
                presenter.ShowTab(tabs.SelectedIndex == 1 ? DetailsTab.Items : DetailsTab.Header);
            }
        };

        findingsSummary = new Label
        {
            Name = "detailsFindingsSummary",
            AccessibleName = DesktopText.Get("Details_FindingsName"),
            AutoSize = true,
            Font = Theme.BodyStrong,
            ForeColor = Theme.Text,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, Spacing.Small, Spacing.Medium, Spacing.Half),
        };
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
        findings = BuildFindingList();
        note = new Label
        {
            Name = "detailsNote",
            AccessibleName = DesktopText.Get("Details_FindingsName"),
            ForeColor = Theme.Text,
            AutoSize = true,
            MaximumSize = new Size(0, 0),
            Dock = DockStyle.Fill,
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

        // Top: picker and tabs; bottom: the findings. The splitter lets the user give one of them more room.
        var upper = new TableLayoutPanel
        {
            Name = "detailsUpper",
            AccessibleName = DesktopText.Get("Details_PanelName"),
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Margin = Padding.Empty,
            Padding = new Padding(0, 0, 0, Spacing.Half),
        };
        upper.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        upper.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        upper.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        upper.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        upper.Controls.Add(pickerLabel, 0, 0);
        upper.Controls.Add(picker, 1, 0);
        upper.Controls.Add(tabs, 0, 1);
        upper.SetColumnSpan(tabs, 2);
        var lowerHead = new TableLayoutPanel
        {
            Name = "detailsFindingsHead",
            AccessibleName = DesktopText.Get("Details_FindingsName"),
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty,
        };
        lowerHead.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        lowerHead.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        lowerHead.Controls.Add(findingsSummary, 0, 0);
        lowerHead.Controls.Add(hint, 1, 0);
        var lower = new TableLayoutPanel
        {
            Name = "detailsLower",
            AccessibleName = DesktopText.Get("Details_FindingsName"),
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Margin = Padding.Empty,
        };
        lower.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        lower.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        lower.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        lower.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        lower.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        lower.RowCount = 4;
        lower.Controls.Add(lowerHead, 0, 0);
        lower.Controls.Add(findings, 0, 1);
        lower.Controls.Add(findingText, 0, 2);
        lower.Controls.Add(note, 0, 3);
        lower.SizeChanged += (_, _) => findingText.MaximumSize = new Size(Math.Max(lower.ClientSize.Width, 1), 0);
        var split = new SplitContainer
        {
            Name = "detailsSplit",
            AccessibleName = DesktopText.Get("Details_PanelName"),
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            FixedPanel = FixedPanel.None,
            Margin = Padding.Empty,
        };
        split.Panel1.AccessibleName = DesktopText.Get("Details_HeaderName");
        split.Panel2.AccessibleName = DesktopText.Get("Details_FindingsName");
        split.Panel1.Controls.Add(upper);
        split.Panel2.Controls.Add(lower);
        split.HandleCreated += (_, _) => PlaceSplitter(split);
        split.SizeChanged += (_, _) => PlaceSplitter(split);
        body = new TableLayoutPanel { Name = "detailsBody", AccessibleName = DesktopText.Get("Details_PanelName"), Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 1, Margin = Padding.Empty };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        body.Controls.Add(split, 0, 0);

        var stage = new Panel { Name = "detailsStage", AccessibleName = DesktopText.Get("Details_PanelName"), Dock = DockStyle.Fill, Margin = Padding.Empty };
        stage.Controls.Add(body);
        stage.Controls.Add(message);
        Controls.Add(stage);

        presenter.Changed += (_, _) => ShowState();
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

    /// <summary>Gets the values of the header as the list shows them.</summary>
    internal ListView HeaderList => header;

    /// <summary>Gets the items as the grid shows them.</summary>
    internal DataGridView ItemGrid => items;

    /// <summary>Gets the findings as the list shows them.</summary>
    internal ListView FindingList => findings;

    /// <summary>Gets the tabs with the header and the items.</summary>
    internal TabControl Tabs => tabs;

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

    // Splitter: the data get the larger part, the findings about a third; kept when the window is resized by Windows' own rules.
    private void PlaceSplitter(SplitContainer split)
    {
        var minimum = LogicalToDeviceUnits(12 * Spacing.Unit);
        var splitter = LogicalToDeviceUnits(Spacing.Half);
        if (split.Height < (2 * minimum) + splitter || split.Tag is true)
        {
            return;
        }

        split.SplitterWidth = splitter;
        split.Panel1MinSize = minimum;
        split.Panel2MinSize = minimum;
        split.SplitterDistance = Math.Clamp(split.Height * 3 / 5, minimum, split.Height - minimum - splitter);
        split.Tag = true;
    }

    private ListView BuildHeaderList()
    {
        var view = new ListView
        {
            Name = "detailsHeaderList",
            AccessibleName = DesktopText.Get("Details_HeaderName"),
            AccessibleRole = AccessibleRole.List,
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            HideSelection = false,
            HeaderStyle = ColumnHeaderStyle.Nonclickable,
            ShowItemToolTips = true,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Window,
            ForeColor = Theme.Text,
            Margin = Padding.Empty,
        };
        view.Columns.Add(new ColumnHeader { Name = "colSymbol", Text = string.Empty });
        view.Columns.Add(new ColumnHeader { Name = "colField", Text = DesktopText.Get("Details_ColumnField") });
        view.Columns.Add(new ColumnHeader { Name = "colValue", Text = DesktopText.Get("Details_ColumnValue") });
        view.SizeChanged += (_, _) => FitHeaderColumns();
        view.HandleCreated += (_, _) => FitHeaderColumns();
        view.SelectedIndexChanged += (_, _) =>
        {
            if (!updating && view.SelectedItems.Count > 0 && view.SelectedItems[0].Tag is FieldView field)
            {
                Reveal(presenter.SelectField(field.Path));
            }
        };
        return view;
    }

    private void FitHeaderColumns()
    {
        var symbol = LogicalToDeviceUnits(4 * Spacing.Unit);
        var field = LogicalToDeviceUnits(22 * Spacing.Unit);
        header.Columns[0].Width = symbol;
        header.Columns[1].Width = field;
        header.Columns[2].Width = Math.Max(LogicalToDeviceUnits(10 * Spacing.Unit), header.ClientSize.Width - symbol - field);
    }

    private DataGridView BuildItemGrid()
    {
        var grid = new DataGridView
        {
            Name = "detailsItemGrid",
            AccessibleName = DesktopText.Get("Details_ItemsName"),
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            ReadOnly = true,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            RowHeadersVisible = false,
            EnableHeadersVisualStyles = false,
            BackgroundColor = Theme.Window,
            GridColor = Theme.Border,
            BorderStyle = BorderStyle.None,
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
            inner.AccessibleName = DesktopText.Get("Details_ItemsName");
        }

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

            ShowPicker(state);
            ShowHeader(state);
            ShowItems(state);
            ShowFindings(state);
            tabs.SelectedIndex = state.Tab == DetailsTab.Items ? 1 : 0;
            itemsPage.Text = state.ItemsTabText;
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
            header.BeginUpdate();
            header.Items.Clear();
            foreach (var field in state.Header)
            {
                var item = new ListViewItem(field.Symbol) { UseItemStyleForSubItems = false, ToolTipText = field.ToolTip.Length > 0 ? field.ToolTip : field.Value, Tag = field };
                item.SubItems[0].ForeColor = ColourOf(field);
                item.SubItems.Add(new ListViewItem.ListViewSubItem(item, field.Label) { ForeColor = Theme.TextMuted });
                item.SubItems.Add(new ListViewItem.ListViewSubItem(item, field.Value) { ForeColor = field.IsMissing ? Theme.TextMuted : Theme.Text });
                header.Items.Add(item);
            }

            header.EndUpdate();
        }

        var current = header.SelectedItems.Count > 0 ? (header.SelectedItems[0].Tag as FieldView)?.Path : null;
        if (current == state.SelectedField)
        {
            return;
        }

        var selected = header.Items.Cast<ListViewItem>().FirstOrDefault(item => item.Tag is FieldView field && field.Path == state.SelectedField);
        header.SelectedItems.Clear();
        if (selected is not null)
        {
            selected.Selected = true;
            selected.EnsureVisible();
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
