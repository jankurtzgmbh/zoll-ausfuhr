using System.Diagnostics;
using ZollAusfuhr.Desktop.Presentation.History;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop;

/// <summary>
/// The window „Verlauf“ (plan D10): every declaration of the export log of the tenant with its state, a search by invoice number, delivery
/// note, country, user or file name, a filter by state and period, the details of the chosen declaration, and its files (open the folder,
/// open the corrected invoice). The logic is in <see cref="HistoryPresenter"/>; the form only shows it.
/// </summary>
internal sealed class HistoryForm : Form
{
    private const int PreferredWidth = 120 * Spacing.Unit;
    private const int PreferredHeight = 75 * Spacing.Unit;

    private readonly HistoryPresenter presenter;
    private readonly CancellationTokenSource closing = new();
    private readonly Label intro;
    private readonly Label overview;
    private readonly Label matching;
    private readonly Label logNotice;
    private readonly Label notice;
    private readonly TextBox search;
    private readonly ComboBox state;
    private readonly DateTimePicker fromDay;
    private readonly DateTimePicker untilDay;
    private readonly Button clearFilters;
    private readonly ListView list;
    private readonly TextBox details;
    private readonly Button openFolder;
    private readonly Button openInvoice;
    private readonly Button clearOpen;
    private readonly Button notImported;
    private readonly Button refresh;
    private readonly Button close;
    // The list is virtual: only the lines on screen are made, so a log with many thousands of declarations opens and filters at once.
    private readonly Dictionary<int, ListViewItem> items = [];
    private IReadOnlyList<HistoryRow> listed = [];
    private bool rebuilding;
    private bool disposed;

