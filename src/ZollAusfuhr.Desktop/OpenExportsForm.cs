using ZollAusfuhr.Desktop.Presentation.OpenExports;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop;

/// <summary>
/// The dialog „Offene Exporte klären“: the exports that began and never ended, and the two answers after looking in Z-ATLAS, „In Z-ATLAS
/// vorhanden“ and „Nicht in Z-ATLAS“. Each answer is confirmed first, because the entry in the export log cannot be taken back. The logic is
/// in <see cref="OpenExportsPresenter"/>; the form only shows it.
/// </summary>
internal sealed class OpenExportsForm : Form
{
    private const int PreferredWidth = 110 * Spacing.Unit;
    private const int PreferredHeight = 60 * Spacing.Unit;

    private readonly OpenExportsPresenter presenter;
    private readonly CancellationTokenSource closing = new();
    private readonly Label intro;
    private readonly Label summary;
    private readonly Label notice;
    private readonly Label hint;
    private readonly ListView list;
    private readonly Button imported;
    private readonly Button notImported;
    private readonly Button refresh;
    private readonly Button close;
    private bool rebuilding;
    private bool disposed;

    /// <param name="presenter">The logic of the dialog.</param>
    public OpenExportsForm(OpenExportsPresenter presenter)
    {
        ArgumentNullException.ThrowIfNull(presenter);
        this.presenter = presenter;
        var title = DesktopText.Get("OpenExports_Title");
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Name = "openExportsDialog";
        Text = title;
        AccessibleName = title;
        Font = Theme.Body;
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        KeyPreview = true;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimumSize = new Size(LogicalToDeviceUnits(80 * Spacing.Unit), LogicalToDeviceUnits(45 * Spacing.Unit));
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize = new Size(
            Math.Min(LogicalToDeviceUnits(PreferredWidth), area.Width - 40),
            Math.Min(LogicalToDeviceUnits(PreferredHeight), area.Height - 80));

        intro = new Label
        {
            Name = "openExportsIntro",
            Text = DesktopText.Get("OpenExports_Intro"),
            AccessibleName = DesktopText.Get("OpenExports_Intro"),
            AutoSize = true,
            Dock = DockStyle.Top,
            Padding = new Padding(Spacing.Small),
        };
        summary = new Label { Name = "openExportsSummary", AccessibleName = title, AutoSize = true, Dock = DockStyle.Top, Font = Theme.BodyStrong, Padding = new Padding(Spacing.Small, 0, Spacing.Small, Spacing.Half) };
        list = new ListView
        {
            Name = "openExportsList",
            AccessibleName = DesktopText.Get("OpenExports_ListName"),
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
        };
        list.Columns.Add(new ColumnHeader { Name = "colInvoices", Text = DesktopText.Get("OpenExports_ColInvoices") });
        list.Columns.Add(new ColumnHeader { Name = "colStarted", Text = DesktopText.Get("OpenExports_ColStarted") });
        list.Columns.Add(new ColumnHeader { Name = "colFile", Text = DesktopText.Get("OpenExports_ColFile") });
        list.Columns.Add(new ColumnHeader { Name = "colState", Text = DesktopText.Get("OpenExports_ColState") });
        list.SizeChanged += (_, _) => FitColumns();
        list.HandleCreated += (_, _) => FitColumns();
        list.SelectedIndexChanged += (_, _) =>
        {
            if (!rebuilding)
            {
                presenter.Select(list.SelectedIndices.Count > 0 ? list.SelectedIndices[0] : -1);
                UpdateCommands();
            }
        };
        notice = new Label { Name = "openExportsNotice", AccessibleName = title, AutoSize = true, Dock = DockStyle.Bottom, Padding = new Padding(Spacing.Small, Spacing.Half, Spacing.Small, 0) };
        hint = new Label { Name = "openExportsHint", AccessibleName = title, AutoSize = true, Dock = DockStyle.Bottom, ForeColor = Theme.TextMuted, Padding = new Padding(Spacing.Small, Spacing.Half, Spacing.Small, 0) };
        imported = Button("answerImported", "OpenExports_Imported");
        imported.Click += async (_, _) => await ClearAsync(answer: true).ConfigureAwait(true);
        notImported = Button("answerNotImported", "OpenExports_NotImported");
        notImported.Click += async (_, _) => await ClearAsync(answer: false).ConfigureAwait(true);
        refresh = Button("refreshOpenExports", "OpenExports_Refresh");
        refresh.Click += async (_, _) => await LoadAsync().ConfigureAwait(true);
        close = Button("closeOpenExports", "OpenExports_Close");
        close.DialogResult = DialogResult.Cancel;
        CancelButton = close;
        var buttons = new FlowLayoutPanel
        {
            Name = "openExportsButtons",
            AccessibleName = title,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Dock = DockStyle.Bottom,
            Padding = new Padding(Spacing.Small),
        };
        buttons.Controls.AddRange([close, refresh, notImported, imported]);
        var listArea = new Panel { Name = "openExportsListArea", AccessibleName = title, Dock = DockStyle.Fill, Padding = new Padding(Spacing.Small, 0, Spacing.Small, 0) };
        listArea.Controls.Add(list);

        Controls.Add(listArea);
        Controls.Add(summary);
        Controls.Add(intro);
        Controls.Add(notice);
        Controls.Add(hint);
        Controls.Add(buttons);
        listArea.BringToFront();
        SizeChanged += (_, _) => Wrap();
        Shown += async (_, _) =>
        {
            Wrap();
            await LoadAsync().ConfigureAwait(true);
        };
        FormClosing += OnFormClosing;
        UpdateCommands();
        ResumeLayout(performLayout: true);
    }

