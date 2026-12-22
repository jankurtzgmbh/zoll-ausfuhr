using System.Diagnostics;
using ZollAusfuhr.Desktop.Presentation.Details;
using ZollAusfuhr.Desktop.Presentation.Export;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop;

/// <summary>
/// The dialog „Export freigeben“ (plan D8): the summary of what the export writes, the correction of the invoice, every finding, one box
/// „gesehen, trotzdem exportieren“ per warning, and the result with the files and „Ordner öffnen“. The logic is in
/// <see cref="ExportDialogPresenter"/>; the form only shows it. While the files are written the dialog cannot be closed.
/// </summary>
internal sealed class ExportForm : Form
{
    private const int PreferredWidth = 90 * Spacing.Unit;
    private const int PreferredHeight = 85 * Spacing.Unit;

    private readonly ExportDialogPresenter presenter;
    private readonly Action<DateOnly?>? showPreview;
    private readonly CancellationTokenSource closing = new();
    private readonly List<Label> wrapping = [];
    private readonly Label status;
    private readonly Panel body;
    private readonly Label hint;
    private readonly Button release;
    private readonly Button preview;
    private readonly Button cancel;
    private readonly Button openFolder;
    private readonly Button clearOpen;
    private readonly Button showHistory;
    private readonly FlowLayoutPanel buttons;
    private bool disposed;

    /// <param name="fileName">The name of the document, for the title.</param>
    /// <param name="presenter">The logic of the dialog.</param>
    /// <param name="showPreview">Opens the preview of the corrected invoice for the presentation date of the review; without it there is no button.</param>
    public ExportForm(string fileName, ExportDialogPresenter presenter, Action<DateOnly?>? showPreview)
    {
        ArgumentNullException.ThrowIfNull(presenter);
        this.presenter = presenter;
        this.showPreview = showPreview;
        var title = DesktopText.Format("Export_Title", fileName);
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Name = "exportDialog";
        Text = title;
        AccessibleName = title;
        Font = Theme.Body;
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimumSize = new Size(LogicalToDeviceUnits(60 * Spacing.Unit), LogicalToDeviceUnits(40 * Spacing.Unit));
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize = new Size(
            Math.Min(LogicalToDeviceUnits(PreferredWidth), area.Width - 40),
            Math.Min(LogicalToDeviceUnits(PreferredHeight), area.Height - 80));

        status = new Label
        {
            Name = "exportStatus",
            Text = DesktopText.Get("Export_Reviewing"),
            AccessibleName = DesktopText.Get("Export_Reviewing"),
            AutoSize = true,
            Dock = DockStyle.Top,
            Padding = new Padding(Spacing.Small),
        };
        body = new Panel { Name = "exportBody", AccessibleName = title, Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(Spacing.Small) };
        hint = new Label
        {
            Name = "exportHint",
            AutoSize = true,
            Dock = DockStyle.Bottom,
            ForeColor = Theme.TextMuted,
            Padding = new Padding(Spacing.Small, 0, Spacing.Small, 0),
        };
        release = new Button { Name = "releaseExport", Text = DesktopText.Get("Export_Release"), AccessibleName = DesktopText.Get("Export_Release"), Enabled = false };
        Theme.StylePrimary(release);
        release.Click += async (_, _) => await ReleaseAsync().ConfigureAwait(true);
        preview = new Button { Name = "exportPreview", Text = DesktopText.Get("Export_Preview"), AccessibleName = DesktopText.Get("Export_Preview"), Visible = showPreview is not null, Enabled = false };
        Theme.StyleSecondary(preview);
        preview.Click += (_, _) => this.showPreview?.Invoke(presenter.Review?.PresentationDate);
        cancel = new Button { Name = "cancelExport", Text = DesktopText.Get("Export_Cancel"), AccessibleName = DesktopText.Get("Export_Cancel"), DialogResult = DialogResult.Cancel };
        Theme.StyleSecondary(cancel);
        openFolder = new Button { Name = "openExportFolder", Text = DesktopText.Get("Export_OpenFolder"), AccessibleName = DesktopText.Get("Export_OpenFolder"), Visible = false };
        Theme.StyleSecondary(openFolder);
        openFolder.Click += (_, _) => OpenFolder();
        clearOpen = new Button { Name = "clearOpenExports", Text = DesktopText.Get("Menu_OpenExports"), AccessibleName = DesktopText.Get("Menu_OpenExports"), Visible = false };
        Theme.StyleSecondary(clearOpen);
        clearOpen.Click += (_, _) =>
        {
            OpenExportsRequested = true;
            Close();
        };
        showHistory = new Button { Name = "showHistory", Text = DesktopText.Get("Export_ShowHistory"), AccessibleName = DesktopText.Get("Export_ShowHistory"), Visible = false, AutoSize = true };
        Theme.StyleSecondary(showHistory);
        showHistory.Click += (_, _) =>
        {
            HistoryInvoice = presenter.EarlierExportInvoice;
            Close();
        };
        CancelButton = cancel;

        buttons = new FlowLayoutPanel
        {
            Name = "exportButtons",
            AccessibleName = DesktopText.Get("Export_Release"),
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Dock = DockStyle.Bottom,
            Padding = new Padding(Spacing.Small),
        };
        buttons.Controls.AddRange([release, cancel, openFolder, clearOpen, showHistory, preview]);

        Controls.Add(body);
        Controls.Add(status);
        Controls.Add(hint);
        Controls.Add(buttons);
        body.SizeChanged += (_, _) => Wrap();
        Shown += async (_, _) => await LoadAsync().ConfigureAwait(true);
        FormClosing += OnFormClosing;
        ResumeLayout(performLayout: true);
    }

