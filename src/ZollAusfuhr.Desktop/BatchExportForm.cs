using System.Diagnostics;
using ZollAusfuhr.Desktop.Presentation.Details;
using ZollAusfuhr.Desktop.Presentation.Export;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop;

/// <summary>
/// The dialog „Alle bereiten exportieren“ (plan D9, F2): a table with one line per document, the warnings grouped by document with one box
/// „Warnungen gesehen“ each, the date of the presentation once for all, and afterwards the result of every document with its files. The
/// logic is in <see cref="BatchExportPresenter"/>; the form only shows it. While documents are exported the dialog cannot be closed.
/// </summary>
internal sealed class BatchExportForm : Form
{
    private const int PreferredWidth = 140 * Spacing.Unit;
    private const int PreferredHeight = 90 * Spacing.Unit;

    private readonly BatchExportPresenter presenter;
    private readonly CancellationTokenSource closing = new();
    private readonly List<Label> wrapping = [];
    private readonly Label intro;
    private readonly Label status;
    private readonly ListView list;
    private readonly Panel details;
    private readonly Label hint;
    private readonly Button release;
    private readonly Button stop;
    private readonly Button cancel;
    private readonly Button openFolder;
    private readonly Button clearOpen;
    private bool disposed;

    /// <param name="presenter">The logic of the dialog.</param>
    /// <param name="presentationText">The presentation date as the toolbar shows it, for the line over the table.</param>
    public BatchExportForm(BatchExportPresenter presenter, string presentationText)
    {
        ArgumentNullException.ThrowIfNull(presenter);
        this.presenter = presenter;
        var title = DesktopText.Get("Batch_Title");
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Name = "batchExportDialog";
        Text = title;
        AccessibleName = title;
        Font = Theme.Body;
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
        MinimizeBox = false;
        MaximizeBox = true;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimumSize = new Size(LogicalToDeviceUnits(80 * Spacing.Unit), LogicalToDeviceUnits(50 * Spacing.Unit));
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize = new Size(
            Math.Min(LogicalToDeviceUnits(PreferredWidth), area.Width - 40),
            Math.Min(LogicalToDeviceUnits(PreferredHeight), area.Height - 80));

        var introText = DesktopText.Format("Batch_Intro", presentationText);
        intro = new Label
        {
            Name = "batchIntro",
            Text = introText,
            AccessibleName = introText,
            AutoSize = true,
            Dock = DockStyle.Top,
            Padding = new Padding(Spacing.Small),
        };
        status = new Label
        {
            Name = "batchStatus",
            Text = DesktopText.Get("Batch_Reviewing"),
            AccessibleName = DesktopText.Get("Batch_Reviewing"),
            AutoSize = true,
            Dock = DockStyle.Top,
            Font = Theme.BodyStrong,
            Padding = new Padding(Spacing.Small, 0, Spacing.Small, Spacing.Half),
        };
        list = new ListView
        {
            Name = "batchList",
            AccessibleName = DesktopText.Get("Batch_ListName"),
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
        foreach (var (name, key) in new[]
        {
            ("colDocument", "Batch_ColDocument"), ("colInvoices", "Export_Invoices"), ("colRecipient", "Export_Recipient"),
            ("colDestination", "Batch_ColDestination"), ("colValue", "Export_Value"), ("colPackages", "Export_Packages"),
            ("colLoadCarriers", "Export_LoadCarriers"), ("colGrossMass", "Export_GrossMass"), ("colPreference", "Batch_ColPreference"), ("colOutcome", "Batch_ColOutcome"),
            ("colReason", "Batch_ColReason"),
        })
        {
            list.Columns.Add(new ColumnHeader { Name = name, Text = DesktopText.Get(key) });
        }

        list.SizeChanged += (_, _) => FitColumns();
        list.HandleCreated += (_, _) => FitColumns();
        details = new Panel { Name = "batchDetails", AccessibleName = DesktopText.Get("Batch_DetailsName"), Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(Spacing.Small) };

        var body = new TableLayoutPanel { Name = "batchBody", AccessibleName = title, ColumnCount = 1, RowCount = 2, Dock = DockStyle.Fill, Padding = new Padding(Spacing.Small, 0, Spacing.Small, 0) };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 40f));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 60f));
        body.Controls.Add(list, 0, 0);
        body.Controls.Add(details, 0, 1);

        hint = new Label
        {
            Name = "batchHint",
            AutoSize = true,
            Dock = DockStyle.Bottom,
            ForeColor = Theme.TextMuted,
            Padding = new Padding(Spacing.Small, 0, Spacing.Small, 0),
        };
        release = Button("releaseBatch", "Batch_Release");
        release.Enabled = false;
        Theme.StylePrimary(release);
        release.Click += async (_, _) => await ReleaseAsync().ConfigureAwait(true);
        stop = Button("stopBatch", "Batch_Stop");
        stop.Visible = false;
        stop.Click += (_, _) =>
        {
            presenter.RequestStop();
            stop.Enabled = false;
            hint.Text = DesktopText.Get("Batch_Stopping");
        };
        cancel = Button("cancelBatch", "Export_Cancel");
        cancel.DialogResult = DialogResult.Cancel;
        openFolder = Button("openBatchFolder", "Export_OpenFolder");
        openFolder.Visible = false;
        openFolder.Click += (_, _) => OpenFolder();
        clearOpen = Button("clearOpenExportsFromBatch", "Menu_OpenExports");
        clearOpen.Visible = false;
        clearOpen.Click += (_, _) =>
        {
            OpenExportsRequested = true;
            Close();
        };
        CancelButton = cancel;
        var buttons = new FlowLayoutPanel
        {
            Name = "batchButtons",
            AccessibleName = DesktopText.Get("Batch_Release"),
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Dock = DockStyle.Bottom,
            Padding = new Padding(Spacing.Small),
        };
        buttons.Controls.AddRange([release, stop, cancel, openFolder, clearOpen]);

        Controls.Add(body);
        Controls.Add(status);
        Controls.Add(intro);
        Controls.Add(hint);
        Controls.Add(buttons);
        body.BringToFront();
        SizeChanged += (_, _) => Wrap();
        Shown += async (_, _) => await LoadAsync().ConfigureAwait(true);
        FormClosing += OnFormClosing;
        ResumeLayout(performLayout: true);
        Wrap();
    }

    /// <summary>Gets a value indicating whether the user chose „Offene Exporte klären …“: a document is blocked by an open export, or the batch stopped at one.</summary>
    public bool OpenExportsRequested { get; private set; }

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

    private static Button Button(string name, string key)
    {
        var button = new Button { Name = name, Text = DesktopText.Get(key), AccessibleName = DesktopText.Get(key), AutoSize = true };
        Theme.StyleSecondary(button);
        return button;
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        // Documents are being exported: closing now would leave the user without the result of the one in progress.
        if (presenter.Phase == BatchPhase.Running)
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
            await presenter.LoadAsync(
                () =>
                {
                    if (!IsDisposed)
                    {
                        status.Text = DesktopText.Format("Batch_ReviewingProgress", presenter.Reviewed, presenter.ToReview);
                    }
                },
                closing.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (IsDisposed)
        {
            return;
        }

        status.Text = string.Empty;
        status.Visible = false;
        ShowTable();
        ShowDetails();
        UpdateButtons();
    }

    // The table says, line by line, what happens to a document; it is brought up to date whenever a box is ticked and after every document.
    private void ShowTable()
    {
        list.BeginUpdate();
        list.Items.Clear();
        foreach (var row in presenter.Rows)
        {
            var item = new ListViewItem(row.Document) { Tag = row.EntryId, ToolTipText = row.Reason.Length > 0 ? row.Reason : row.Document };
            foreach (var value in new[] { row.Invoices, row.Recipient, row.Destination, row.Value, row.Packages, row.LoadCarriers, row.GrossMass, row.Preference, row.Outcome, row.Reason })
            {
                item.SubItems.Add(value);
            }

            list.Items.Add(item);
        }

        list.EndUpdate();
        FitColumns();
    }

    private void RefreshRows()
    {
        var rows = presenter.Rows;
        for (var index = 0; index < rows.Count && index < list.Items.Count; index++)
        {
            var item = list.Items[index];
            item.SubItems[9].Text = rows[index].Outcome;
            item.SubItems[10].Text = rows[index].Reason;
            item.ToolTipText = rows[index].Reason.Length > 0 ? rows[index].Reason : rows[index].Document;
        }
    }

    // Per document with something to say: its warnings with the box „Warnungen gesehen“, or why it is not exported.
    private void ShowDetails()
    {
        details.SuspendLayout();
        details.Controls.Clear();
        wrapping.Clear();
        var stack = new TableLayoutPanel { Name = "batchStack", ColumnCount = 1, Dock = DockStyle.Top, AutoSize = true, Margin = Padding.Empty };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        foreach (var item in presenter.Items)
        {
            var group = Group("batchGroup" + item.Document.EntryId, item.Document.FileName);
            var inner = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, Dock = DockStyle.Top, Margin = Padding.Empty };
            inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            var any = false;
            if (item.Decision == BatchDecision.NotReady || item.Review is null || item.Review.Problem is not null)
            {
                var row = presenter.Rows.First(r => r.EntryId == item.Document.EntryId);
                inner.Controls.Add(Wrapped(DesktopText.Format("Batch_NotExported", row.Reason), Theme.Text));
                any = true;
            }
            else
            {
                foreach (var finding in item.Review.Findings.Where(finding => finding.Level != FindingLevel.Info || item.Review.IsBlocked))
                {
                    var line = Wrapped(DesktopText.Format("Export_FindingLine", finding.Symbol, finding.Word, finding.Code, finding.Text), Theme.Text);
                    line.Margin = new Padding(0, Spacing.Half, 0, 0);
                    inner.Controls.Add(line);
                    any = true;
                }

                if (item.Warnings.Count > 0)
                {
                    inner.Controls.Add(Tick("seen" + item.Document.EntryId, "Batch_WarningsSeen", item.Document.FileName, item.WarningsSeen, value => presenter.SetWarningsSeen(item.Document.EntryId, value)));
                }

                if (item.Duplicates.Count > 0)
                {
                    inner.Controls.Add(Tick("again" + item.Document.EntryId, "Batch_DuplicateSeen", item.Document.FileName, item.DuplicateSeen, value => presenter.SetDuplicateSeen(item.Document.EntryId, value)));
                }
            }

            if (!any && item.Warnings.Count == 0 && item.Duplicates.Count == 0)
            {
                continue;
            }

            group.Controls.Add(inner);
            stack.Controls.Add(group);
        }

        if (stack.Controls.Count == 0)
        {
            stack.Controls.Add(Wrapped(DesktopText.Get("Batch_NoFindings"), Theme.TextMuted));
        }

        details.Controls.Add(stack);
        details.ResumeLayout(performLayout: true);
        NameAll(details);
        Wrap();
        clearOpen.Visible = presenter.OpenExportsToClear;
    }

    private CheckBox Tick(string name, string key, string document, bool value, Action<bool> changed)
    {
        var box = new CheckBox
        {
            Name = name,
            Text = DesktopText.Get(key),
            // The same sentence stands under every document: read aloud it has to say which one.
            AccessibleName = document + ": " + DesktopText.Get(key),
            AutoSize = true,
            Checked = value,
            Margin = new Padding(Spacing.Medium, Spacing.Half, 0, Spacing.Half),
        };
        box.CheckedChanged += (_, _) =>
        {
            changed(box.Checked);
            RefreshRows();
            UpdateButtons();
        };
        return box;
    }

    private void UpdateButtons()
    {
        release.Enabled = presenter.CanRelease;
        release.Text = presenter.ExportCount > 0 ? DesktopText.Format("Batch_ReleaseCount", presenter.ExportCount) : DesktopText.Get("Batch_Release");
        release.AccessibleName = release.Text;
        hint.Text = presenter.Hint;
        hint.AccessibleName = presenter.Hint.Length > 0 ? presenter.Hint : Text;
        if (presenter.CanRelease)
        {
            // The first box gets the focus; the main button is never the default button while boxes are open.
            AcceptButton = presenter.Items.Any(item => item.Warnings.Count > 0 || item.Duplicates.Count > 0) ? null : release;
        }
        else
        {
            AcceptButton = null;
        }
    }

    private async Task ReleaseAsync()
    {
        release.Enabled = false;
        cancel.Enabled = false;
        stop.Visible = true;
        stop.Enabled = true;
        foreach (var box in details.Controls.Find("batchStack", searchAllChildren: true))
        {
            box.Enabled = false;
        }

        hint.Text = DesktopText.Get("Batch_Running");
        hint.AccessibleName = hint.Text;
        try
        {
            await presenter.ReleaseAsync(_ =>
            {
                if (!IsDisposed)
                {
                    RefreshRows();
                }
            }, CancellationToken.None).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // An unexpected failure must not close the dialog without saying what is unknown: files may exist.
        catch (Exception)
#pragma warning restore CA1031
        {
            ShowUnknown();
            return;
        }

        if (!IsDisposed)
        {
            ShowResult();
        }
    }

    private void ShowUnknown()
    {
        status.Visible = true;
        status.Text = DesktopText.Format("Export_ProblemLine", DesktopText.Get("Symbol_Problem"), DesktopText.Get("Export_Unknown"));
        status.AccessibleName = status.Text;
        stop.Visible = false;
        cancel.Enabled = true;
        cancel.Text = DesktopText.Get("Export_Close");
        clearOpen.Visible = true;
        hint.Text = string.Empty;
    }

    private void ShowResult()
    {
        RefreshRows();
        status.Visible = true;
        var problem = presenter.Stopped;
        status.Text = DesktopText.Format("Export_ProblemLine", DesktopText.Get(problem ? "Symbol_Problem" : "Documents_SymbolReady"), presenter.Summary);
        status.AccessibleName = status.Text;
        details.SuspendLayout();
        details.Controls.Clear();
        wrapping.Clear();
        var stack = new TableLayoutPanel { Name = "batchResult", ColumnCount = 1, Dock = DockStyle.Top, AutoSize = true, Margin = Padding.Empty };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        if (presenter.Stopped)
        {
            stack.Controls.Add(Wrapped(DesktopText.Get("Batch_StoppedExplanation"), Theme.Text));
        }

        foreach (var item in presenter.Items.Where(item => item.End != BatchEnd.Skipped))
        {
            var rowReason = presenter.Rows.First(row => row.EntryId == item.Document.EntryId);
            var group = Group("batchResultGroup" + item.Document.EntryId, item.Document.FileName);
            var inner = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, Dock = DockStyle.Top, Margin = Padding.Empty };
            inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            inner.Controls.Add(Wrapped(rowReason.Reason.Length > 0 ? rowReason.Outcome + ": " + rowReason.Reason : rowReason.Outcome, Theme.Text));
            foreach (var detail in (item.Result?.Details ?? []).Skip(item.End == BatchEnd.NotCreated ? 1 : 0))
            {
                inner.Controls.Add(Wrapped(detail, Theme.Text));
            }

            foreach (var file in item.Result?.Files ?? [])
            {
                var label = Wrapped(file.Name, Theme.TextMuted);
                label.AccessibleDescription = file.Path;
                inner.Controls.Add(label);
            }

            group.Controls.Add(inner);
            stack.Controls.Add(group);
        }

        details.Controls.Add(stack);
        details.ResumeLayout(performLayout: true);
        NameAll(details);
        stop.Visible = false;
        release.Visible = false;
        hint.Text = string.Empty;
        cancel.Enabled = true;
        cancel.Text = DesktopText.Get("Export_Close");
        AcceptButton = cancel;
        openFolder.Visible = presenter.Items.Any(item => item.End == BatchEnd.Created && item.Result is { Folder.Length: > 0 });
        clearOpen.Visible = presenter.OpenExportsToClear;
        Wrap();
    }

    private void OpenFolder()
    {
        var folder = presenter.Items.Where(item => item.End == BatchEnd.Created).Select(item => item.Result?.Folder).FirstOrDefault(path => !string.IsNullOrEmpty(path));
        if (folder is null)
        {
            return;
        }

        try
        {
            using var process = Process.Start(new ProcessStartInfo("explorer.exe", "\"" + folder + "\"") { UseShellExecute = true });
        }
#pragma warning disable CA1031 // The folder cannot be opened: the dialog still shows the files; nothing else depends on it.
        catch (Exception)
#pragma warning restore CA1031
        {
            hint.Text = DesktopText.Get("Export_FolderFailed");
        }
    }

    // Every control gets an accessible name: its text, or for a layout panel the title of the dialog.
    private void NameAll(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            if (string.IsNullOrWhiteSpace(child.AccessibleName))
            {
                child.AccessibleName = string.IsNullOrWhiteSpace(child.Text) ? Text : child.Text;
            }

            NameAll(child);
        }
    }

    private static GroupBox Group(string name, string text) => new()
    {
        Name = name,
        Text = text,
        AccessibleName = text,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Dock = DockStyle.Top,
        Padding = new Padding(Spacing.Small),
        Margin = new Padding(0, 0, 0, Spacing.Small),
    };

    private Label Wrapped(string text, Color colour)
    {
        var label = new Label { Text = text, AccessibleName = text, ForeColor = colour, AutoSize = true, Margin = new Padding(0, 0, 0, Spacing.Half) };
        wrapping.Add(label);
        return label;
    }

    private void FitColumns()
    {
        if (list.Columns.Count < 11 || list.ClientSize.Width <= 0)
        {
            return;
        }

        var width = list.ClientSize.Width;
        int[] percent = [11, 10, 14, 4, 8, 4, 7, 7, 11, 11];
        var used = 0;
        for (var index = 0; index < percent.Length; index++)
        {
            list.Columns[index].Width = width * percent[index] / 100;
            used += list.Columns[index].Width;
        }

        list.Columns[10].Width = Math.Max(width - used, 0);
    }

    // Long texts wrap at the width of the dialog; a label that does not wrap would run out of the window.
    private void Wrap()
    {
        var width = Math.Max(ClientSize.Width - LogicalToDeviceUnits(14 * Spacing.Unit), LogicalToDeviceUnits(20 * Spacing.Unit));
        var full = Math.Max(ClientSize.Width - LogicalToDeviceUnits(2 * Spacing.Small), LogicalToDeviceUnits(20 * Spacing.Unit));
        intro.MaximumSize = new Size(full, 0);
        status.MaximumSize = new Size(full, 0);
        hint.MaximumSize = new Size(full, 0);
        foreach (var label in wrapping)
        {
            label.MaximumSize = new Size(width, 0);
        }
    }
}