    /// <param name="presenter">The logic of the window.</param>
    public HistoryForm(HistoryPresenter presenter)
    {
        ArgumentNullException.ThrowIfNull(presenter);
        this.presenter = presenter;
        var title = DesktopText.Get("History_Title");
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Name = "historyDialog";
        Text = title;
        AccessibleName = title;
        Font = Theme.Body;
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
        MinimizeBox = false;
        MaximizeBox = true;
        ShowInTaskbar = false;
        KeyPreview = true;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        this.FitToScreen(new Size(PreferredWidth, PreferredHeight), new Size(90 * Spacing.Unit, 55 * Spacing.Unit));

        intro = new Label
        {
            Name = "historyIntro",
            Text = DesktopText.Get("History_Intro"),
            AccessibleName = DesktopText.Get("History_Intro"),
            AutoSize = true,
            Dock = DockStyle.Top,
            Padding = new Padding(Spacing.Small),
        };
        overview = new Label { Name = "historyOverview", AccessibleName = title, AutoSize = true, Dock = DockStyle.Top, Font = Theme.BodyStrong, Padding = new Padding(Spacing.Small, 0, Spacing.Small, Spacing.Half) };
        matching = new Label { Name = "historyMatching", AccessibleName = title, AutoSize = true, Dock = DockStyle.Top, ForeColor = Theme.TextMuted, Padding = new Padding(Spacing.Small, Spacing.Half, Spacing.Small, Spacing.Half) };

        search = new TextBox { Name = "historySearch", AccessibleName = DesktopText.Get("History_Search"), Width = 20 * Spacing.Unit, Text = presenter.Search };
        search.TextChanged += (_, _) =>
        {
            if (!rebuilding)
            {
                presenter.SetSearch(search.Text);
                ShowList();
            }
        };
        state = new ComboBox { Name = "historyState", AccessibleName = DesktopText.Get("History_StateFilter"), DropDownStyle = ComboBoxStyle.DropDownList, Width = 13 * Spacing.Unit };
        state.Items.Add(DesktopText.Get("History_StateAll"));
        foreach (var value in Enum.GetValues<HistoryState>())
        {
            state.Items.Add(ExportHistoryAdapter.StateText(value));
        }

        state.SelectedIndex = 0;
        state.SelectedIndexChanged += (_, _) =>
        {
            if (!rebuilding)
            {
                presenter.SetState(state.SelectedIndex <= 0 ? null : (HistoryState)(state.SelectedIndex - 1));
                ShowList();
            }
        };
        fromDay = Day("historyFrom", "History_From");
        untilDay = Day("historyUntil", "History_To");
        clearFilters = Button("clearHistoryFilters", "History_ClearFilters");
        clearFilters.Enabled = true;
        clearFilters.AutoSize = true;
        clearFilters.Click += (_, _) =>
        {
            presenter.ClearFilters();
            SyncFilters();
            ShowList();
        };
        var filters = new FlowLayoutPanel
        {
            Name = "historyFilters",
            AccessibleName = DesktopText.Get("History_Search"),
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            AutoSize = true,
            Dock = DockStyle.Top,
            Padding = new Padding(Spacing.Small, 0, Spacing.Small, 0),
        };
        filters.Controls.AddRange([
            FilterLabel("historySearchLabel", "History_Search"), search,
            FilterLabel("historyStateLabel", "History_StateFilter"), state,
            FilterLabel("historyFromLabel", "History_From"), fromDay,
            FilterLabel("historyUntilLabel", "History_To"), untilDay,
            clearFilters]);

        list = new ListView
        {
            Name = "historyList",
            AccessibleName = DesktopText.Get("History_ListName"),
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
            VirtualMode = true,
        };
        list.RetrieveVirtualItem += (_, e) => e.Item = ItemAt(e.ItemIndex);
        list.Columns.Add(new ColumnHeader { Name = "colWhen", Text = DesktopText.Get("History_ColWhen") });
        list.Columns.Add(new ColumnHeader { Name = "colUser", Text = DesktopText.Get("History_ColUser") });
        list.Columns.Add(new ColumnHeader { Name = "colInvoices", Text = DesktopText.Get("History_ColInvoices") });
        list.Columns.Add(new ColumnHeader { Name = "colDestination", Text = DesktopText.Get("History_ColDestination") });
        list.Columns.Add(new ColumnHeader { Name = "colValue", Text = DesktopText.Get("History_ColValue"), TextAlign = HorizontalAlignment.Right });
        list.Columns.Add(new ColumnHeader { Name = "colState", Text = DesktopText.Get("History_ColState") });
        list.KeepColumnsFitted(FitColumns);
        list.SelectedIndexChanged += async (_, _) => await ChooseAsync().ConfigureAwait(true);
        // A virtual list reports a choice that is taken away for several lines at once only here.
        list.VirtualItemsSelectionRangeChanged += async (_, _) => await ChooseAsync().ConfigureAwait(true);

        details = new TextBox
        {
            Name = "historyDetails",
            AccessibleName = DesktopText.Get("History_ListName"),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Bottom,
            Height = 20 * Spacing.Unit,
            BackColor = Theme.ReadOnlyField,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
        };
        logNotice = new Label { Name = "historyLogNotice", AccessibleName = title, AutoSize = true, Dock = DockStyle.Bottom, Padding = new Padding(Spacing.Small, Spacing.Half, Spacing.Small, 0) };
        notice = new Label { Name = "historyNotice", AccessibleName = title, AutoSize = true, Dock = DockStyle.Bottom, Font = Theme.BodyStrong, Padding = new Padding(Spacing.Small, Spacing.Half, Spacing.Small, 0) };

        openFolder = Button("openHistoryFolder", "History_OpenFolder");
        openFolder.Click += (_, _) => OpenFolder();
        openInvoice = Button("openHistoryInvoice", "History_OpenInvoice");
        openInvoice.Click += (_, _) => OpenInvoice();
        clearOpen = Button("clearOpenFromHistory", "Menu_OpenExports");
        clearOpen.Visible = false;
        clearOpen.Click += (_, _) =>
        {
            OpenExportsRequested = true;
            Close();
        };
        notImported = Button("markNotImported", "OpenExports_NotImported");
        notImported.Visible = false;
        notImported.Click += async (_, _) => await MarkNotImportedAsync().ConfigureAwait(true);
        refresh = Button("refreshHistory", "History_Refresh");
        refresh.Enabled = true;
        refresh.Click += async (_, _) => await LoadAsync().ConfigureAwait(true);
        close = Button("closeHistory", "History_Close");
        close.Enabled = true;
        close.DialogResult = DialogResult.Cancel;
        CancelButton = close;
        var buttons = new FlowLayoutPanel
        {
            Name = "historyButtons",
            AccessibleName = title,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Dock = DockStyle.Bottom,
            Padding = new Padding(Spacing.Small),
        };
        Theme.FillRowHeight(clearOpen, notImported);
        buttons.Controls.AddRange([close, refresh, notImported, clearOpen, openInvoice, openFolder]);
        // The buttons are laid out from the right, but Tab goes through them in reading order.
        openFolder.TabIndex = 0;
        openInvoice.TabIndex = 1;
        clearOpen.TabIndex = 2;
        notImported.TabIndex = 3;
        refresh.TabIndex = 4;
        close.TabIndex = 5;
        var listArea = new Panel { Name = "historyListArea", AccessibleName = title, Dock = DockStyle.Fill, Padding = new Padding(Spacing.Small, 0, Spacing.Small, 0) };
        listArea.Controls.Add(list);

        // The first docked control is the last one added: top to bottom the window reads intro, overview, filters, matching, list, details, notices, buttons.
        Controls.Add(listArea);
        Controls.Add(matching);
        Controls.Add(filters);
        Controls.Add(overview);
        Controls.Add(intro);
        Controls.Add(details);
        Controls.Add(notice);
        Controls.Add(logNotice);
        Controls.Add(buttons);
        listArea.BringToFront();
        filters.TabIndex = 0;
        listArea.TabIndex = 1;
        details.TabIndex = 2;
        buttons.TabIndex = 3;
        SizeChanged += (_, _) => Wrap();
        Shown += async (_, _) =>
        {
            Wrap();
            await LoadAsync().ConfigureAwait(true);
        };
        FormClosing += OnFormClosing;
        UpdateDetails();
        ResumeLayout(performLayout: true);
    }

