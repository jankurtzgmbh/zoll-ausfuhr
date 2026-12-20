using ZollAusfuhr.Desktop.PdfView;
using ZollAusfuhr.Desktop.Presentation.Corrections;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop;

/// <summary>
/// The window „Korrekturvorschau“ (plan D7): the original and the corrected invoice side by side, the changes marked on both pages and listed
/// below. A row of the list goes to its place on both pages. Nothing is saved: the corrected file lives in memory, and for the viewer it is
/// written to a temporary file that is deleted as soon as the viewer has opened it.
/// </summary>
internal sealed class CorrectionPreviewForm : Form
{
    private const int ListHeight = 17 * Spacing.Unit;
    private const int PreferredWidth = 175 * Spacing.Unit;
    private const int PreferredHeight = 105 * Spacing.Unit;

    private readonly string originalPath;
    private readonly Func<CancellationToken, Task<CorrectionPreview>> make;
    private readonly PdfViewer original;
    private readonly PdfViewer corrected;
    private readonly Label note;
    private readonly Label problem;
    private readonly Control pages;
    private readonly TableLayoutPanel root;
    private readonly GroupBox changesGroup;
    private readonly ListView changes;
    private readonly CancellationTokenSource closing = new();
    private CorrectionPreview? preview;
    private Task? loading;
    private bool disposed;

    /// <param name="fileName">The name of the document, for the title.</param>
    /// <param name="originalPath">The path of the original PDF.</param>
    /// <param name="make">Makes the preview; it is called once the window is shown.</param>
    /// <param name="renderer">Draws the pages.</param>
    public CorrectionPreviewForm(string fileName, string originalPath, Func<CancellationToken, Task<CorrectionPreview>> make, IPdfRenderer renderer)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(originalPath);
        ArgumentNullException.ThrowIfNull(make);
        ArgumentNullException.ThrowIfNull(renderer);
        this.originalPath = originalPath;
        this.make = make;
        var title = DesktopText.Format("Preview_Title", fileName);
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Name = "correctionPreview";
        Text = title;
        AccessibleName = title;
        Font = Theme.Body;
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        KeyPreview = true;
        MinimumSize = new Size(LogicalToDeviceUnits(90 * Spacing.Unit), LogicalToDeviceUnits(60 * Spacing.Unit));
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize = new Size(
            Math.Min(LogicalToDeviceUnits(PreferredWidth), area.Width - 40),
            Math.Min(LogicalToDeviceUnits(PreferredHeight), area.Height - 80));

        var close = new Button
        {
            Name = "closePreview",
            Text = DesktopText.Get("Preview_Close"),
            AccessibleName = DesktopText.Get("Preview_Close"),
            DialogResult = DialogResult.Cancel,
        };
        Theme.StyleSecondary(close);
        CancelButton = close;

