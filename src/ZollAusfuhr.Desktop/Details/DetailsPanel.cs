using System.ComponentModel;
using ZollAusfuhr.Desktop.Presentation.Details;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop.Details;

/// <summary>
/// The data panel right of the PDF (plan D5), laid out like a normal Windows form: a frame „Kopfdaten“ with name and value of the header,
/// two in each row like the window of 1.0.3, below it a frame with the items and their sums, at the bottom a frame with the findings, all at
/// once without tabs. A value with a finding carries the symbol of the finding (never colour alone); a click on a value or a double click on
/// a finding shows its place in the PDF. It only lays out <see cref="DetailsState"/>; <see cref="DetailsPresenter"/> decides what is shown.
/// </summary>
internal sealed class DetailsPanel : UserControl
{
    // Minimum (in units) and share of the item columns: all of them fill the width, so that nothing has to be scrolled sideways.
    private static readonly int[] ColumnMinimum = [4, 5, 8, 6, 8, 7, 7, 8, 6, 5];
    private static readonly float[] ColumnWeight = [4, 10, 26, 10, 14, 11, 10, 12, 8, 6];

    private readonly DetailsPresenter presenter = new();
    private readonly ToolTip toolTip = new();
    private readonly Label message;
    private readonly TableLayoutPanel body;
    private readonly TableLayoutPanel pickerRow;
    private readonly ComboBox picker;
    private readonly GroupBox headerGroup;
    private readonly TableLayoutPanel headerForm;
    private readonly List<TextBox> headerBoxes = [];
    private readonly GroupBox itemsGroup;
    private readonly Label itemsSummary;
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
    private bool updating;
    private bool disposed;

    public DetailsPanel()
    {
        SuspendLayout();
        Name = "detailsPanel";
        AccessibleName = DesktopText.Get("Details_PanelName");
        AccessibleRole = AccessibleRole.Grouping;
        BackColor = Theme.Surface;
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

        // Only a document with several invoices shows the picker, above the frames.
        var pickerLabel = new Label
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
            Anchor = AnchorStyles.Left,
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
        pickerRow = new TableLayoutPanel
        {
            Name = "detailsPickerRow",
            AccessibleName = DesktopText.Get("Details_InvoicePicker"),
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, Spacing.Small),
            Visible = false,
        };
        pickerRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        pickerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        pickerRow.Controls.Add(pickerLabel, 0, 0);
        pickerRow.Controls.Add(picker, 1, 0);

        // Kopfdaten: label and read-only field, two pairs in each row; the fields take what the labels leave.
        headerForm = new TableLayoutPanel
        {
            Name = "detailsHeaderForm",
            AccessibleName = DesktopText.Get("Details_HeaderName"),
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 4,
            RowCount = 1,
            Margin = Padding.Empty,
        };
        headerForm.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        headerForm.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        headerForm.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        headerForm.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        headerGroup = Frame("detailsHeaderGroup", DesktopText.Get("Details_HeaderName"));
        headerGroup.AutoSize = true;
        headerGroup.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        headerGroup.Controls.Add(headerForm);

        // Positionen: the table, its sums below it.
        items = BuildItemGrid();
        itemsSummary = new Label
        {
            Name = "detailsItemsSummary",
            AccessibleName = DesktopText.Get("Details_ItemsName"),
            AutoSize = true,
            Dock = DockStyle.Bottom,
            ForeColor = Theme.Text,
            Padding = new Padding(0, Spacing.Half, 0, 0),
            Margin = Padding.Empty,
        };
        itemsGroup = Frame("detailsItemsGroup", DesktopText.Get("Details_ItemsName"));
        itemsGroup.Text = DesktopText.Get("Details_ItemsGroup");
        itemsGroup.Controls.Add(items);
        itemsGroup.Controls.Add(itemsSummary);