    /// <summary>Gets a value indicating whether the user chose „Offene Exporte klären …“ for an open export.</summary>
    public bool OpenExportsRequested { get; private set; }

    /// <inheritdoc/>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.F5)
        {
            if (refresh.Enabled)
            {
                refresh.PerformClick();
            }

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
        }

        base.Dispose(disposing);
    }

    private static Button Button(string name, string textKey)
    {
        var button = new Button { Name = name, Text = DesktopText.Get(textKey), AccessibleName = DesktopText.Get(textKey), Enabled = false, AutoSize = true };
        Theme.StyleSecondary(button);
        return button;
    }

    private static Label FilterLabel(string name, string textKey) => new()
    {
        Name = name,
        Text = DesktopText.Get(textKey),
        AccessibleName = DesktopText.Get(textKey),
        AutoSize = true,
        Margin = new Padding(Spacing.Small, 6, Spacing.Half, 0),
    };

    private DateTimePicker Day(string name, string textKey)
    {
        var picker = new DateTimePicker
        {
            Name = name,
            AccessibleName = DesktopText.Get(textKey),
            Format = DateTimePickerFormat.Short,
            ShowCheckBox = true,
            Checked = false,
            Width = 13 * Spacing.Unit,
        };
        picker.ValueChanged += (_, _) => ApplyPeriod();
        return picker;
    }

    private void ApplyPeriod()
    {
        if (rebuilding)
        {
            return;
        }

        presenter.SetPeriod(
            fromDay.Checked ? DateOnly.FromDateTime(fromDay.Value) : null,
            untilDay.Checked ? DateOnly.FromDateTime(untilDay.Value) : null);
        ShowList();
    }

    // After the presenter cleared the search and the filters the controls show it again.
    private void SyncFilters()
    {
        rebuilding = true;
        try
        {
            search.Text = presenter.Search;
            state.SelectedIndex = 0;
            fromDay.Checked = false;
            untilDay.Checked = false;
        }
        finally
        {
            rebuilding = false;
        }
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        // An entry in the export log is being written: closing now would leave the user without the answer.
        if (presenter.IsMarking)
        {
            e.Cancel = true;
            return;
        }

        closing.Cancel();
    }

    private async Task MarkNotImportedAsync()
    {
        if (presenter.NotImportedConfirmation() is not { } confirmation || !ConfirmDialog.Ask(this, confirmation))
        {
            return;
        }

        // Nothing else can be chosen until the answer is there.
        list.Enabled = false;
        refresh.Enabled = false;
        close.Enabled = false;
        notImported.Enabled = false;
        try
        {
            _ = await presenter.MarkNotImportedAsync(closing.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        finally
        {
            if (!IsDisposed)
            {
                list.Enabled = true;
                refresh.Enabled = true;
                close.Enabled = true;
            }
        }

        // The log decides what holds now, also if nothing was entered (somebody else may have been faster).
        await LoadAsync().ConfigureAwait(true);
    }

    private async Task LoadAsync()
    {
        try
        {
            await presenter.LoadAsync(closing.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return;
        }
#pragma warning disable CA1031 // Whatever goes wrong with reading the log is shown in the window, not as a crash.
        catch (Exception)
#pragma warning restore CA1031
        {
            if (!IsDisposed)
            {
                overview.Text = DesktopText.Format("Export_ProblemLine", DesktopText.Get("Symbol_Problem"), DesktopText.Get("History_ReadFailed"));
                overview.AccessibleName = overview.Text;
                SetRows([]);
            }

            return;
        }

        if (!IsDisposed)
        {
            ShowList();
            UpdateDetails();
            await LookUpFilesAsync().ConfigureAwait(true);
        }
    }

    private async Task LookUpFilesAsync()
    {
        try
        {
            await presenter.LookUpFilesAsync(closing.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (!IsDisposed)
        {
            UpdateDetails();
        }
    }

    // Shows what the presenter has: the problem, or the list with the chosen row kept.
    private void ShowList()
    {
        if (presenter.Problem is { } problem)
        {
            overview.Text = DesktopText.Format("Export_ProblemLine", DesktopText.Get("Symbol_Problem"), problem);
            overview.AccessibleName = overview.Text;
            SetRows([]);
            matching.Text = string.Empty;
            UpdateDetails();
            return;
        }

        overview.Text = presenter.Overview;
        overview.AccessibleName = presenter.Overview.Length > 0 ? presenter.Overview : Text;
        matching.Text = presenter.Matching;
        matching.AccessibleName = presenter.Matching.Length > 0 ? presenter.Matching : Text;
        var chosen = presenter.Selected;
        rebuilding = true;
        try
        {
            list.BeginUpdate();
            SetRows(presenter.Rows);
            for (var index = 0; chosen is not null && index < listed.Count; index++)
            {
                if (ReferenceEquals(listed[index], chosen))
                {
                    list.SelectedIndices.Add(index);
                    ItemAt(index).Focused = true;
                    break;
                }
            }

            list.EndUpdate();
        }
        finally
        {
            rebuilding = false;
        }

        UpdateDetails();
    }

    private async Task ChooseAsync()
    {
        if (rebuilding)
        {
            return;
        }

        var index = list.SelectedIndices.Count > 0 ? list.SelectedIndices[0] : -1;
        var row = index >= 0 && index < listed.Count ? listed[index] : null;
        if (ReferenceEquals(row, presenter.Selected))
        {
            return;
        }

        presenter.Select(index);
        UpdateDetails();
        await LookUpFilesAsync().ConfigureAwait(true);
    }

    private ListViewItem ItemAt(int index)
    {
        if (items.TryGetValue(index, out var known))
        {
            return known;
        }

        var row = listed[index];
        var item = new ListViewItem(row.WhenText) { ToolTipText = row.Invoices, Tag = row };
        item.SubItems.Add(row.User);
        item.SubItems.Add(row.Invoices);
        item.SubItems.Add(row.Destination);
        item.SubItems.Add(row.ValueText);
        item.SubItems.Add(row.StateText);
        items[index] = item;
        return item;
    }

    private void SetRows(IReadOnlyList<HistoryRow> rows)
    {
        list.SelectedIndices.Clear();
        list.VirtualListSize = 0;
        items.Clear();
        listed = rows;
        list.VirtualListSize = rows.Count;
    }

    private void UpdateDetails()
    {
        var lines = presenter.Details.Select(line => line.Label + ": " + line.Value).ToList();
        if (presenter.Selected is not null)
        {
            // What to do comes first: the box shows only its first lines without scrolling.
            lines.InsertRange(0, [presenter.StateHint, string.Empty]);
            lines.Add(string.Empty);
            foreach (var file in presenter.Files)
            {
                lines.Add(DesktopText.Format("History_FileLine", file.Label, file.Name, file.PresenceText));
            }
        }

        details.Text = string.Join(Environment.NewLine, lines);
        details.AccessibleName = presenter.Selected is null ? DesktopText.Get("History_ListName") : details.Text;
        logNotice.Text = presenter.LogNotice;
        logNotice.AccessibleName = presenter.LogNotice.Length > 0 ? presenter.LogNotice : Text;
        notice.Text = presenter.Notice;
        notice.AccessibleName = presenter.Notice.Length > 0 ? presenter.Notice : Text;
        notImported.Visible = presenter.OffersNotImported;
        notImported.Enabled = presenter.CanMarkNotImported;
        openFolder.Enabled = presenter.FolderFile is not null;
        openInvoice.Enabled = presenter.InvoiceFile is not null;
        clearOpen.Visible = presenter.CanClearOpen;
        clearOpen.Enabled = presenter.CanClearOpen;
        Wrap();
    }

    private void OpenFolder()
    {
        if (presenter.FolderFile is not { } file || file.Folder is null)
        {
            return;
        }

        try
        {
            // The file is selected in the folder if it is there; otherwise the folder opens.
            var argument = file.Presence == HistoryFilePresence.Present && file.Path is { } path
                ? "/select,\"" + path + "\""
                : "\"" + file.Folder + "\"";
            using var process = Process.Start(new ProcessStartInfo("explorer.exe", argument) { UseShellExecute = true });
        }
#pragma warning disable CA1031 // The folder cannot be opened: the details are still right; nothing else depends on it.
        catch (Exception)
#pragma warning restore CA1031
        {
            logNotice.Text = DesktopText.Get("History_FolderFailed");
        }
    }

    private void OpenInvoice()
    {
        if (presenter.InvoiceFile?.Path is not { } path)
        {
            return;
        }

        try
        {
            using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
#pragma warning disable CA1031 // The file cannot be opened (no PDF program, access denied): say so; nothing else depends on it.
        catch (Exception)
#pragma warning restore CA1031
        {
            logNotice.Text = DesktopText.Get("History_FileFailed");
        }
    }

    private void FitColumns()
    {
        if (list.Columns.Count < 6 || list.ClientSize.Width <= 0)
        {
            return;
        }

        var width = list.ClientSize.Width;
        var fixedWidths = new[] { 17, 13, 24, 8, 16 };
        for (var index = 0; index < fixedWidths.Length; index++)
        {
            list.Columns[index].Width = width * fixedWidths[index] / 100;
        }

        list.Columns[5].Width = width - Enumerable.Range(0, 5).Sum(index => list.Columns[index].Width);
    }

    // Long texts wrap at the width of the window; a label that does not wrap would run out of it.
    private void Wrap()
    {
        var width = Math.Max(ClientSize.Width - LogicalToDeviceUnits(2 * Spacing.Small), LogicalToDeviceUnits(20 * Spacing.Unit));
        foreach (var label in new[] { intro, overview, matching, notice, logNotice })
        {
            label.MaximumSize = new Size(width, 0);
        }
    }
}