        var hint = new Label
        {
            Name = "previewHint",
            AccessibleName = DesktopText.Get("Preview_Hint"),
            Text = DesktopText.Get("Preview_Hint"),
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 0, Spacing.Medium, 0),
            ForeColor = Theme.TextMuted,
        };
        note = new Label
        {
            Name = "previewNote",
            AccessibleName = DesktopText.Get("Preview_Loading"),
            Text = DesktopText.Get("Preview_Loading"),
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = Padding.Empty,
        };
        var buttons = new TableLayoutPanel
        {
            Name = "previewButtons",
            AccessibleName = DesktopText.Get("Preview_Close"),
            ColumnCount = 3,
            RowCount = 1,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Padding = new Padding(0, Spacing.Small, 0, 0),
        };
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        buttons.Controls.Add(hint, 0, 0);
        buttons.Controls.Add(note, 1, 0);
        buttons.Controls.Add(close, 2, 0);

        original = new PdfViewer(renderer) { Dock = DockStyle.Fill };
        corrected = new PdfViewer(renderer) { Dock = DockStyle.Fill };
        var split = new TableLayoutPanel
        {
            Name = "previewPages",
            AccessibleName = title,
            ColumnCount = 2,
            RowCount = 1,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
        };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        split.Controls.Add(Frame("originalGroup", "Preview_OriginalGroup", original), 0, 0);
        split.Controls.Add(Frame("correctedGroup", "Preview_CorrectedGroup", corrected), 1, 0);
        pages = split;

        problem = new Label
        {
            Name = "previewProblem",
            AccessibleName = DesktopText.Get("Preview_Loading"),
            Text = string.Empty,
            Dock = DockStyle.Fill,
            Visible = false,
            Padding = Theme.All(Spacing.Medium),
        };

        changes = new ListView
        {
            Name = "changeList",
            AccessibleName = DesktopText.Get("Preview_ChangesName"),
            AccessibleRole = AccessibleRole.List,
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            HideSelection = false,
            HeaderStyle = ColumnHeaderStyle.Nonclickable,
            ShowItemToolTips = true,
            GridLines = true,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Theme.Window,
            ForeColor = Theme.Text,
            Margin = Padding.Empty,
        };
        changes.Columns.Add(new ColumnHeader { Name = "colWhat", Text = DesktopText.Get("Preview_ColumnWhat") });
        changes.Columns.Add(new ColumnHeader { Name = "colPage", Text = DesktopText.Get("Preview_ColumnPage") });
        changes.Columns.Add(new ColumnHeader { Name = "colBefore", Text = DesktopText.Get("Preview_ColumnBefore") });
        changes.Columns.Add(new ColumnHeader { Name = "colAfter", Text = DesktopText.Get("Preview_ColumnAfter") });
        changes.SizeChanged += (_, _) => FitColumns();
        changes.HandleCreated += (_, _) => FitColumns();
        changes.SelectedIndexChanged += (_, _) => GoToSelectedChange();
        changesGroup = new GroupBox
        {
            Name = "changesGroup",
            Text = DesktopText.Get("Preview_ChangesGroup"),
            AccessibleName = DesktopText.Get("Preview_ChangesName"),
            Dock = DockStyle.Fill,
            BackColor = Theme.Surface,
            ForeColor = Theme.Text,
            Margin = new Padding(0, Spacing.Small, 0, 0),
            Padding = new Padding(Spacing.Small, Spacing.Half, Spacing.Small, Spacing.Small),
            Visible = false,
        };
        changesGroup.Controls.Add(changes);

        var root = new TableLayoutPanel
        {
            Name = "previewRoot",
            AccessibleName = title,
            ColumnCount = 1,
            RowCount = 3,
            Dock = DockStyle.Fill,
            Padding = Theme.All(Spacing.Small),
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, ListHeight));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var body = new Panel { Name = "previewBody", AccessibleName = title, Dock = DockStyle.Fill, Margin = Padding.Empty };
        body.Controls.Add(pages);
        body.Controls.Add(problem);
        root.Controls.Add(body, 0, 0);
        root.Controls.Add(changesGroup, 0, 1);
        root.Controls.Add(buttons, 0, 2);
        pages.Visible = false;
        pages.Dock = DockStyle.Fill;
        this.root = root;
        Controls.Add(root);
        ResumeLayout(performLayout: true);
        Shown += (_, _) => _ = LoadAsync();
    }

    /// <summary>Gets the preview that is shown; <see langword="null"/> while it is made.</summary>
    internal CorrectionPreview? Preview => preview;

    /// <summary>Gets whether the preview is still being made or a page opened or drawn, for the screenshot tool and the tests.</summary>
    internal bool IsBusy => loading is null || !loading.IsCompleted || original.IsBusy || corrected.IsBusy;

    /// <summary>Gets the viewer of the original, for the tests.</summary>
    internal PdfViewer OriginalViewer => original;

    /// <summary>Gets the viewer of the corrected invoice, for the tests.</summary>
    internal PdfViewer CorrectedViewer => corrected;

    /// <summary>Makes the preview and shows it; ends when both pages are open (or the reason is shown).</summary>
    internal Task LoadAsync() => loading ??= RunAsync();

    private async Task RunAsync()
    {
        CorrectionPreview result;
        try
        {
            result = await make(closing.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return;
        }
#pragma warning disable CA1031 // Whatever goes wrong while the file is made, the window says it in German and stays closable.
        catch (Exception)
#pragma warning restore CA1031
        {
            result = new CorrectionPreview { Problem = DesktopText.Get("Preview_Failed") };
        }

        if (IsDisposed || closing.IsCancellationRequested)
        {
            return;
        }

        preview = result;
        if (result.Content is null)
        {
            problem.Text = result.Problem ?? DesktopText.Get("Preview_Failed");
            problem.AccessibleName = problem.Text;
            problem.Visible = true;
            note.Text = string.Empty;
            return;
        }

        note.Text = result.Note;
        note.AccessibleName = result.Note.Length > 0 ? result.Note : DesktopText.Get("Preview_ChangesName");
        ShowChanges(result);
        pages.Visible = true;
        changesGroup.Visible = result.Rows.Count > 0;
        root.RowStyles[1].Height = result.Rows.Count > 0 ? LogicalToDeviceUnits(ListHeight) : 0;
        var temporary = WriteTemporary(result.Content);
        if (temporary is null)
        {
            pages.Visible = false;
            problem.Text = DesktopText.Get("Preview_NoTemp");
            problem.Visible = true;
            return;
        }

        try
        {
            await Task.WhenAll(
                original.ShowDocumentAsync(originalPath, new DocumentCheck { Marks = result.OriginalMarks, Pages = result.Pages }),
                corrected.ShowDocumentAsync(temporary, new DocumentCheck { Marks = result.CorrectedMarks, Pages = result.Pages })).ConfigureAwait(true);
        }
        finally
        {
            // The viewer reads the file into memory when it opens it; the temporary file is not needed afterwards.
            DeleteTemporary(temporary);
        }

        if (changes.Items.Count > 0 && !IsDisposed)
        {
            changes.Items[0].Selected = true;
        }
    }

    /// <inheritdoc/>
    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (!disposed)
        {
            closing.Cancel();
        }

        base.OnFormClosed(e);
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

    private static GroupBox Frame(string name, string titleKey, PdfViewer viewer)
    {
        var frame = new GroupBox
        {
            Name = name,
            Text = DesktopText.Get(titleKey),
            AccessibleName = DesktopText.Get(titleKey),
            Dock = DockStyle.Fill,
            BackColor = Theme.Surface,
            ForeColor = Theme.Text,
            Margin = new Padding(0, 0, name == "originalGroup" ? Spacing.Small : 0, 0),
            Padding = new Padding(Spacing.Small, Spacing.Half, Spacing.Small, Spacing.Small),
        };
        frame.Controls.Add(viewer);
        return frame;
    }

    private void ShowChanges(CorrectionPreview result)
    {
        changes.Items.Clear();
        foreach (var row in result.Rows)
        {
            var item = new ListViewItem(row.What) { Tag = row, ToolTipText = row.What };
            item.SubItems.Add(row.Page.ToString(System.Globalization.CultureInfo.CurrentCulture));
            item.SubItems.Add(row.Before);
            item.SubItems.Add(row.After);
            changes.Items.Add(item);
        }
    }

    private void FitColumns()
    {
        var what = LogicalToDeviceUnits(36 * Spacing.Unit);
        var page = LogicalToDeviceUnits(8 * Spacing.Unit);
        var rest = Math.Max(LogicalToDeviceUnits(20 * Spacing.Unit), changes.ClientSize.Width - what - page);
        changes.Columns[0].Width = what;
        changes.Columns[1].Width = page;
        changes.Columns[2].Width = rest / 2;
        changes.Columns[3].Width = rest - (rest / 2);
    }

    // A row goes to its place on both pages: the removed text on the original, the new text on the corrected file.
    private void GoToSelectedChange()
    {
        if (changes.SelectedItems.Count == 0 || changes.SelectedItems[0].Tag is not ChangeRow row)
        {
            return;
        }

        var field = CorrectionPreview.FieldOf(row.Id);
        foreach (var viewer in new[] { original, corrected })
        {
            if (!viewer.Reveal(field))
            {
                viewer.Presenter.GoTo(row.Page);
            }
        }
    }

    private static string? WriteTemporary(byte[] content)
    {
        try
        {
            var folder = Path.Combine(Path.GetTempPath(), "Zoll-Ausfuhr", "preview");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".pdf");
            File.WriteAllBytes(path, content);
            return path;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void DeleteTemporary(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A file that cannot be deleted now stays in the temporary folder of the user, which Windows cleans up.
        }
    }
}