    /// <summary>Gets the result of the export; <see langword="null"/> if the dialog ended without one.</summary>
    public ExportResultView? Result => presenter.Result;

    /// <summary>Gets a value indicating whether the export ended with an unexpected failure, so that nobody knows whether files were written.</summary>
    public bool OutcomeUnknown => presenter.OutcomeUnknown;

    /// <summary>Gets a value indicating whether the user chose „Offene Exporte klären …“: the export is stopped by an open export, or ended open.</summary>
    public bool OpenExportsRequested { get; private set; }

    /// <summary>Gets the invoice number to look for in the history when the user chose „Im Verlauf zeigen“ (the invoice was exported before, <c>EXP013</c>); empty if not.</summary>
    public string HistoryInvoice { get; private set; } = string.Empty;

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

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        // The files are being written: closing now would leave the user without the result.
        if (presenter.Phase == ExportPhase.Running)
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
#pragma warning disable CA1031 // Whatever goes wrong with the review is shown in the dialog, not as a crash.
        catch (Exception)
#pragma warning restore CA1031
        {
            ShowReviewProblem(DesktopText.Get("Export_ReviewFailed"));
            return;
        }

        if (IsDisposed)
        {
            return;
        }

        if (presenter.Review?.Problem is { } problem)
        {
            ShowReviewProblem(problem);
            return;
        }