        // Prüfung: the summary, the list of findings and below it the whole text of the finding selected.
        findingsSummary = new Label
        {
            Name = "detailsFindingsSummary",
            AccessibleName = DesktopText.Get("Details_FindingsName"),
            AutoSize = true,
            Font = Theme.BodyStrong,
            ForeColor = Theme.Text,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 0, Spacing.Medium, Spacing.Half),
        };
        hint = new Label
        {
            Name = "detailsFindingsHint",
            Text = DesktopText.Get("Details_FindingsHint"),
            AccessibleName = DesktopText.Get("Details_FindingsHint"),
            AutoSize = true,
            ForeColor = Theme.TextMuted,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 0, 0, Spacing.Half),
        };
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
        var findingsLayout = new TableLayoutPanel
        {
            Name = "detailsFindingsLayout",
            AccessibleName = DesktopText.Get("Details_FindingsName"),
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 4,
            Margin = Padding.Empty,
        };
        findingsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        findingsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        for (var row = 0; row < 4; row++)
        {
            findingsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        findingsLayout.Controls.Add(findingsSummary, 0, 0);
        findingsLayout.Controls.Add(hint, 1, 0);
        findingsLayout.Controls.Add(findings, 0, 1);
        findingsLayout.SetColumnSpan(findings, 2);
        findingsLayout.Controls.Add(findingText, 0, 2);
        findingsLayout.SetColumnSpan(findingText, 2);
        findingsLayout.Controls.Add(note, 0, 3);
        findingsLayout.SetColumnSpan(note, 2);
        var findingsGroup = Frame("detailsFindingsGroup", DesktopText.Get("Details_FindingsName"));
        findingsGroup.Text = DesktopText.Get("Details_FindingsGroup");
        findingsGroup.AutoSize = true;
        findingsGroup.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        findingsGroup.Controls.Add(findingsLayout);
        findingsLayout.SizeChanged += (_, _) =>
        {
            var width = Math.Max(findingsLayout.ClientSize.Width, 1);
            findingText.MaximumSize = new Size(width, 0);
            note.MaximumSize = new Size(width, 0);
        };

        // From top to bottom: picker, header, items, findings. Header and findings take the height they need; the items get the rest, so
        // that a long invoice scrolls only in its table.
        body = new TableLayoutPanel
        {
            Name = "detailsBody",
            AccessibleName = DesktopText.Get("Details_PanelName"),
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Margin = Padding.Empty,
        };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.Controls.Add(pickerRow, 0, 0);
        body.Controls.Add(headerGroup, 0, 1);
        body.Controls.Add(itemsGroup, 0, 2);
        body.Controls.Add(findingsGroup, 0, 3);

        var stage = new Panel { Name = "detailsStage", AccessibleName = DesktopText.Get("Details_PanelName"), Dock = DockStyle.Fill, Margin = Padding.Empty };
        stage.Controls.Add(body);
        stage.Controls.Add(message);
        Controls.Add(stage);

        presenter.Changed += (_, _) => ShowState();
        DpiChangedAfterParent += (_, _) => FitFindingHeight();
        ShowState();
        ResumeLayout(performLayout: true);
    }

    /// <summary>
    /// Asks the PDF view to show the place of a value. It gets the paths whose marks may show it, best first, and whether the user asked for the
    /// jump (a double click on a finding) or only selected a value; it answers whether a mark was found. Without a handler the panel does not touch the PDF.
    /// </summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<IReadOnlyList<string>, bool, bool>? RevealInPdf { get; set; }

    /// <summary>Gets the presenter behind the panel.</summary>
    internal DetailsPresenter Presenter => presenter;

    /// <summary>Gets the fields of the header in the order of the values, two in each row of the form.</summary>
    internal IReadOnlyList<TextBox> HeaderFields => headerBoxes;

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

    // A frame with a title, like the group boxes of other Windows programs.
    private static GroupBox Frame(string name, string accessibleName) => new()
    {
        Name = name,
        AccessibleName = accessibleName,
        Dock = DockStyle.Fill,
        BackColor = Theme.Surface,
        ForeColor = Theme.Text,
        Margin = new Padding(0, 0, 0, Spacing.Small),
        Padding = new Padding(Spacing.Small, Spacing.Half, Spacing.Small, Spacing.Small),
    };

    // The grids of the panel look like the tables of other Windows programs: grid lines, the column heads of Windows, read only, one cell
    // selected at a time, Tab leaves the grid.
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
            ReadOnly = true,
            MultiSelect = false,
            StandardTab = true,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            RowHeadersVisible = false,
            EnableHeadersVisualStyles = true,
            BackgroundColor = Theme.Window,
            GridColor = Theme.Border,
            BorderStyle = BorderStyle.FixedSingle,
            CellBorderStyle = DataGridViewCellBorderStyle.Single,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
            ShowCellToolTips = true,
            Margin = Padding.Empty,
        };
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

    // The findings list shows up to a few findings and scrolls for more. Heights in pixels of the current DPI, so they are set again when it changes.
    private void FitFindingHeight()
    {
        var shown = Math.Clamp(findings.Items.Count, 1, FindingRowsShown);
        var line = findings.Font.Height + LogicalToDeviceUnits(Spacing.Half);
        var top = line;
        if (findings.IsHandleCreated && findings.Items.Count > 0)
        {
            // The real height of a line and of the column heads, as Windows draws them at this DPI.
            var first = findings.GetItemRect(0);
            line = Math.Max(line, first.Height);
            top = Math.Max(top, first.Top);
        }

        findings.Visible = findings.Items.Count > 0;
        findings.Height = top + (shown * line) + LogicalToDeviceUnits(Spacing.Half);
    }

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
            Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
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
        view.HandleCreated += (_, _) =>
        {
            FitFindingColumns();
            FitFindingHeight();
        };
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
        // Room for a vertical scroll bar is kept, so that one never brings a horizontal one with it.
        var rest = findings.ClientSize.Width - symbol - severity - place - SystemInformation.VerticalScrollBarWidth;
        findings.Columns[3].Width = Math.Max(LogicalToDeviceUnits(12 * Spacing.Unit), rest);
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

            headerGroup.Text = DesktopText.Format("Details_HeaderGroup", state.Title);
            itemsGroup.Text = state.ItemsHeading;
            itemsSummary.Text = state.ItemsSummary;
            itemsSummary.Visible = state.ItemsSummary.Length > 0;
            itemsSummary.AccessibleName = state.ItemsSummary.Length > 0 ? state.ItemsSummary : DesktopText.Get("Details_ItemsName");
            ShowPicker(state);
            ShowHeader(state);
            ShowItems(state);
            ShowFindings(state);
            FitFindingHeight();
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
        pickerRow.Visible = several;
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

    // The header as a form: name and value, two of them in each row, like the window of 1.0.3. The fields are made again only when the names
    // change (another kind of document); otherwise only their values are set.
    private void ShowHeader(DetailsState state)
    {
        if (!ReferenceEquals(shownHeader, state.Header))
        {
            var sameNames = shownHeader.Select(field => field.Path).SequenceEqual(state.Header.Select(field => field.Path));
            shownHeader = state.Header;
            if (!sameNames)
            {
                BuildHeaderFields(state.Header);
            }

            for (var index = 0; index < state.Header.Count; index++)
            {
                var field = state.Header[index];
                var box = headerBoxes[index];
                box.Tag = field;
                box.Text = field.Symbol.Length > 0 ? field.Symbol + " " + field.Value : field.Value;
                box.AccessibleName = field.Label + ": " + box.Text;
                box.ForeColor = ColourOf(field);
                toolTip.SetToolTip(box, field.ToolTip.Length > 0 ? field.Value + Environment.NewLine + field.ToolTip : field.Value);
            }
        }

        // The value selected (in the form, the PDF or by a finding) is shown in the colour of a selection; the focus stays where it is.
        foreach (var box in headerBoxes)
        {
            box.BackColor = box.Tag is FieldView field && field.Path == state.SelectedField ? Theme.SelectionFill : Theme.ReadOnlyField;
        }
    }

    private void BuildHeaderFields(IReadOnlyList<FieldView> fields)
    {
        headerForm.SuspendLayout();
        foreach (Control control in headerForm.Controls.Cast<Control>().ToList())
        {
            headerForm.Controls.Remove(control);
            control.Dispose();
        }

        headerBoxes.Clear();
        headerForm.RowStyles.Clear();

        // Short values two in a row; addresses and the preference statement take a row of their own over the whole width, so that they
        // are not cut (the statement in two lines).
        var places = new List<(int Row, int Column, bool Wide)>(fields.Count);
        var row = 0;
        var column = 0;
        foreach (var field in fields)
        {
            var wide = IsWide(field.Path);
            if (wide && column > 0)
            {
                row++;
                column = 0;
            }

            places.Add((row, column, wide));
            if (wide || column > 0)
            {
                row++;
                column = 0;
            }
            else
            {
                column = 2;
            }
        }

        var rows = column > 0 ? row + 1 : row;
        headerForm.RowCount = Math.Max(rows, 1);
        for (var line = 0; line < headerForm.RowCount; line++)
        {
            headerForm.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        for (var index = 0; index < fields.Count; index++)
        {
            var field = fields[index];
            var (fieldRow, fieldColumn, wideField) = places[index];
            var label = new Label
            {
                Name = "headerLabel" + index.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Text = field.Label,
                AccessibleName = field.Label,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                ForeColor = Theme.Text,
                Margin = new Padding(fieldColumn == 0 ? 0 : Spacing.Medium, Spacing.Half, Spacing.Small, Spacing.Half),
            };
            var box = new TextBox
            {
                Name = "headerValue" + index.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ReadOnly = true,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Theme.ReadOnlyField,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, Spacing.Half, 0, Spacing.Half),
                AccessibleName = field.Label,
            };
            if (field.Path.EndsWith("." + PreferenceStatement, StringComparison.Ordinal))
            {
                box.Multiline = true;
                box.WordWrap = true;
                box.ScrollBars = ScrollBars.Vertical;
                box.Height = (3 * box.Font.Height) + LogicalToDeviceUnits(Spacing.Small);
                label.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            }

            box.Enter += (_, _) => SelectHeaderField(box);
            box.Click += (_, _) => SelectHeaderField(box);
            headerForm.Controls.Add(label, fieldColumn, fieldRow);
            headerForm.Controls.Add(box, fieldColumn + 1, fieldRow);
            if (wideField)
            {
                headerForm.SetColumnSpan(box, 3);
            }

            headerBoxes.Add(box);
        }

        headerForm.ResumeLayout(performLayout: true);
    }

    private const string PreferenceStatement = "preferenceStatement";

    private static bool IsWide(string path) =>
        path.EndsWith(".importer", StringComparison.Ordinal) || path.EndsWith(".deliveryAddress", StringComparison.Ordinal)
        || path.EndsWith("." + PreferenceStatement, StringComparison.Ordinal);

    private void SelectHeaderField(TextBox box)
    {
        if (!updating && box.Tag is FieldView field && presenter.State.SelectedField != field.Path)
        {
            Reveal(presenter.SelectField(field.Path));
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