    /// <summary>Gets the number of open exports that were cleared while the dialog was open.</summary>
    public int ClearedCount => presenter.ClearedCount;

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
        var button = new Button { Name = name, Text = DesktopText.Get(textKey), AccessibleName = DesktopText.Get(textKey), Enabled = false };
        Theme.StyleSecondary(button);
        return button;
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        // An entry in the export log is being written: closing now would leave the user without the answer.
        if (presenter.Phase == OpenExportsPhase.Clearing)
        {
            e.Cancel = true;
            return;
        }

        closing.Cancel();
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
#pragma warning disable CA1031 // Whatever goes wrong with reading the log is shown in the dialog, not as a crash.
        catch (Exception)
#pragma warning restore CA1031
        {
            if (!IsDisposed)
            {
                ShowProblem(DesktopText.Get("OpenExports_ReadFailed"));
            }

            return;
        }

        if (!IsDisposed)
        {
            ShowList();
        }
    }

    private void ShowProblem(string text)
    {
        summary.Text = DesktopText.Format("Export_ProblemLine", DesktopText.Get("Symbol_Problem"), text);
        summary.AccessibleName = summary.Text;
        list.Items.Clear();
        UpdateCommands();
    }

    // Shows what the presenter has: the problem, or the list with the chosen row kept.
    private void ShowList()
    {
        if (presenter.Problem is { } problem)
        {
            ShowProblem(problem);
            return;
        }

        rebuilding = true;
        try
        {
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var row in presenter.Rows)
            {
                var item = new ListViewItem(row.Invoices) { ToolTipText = row.FileText, Tag = row };
                item.SubItems.Add(row.Started);
                item.SubItems.Add(row.FileName);
                item.SubItems.Add(row.FileText);
                list.Items.Add(item);
                if (presenter.Selected == row)
                {
                    item.Selected = true;
                    item.Focused = true;
                }
            }

            list.EndUpdate();
        }
        finally
        {
            rebuilding = false;
        }

        // A single open export is chosen for the user: there is nothing else to pick.
        if (presenter.Rows.Count == 1 && presenter.Selected is null)
        {
            list.Items[0].Selected = true;
            list.Items[0].Focused = true;
        }

        UpdateCommands();
    }

    private void UpdateCommands()
    {
        if (presenter.Problem is null)
        {
            summary.Text = presenter.Summary;
            summary.AccessibleName = presenter.Summary.Length > 0 ? presenter.Summary : Text;
        }

        notice.Text = presenter.Notice;
        notice.AccessibleName = presenter.Notice.Length > 0 ? presenter.Notice : Text;
        hint.Text = presenter.Hint;
        hint.AccessibleName = presenter.Hint.Length > 0 ? presenter.Hint : Text;
        imported.Enabled = presenter.CanClearImported;
        notImported.Enabled = presenter.CanClearNotImported;
        refresh.Enabled = presenter.Phase != OpenExportsPhase.Clearing;
        close.Enabled = presenter.Phase != OpenExportsPhase.Clearing;
        Wrap();
    }

    private async Task ClearAsync(bool answer)
    {
        if (presenter.Confirmation(answer) is not { } confirmation || !ConfirmDialog.Ask(this, confirmation))
        {
            return;
        }

        imported.Enabled = false;
        notImported.Enabled = false;
        refresh.Enabled = false;
        close.Enabled = false;
        try
        {
            _ = await presenter.ClearAsync(answer, closing.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (!IsDisposed)
        {
            ShowList();
        }
    }

    private void FitColumns()
    {
        if (list.Columns.Count < 4 || list.ClientSize.Width <= 0)
        {
            return;
        }

        var width = list.ClientSize.Width;
        list.Columns[0].Width = width * 17 / 100;
        list.Columns[1].Width = width * 22 / 100;
        list.Columns[2].Width = width * 26 / 100;
        list.Columns[3].Width = width - list.Columns[0].Width - list.Columns[1].Width - list.Columns[2].Width;
    }

    // Long texts wrap at the width of the dialog; a label that does not wrap would run out of the window.
    private void Wrap()
    {
        var width = Math.Max(ClientSize.Width - LogicalToDeviceUnits(2 * Spacing.Small), LogicalToDeviceUnits(20 * Spacing.Unit));
        foreach (var label in new[] { intro, notice, hint, summary })
        {
            label.MaximumSize = new Size(width, 0);
        }
    }
}