        ShowReview();
    }

    private void ShowReviewProblem(string text)
    {
        status.Text = DesktopText.Format("Export_ProblemLine", DesktopText.Get("Symbol_Problem"), text);
        status.AccessibleName = status.Text;
        body.Controls.Clear();
        release.Enabled = false;
    }

    private void ShowReview()
    {
        var review = presenter.Review!;
        status.Text = string.Empty;
        status.Visible = false;
        body.SuspendLayout();
        body.Controls.Clear();
        wrapping.Clear();
        var stack = new TableLayoutPanel
        {
            Name = "exportStack",
            ColumnCount = 1,
            Dock = DockStyle.Top,
            AutoSize = true,
            Margin = Padding.Empty,
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        if (review.Declarations.Count > 0)
        {
            var summary = Group("exportSummary", DesktopText.Get("Export_GroupSummary"));
            var inner = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top, Margin = Padding.Empty };
            inner.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            foreach (var declaration in review.Declarations)
            {
                if (declaration.Title.Length > 0)
                {
                    var heading = new Label { Text = declaration.Title, Font = Theme.BodyStrong, AutoSize = true, Margin = new Padding(0, Spacing.Small, 0, 0) };
                    inner.Controls.Add(heading);
                    inner.SetColumnSpan(heading, 2);
                }

                foreach (var line in declaration.Lines)
                {
                    inner.Controls.Add(new Label { Text = line.Label, ForeColor = Theme.TextMuted, AutoSize = true, Margin = new Padding(0, 0, Spacing.Medium, Spacing.Half) });
                    inner.Controls.Add(Wrapped(line.Value, Theme.Text));
                }
            }

            summary.Controls.Add(inner);
            stack.Controls.Add(summary);
        }

        if (review.Corrections.Count > 0)
        {
            var group = Group("exportCorrections", DesktopText.Get("Export_GroupCorrections"));
            var corrections = Wrapped(string.Join("; ", review.Corrections), Theme.Text);
            corrections.Dock = DockStyle.Top;
            group.Controls.Add(corrections);
            stack.Controls.Add(group);
        }

        var findings = Group("exportFindings", DesktopText.Get("Export_GroupFindings"));
        var rows = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, Dock = DockStyle.Top, Margin = Padding.Empty };
        rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        if (review.Findings.Count == 0)
        {
            rows.Controls.Add(Wrapped(DesktopText.Get("Export_NoFindings"), Theme.TextMuted));
        }

        foreach (var finding in review.Findings)
        {
            var line = Wrapped(DesktopText.Format("Export_FindingLine", finding.Symbol, finding.Word, finding.Code, finding.Text), Theme.Text);
            line.Margin = new Padding(0, Spacing.Half, 0, 0);
            rows.Controls.Add(line);
            if (finding.Level == FindingLevel.Warning)
            {
                var accept = new CheckBox
                {
                    Name = "accept" + finding.Id,
                    Text = DesktopText.Format("Export_WarningCheck", finding.Symbol, finding.Code),
                    AccessibleName = DesktopText.Format("Export_WarningCheck", finding.Word, finding.Code),
                    AutoSize = true,
                    Margin = new Padding(Spacing.Medium, 0, 0, Spacing.Half),
                };
                var id = finding.Id;
                accept.CheckedChanged += (_, _) =>
                {
                    presenter.SetAccepted(id, accept.Checked);
                    UpdateButtons();
                };
                rows.Controls.Add(accept);
            }
        }

        findings.Controls.Add(rows);
        stack.Controls.Add(findings);
        body.Controls.Add(stack);
        body.ResumeLayout(performLayout: true);
        NameAll(body);
        preview.Enabled = !review.IsBlocked;
        clearOpen.Visible = review.Findings.Any(finding => finding.Code is "EXP020" or "EXP021" or "EXP022");
        showHistory.Visible = presenter.EarlierExportInvoice.Length > 0;
        UpdateButtons();
        Wrap();
        if (presenter.CanRelease || review.IsBlocked)
        {
            return;
        }

        // Warnings come first: the first box gets the focus; „Export freigeben“ is never the default button of a dialog with warnings.
        ActiveControl = body.Controls.Find("accept" + presenter.Warnings[0].Id, searchAllChildren: true).FirstOrDefault();
    }

    private void UpdateButtons()
    {
        release.Enabled = presenter.CanRelease;
        hint.Text = presenter.Hint;
        hint.AccessibleName = presenter.Hint;
        if (presenter.CanRelease)
        {
            AcceptButton = release;
        }
        else
        {
            AcceptButton = null;
        }
    }

    private async Task ReleaseAsync()
    {
        release.Enabled = false;
        preview.Enabled = false;
        cancel.Enabled = false;
        foreach (var box in body.Controls.Find("exportStack", searchAllChildren: true))
        {
            box.Enabled = false;
        }

        hint.Text = DesktopText.Get("Export_Running");
        hint.AccessibleName = hint.Text;
        ExportResultView? result;
        try
        {
            result = await presenter.ReleaseAsync(closing.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            result = null;
        }
#pragma warning disable CA1031 // An unexpected failure must not close the dialog without saying what is unknown: the files may exist.
        catch (Exception)
#pragma warning restore CA1031
        {
            ShowUnknown();
            return;
        }

        if (IsDisposed)
        {
            return;
        }

        if (result is null)
        {
            cancel.Enabled = true;
            UpdateButtons();
            return;
        }

        // The export would have written something else than the review showed: nothing was written, the new review is shown to be checked again.
        if (presenter.Phase == ExportPhase.Review)
        {
            cancel.Enabled = true;
            ShowReviewAgain();
            return;
        }

        ShowResult(result);
    }

    private void ShowReviewAgain()
    {
        var notice = DesktopText.Format("Export_ProblemLine", DesktopText.Get("Symbol_Problem"), presenter.Notice);
        if (presenter.Review?.Problem is { } problem)
        {
            ShowReviewProblem(problem);
            status.Text = notice + Environment.NewLine + status.Text;
        }
        else
        {
            ShowReview();
            status.Text = notice;
        }

        status.Visible = true;
        status.AccessibleName = status.Text;
    }

    // The export ended with an exception: whether files were written is not known. The log says; the dialog does not guess.
    private void ShowUnknown()
    {
        body.Controls.Clear();
        status.Visible = true;
        status.Text = DesktopText.Format("Export_ProblemLine", DesktopText.Get("Symbol_Problem"), DesktopText.Get("Export_Unknown"));
        status.AccessibleName = status.Text;
        hint.Text = string.Empty;
        release.Visible = false;
        preview.Visible = false;
        clearOpen.Visible = true;
        cancel.Enabled = true;
        cancel.Text = DesktopText.Get("Export_Close");
    }

    private void ShowResult(ExportResultView result)
    {
        body.SuspendLayout();
        body.Controls.Clear();
        wrapping.Clear();
        var problem = result.Kind != ExportResultKind.Created;
        status.Visible = true;
        status.Text = DesktopText.Format(problem ? "Export_ProblemLine" : "Export_OkLine", DesktopText.Get(problem ? "Symbol_Problem" : "Documents_SymbolReady"), result.Title);
        status.AccessibleName = status.Text;
        status.Font = Theme.BodyStrong;
        var stack = new TableLayoutPanel { Name = "exportResult", ColumnCount = 1, Dock = DockStyle.Top, AutoSize = true, Margin = Padding.Empty };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        foreach (var detail in result.Details)
        {
            stack.Controls.Add(Wrapped(detail, Theme.Text));
        }

        if (result.Files.Count > 0)
        {
            var group = Group("exportFiles", DesktopText.Get("Export_ShowFiles"));
            var inner = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, Dock = DockStyle.Top, Margin = Padding.Empty };
            inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            foreach (var file in result.Files)
            {
                var label = Wrapped(file.Name, Theme.Text);
                toolTip.SetToolTip(label, file.Path);
                inner.Controls.Add(label);
            }

            group.Controls.Add(inner);
            stack.Controls.Add(group);
        }

        body.Controls.Add(stack);
        body.ResumeLayout(performLayout: true);
        NameAll(body);
        release.Visible = false;
        preview.Visible = false;
        hint.Text = string.Empty;
        cancel.Enabled = true;
        cancel.Text = DesktopText.Get("Export_Close");
        openFolder.Visible = result.Folder.Length > 0;
        clearOpen.Visible = result.Kind == ExportResultKind.Open;
        AcceptButton = cancel;
        Wrap();
    }

    private readonly ToolTip toolTip = new();

    private void OpenFolder()
    {
        if (presenter.Result is not { Folder.Length: > 0 } result)
        {
            return;
        }

        try
        {
            using var process = Process.Start(new ProcessStartInfo("explorer.exe", "\"" + result.Folder + "\"") { UseShellExecute = true });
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

    // Long texts wrap at the width of the dialog; a label that does not wrap would run out of the window.
    private void Wrap()
    {
        var width = Math.Max(body.ClientSize.Width - LogicalToDeviceUnits(14 * Spacing.Unit), LogicalToDeviceUnits(20 * Spacing.Unit));

        // The line above the review can be long (the review was made again): it wraps within the window.
        status.MaximumSize = new Size(Math.Max(ClientSize.Width - status.Padding.Horizontal, LogicalToDeviceUnits(20 * Spacing.Unit)), 0);
        foreach (var label in wrapping)
        {
            label.MaximumSize = new Size(label.Parent is TableLayoutPanel { ColumnCount: 2 } ? width - LogicalToDeviceUnits(14 * Spacing.Unit) : width, 0);
        }
    }
}
