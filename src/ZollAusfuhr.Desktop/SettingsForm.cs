using ZollAusfuhr.Desktop.Presentation.Dialogs;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.SettingsDialog;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop;

/// <summary>
/// The window „Einstellungen“ (plan D11): a tab per part of the settings, the findings of the live check, „Speichern“ (Strg+S) with a question
/// that names every change. The logic is in <see cref="SettingsPresenter"/>; the form only shows it.
/// </summary>
internal sealed class SettingsForm : Form
{
    private const int PreferredWidth = 130 * Spacing.Unit;
    private const int PreferredHeight = 85 * Spacing.Unit;

    private readonly SettingsPresenter presenter;
    private readonly Func<IWin32Window, ConfirmContent, bool> ask;
    private readonly Func<IWin32Window, string?> pickInvoice;
    private readonly CancellationTokenSource closing = new();
    private readonly List<SettingsPage> pages = [];
    private readonly TabControl tabs;
    private readonly Label status;
    private readonly ListView findings;
    private readonly Button save;
    private bool busy;
    private bool disposed;

    /// <param name="presenter">The logic of the window.</param>
    /// <param name="ask">Asks the user to confirm; the task dialog of Windows if <see langword="null"/>.</param>
    /// <param name="pickInvoice">Asks for the invoice a letterhead is taken from; the file dialog of Windows if <see langword="null"/>.</param>
    public SettingsForm(SettingsPresenter presenter, Func<IWin32Window, ConfirmContent, bool>? ask = null, Func<IWin32Window, string?>? pickInvoice = null)
    {
        ArgumentNullException.ThrowIfNull(presenter);
        this.presenter = presenter;
        this.ask = ask ?? ConfirmDialog.Ask;
        this.pickInvoice = pickInvoice ?? PickInvoice;
        var title = DesktopText.Get("Settings_Title");
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Name = "settingsDialog";
        Text = title;
        AccessibleName = title;
        Font = Theme.Body;
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
        MinimizeBox = false;
        ShowInTaskbar = false;
        KeyPreview = true;
        StartPosition = FormStartPosition.CenterParent;
        this.FitToScreen(new Size(PreferredWidth, PreferredHeight), new Size(110 * Spacing.Unit, 65 * Spacing.Unit));

        tabs = new TabControl { Name = "settingsTabs", AccessibleName = title, Dock = DockStyle.Fill, Margin = Padding.Empty };
        // Another tab may have changed what a tab shows, e.g. the text of the tenant that a country uses.
        tabs.SelectedIndexChanged += async (_, _) => await ShowPageAsync().ConfigureAwait(true);
        findings = BuildFindings();
        var findingsGroup = new GroupBox
        {
            Name = "settingsFindingsGroup",
            Text = DesktopText.Get("Settings_FindingsGroup"),
            AccessibleName = DesktopText.Get("Settings_FindingsGroup"),
            Dock = DockStyle.Fill,
            Margin = new Padding(0, Spacing.Small, 0, 0),
            Padding = new Padding(Spacing.Small, Spacing.Half, Spacing.Small, Spacing.Small),
        };
        findingsGroup.Controls.Add(findings);
        status = new Label
        {
            Name = "settingsStatus",
            Text = DesktopText.Get("Settings_Loading"),
            AccessibleName = DesktopText.Get("Settings_Loading"),
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, Spacing.Half, Spacing.Small, 0),
        };
        save = Button("saveSettings", "Settings_Save");
        save.Enabled = false;
        save.Click += async (_, _) => await SaveAsync().ConfigureAwait(true);
        var close = Button("closeSettings", "Settings_Close");
        close.DialogResult = DialogResult.Cancel;
        AcceptButton = save;
        CancelButton = close;
        var foot = new TableLayoutPanel
        {
            Name = "settingsFoot",
            AccessibleName = title,
            AutoSize = true,
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Margin = new Padding(0, Spacing.Small, 0, 0),
        };
        foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        foot.Controls.Add(status, 0, 0);
        foot.Controls.Add(save, 1, 0);
        foot.Controls.Add(close, 2, 0);

        var root = new TableLayoutPanel
        {
            Name = "settingsRoot",
            AccessibleName = title,
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = Theme.All(Spacing.Small),
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 20 * Spacing.Unit));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(tabs, 0, 0);
        root.Controls.Add(findingsGroup, 0, 1);
        root.Controls.Add(foot, 0, 2);
        Controls.Add(root);
        Shown += async (_, _) => await LoadAsync().ConfigureAwait(true);
        ResumeLayout(performLayout: true);
    }

    /// <summary>Shows what the presenter has, after its draft was changed from outside the window (screenshots).</summary>
    internal void ShowDraft()
    {
        ShowTabs();
        ShowState(string.Empty);
    }

    /// <inheritdoc/>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.S))
        {
            save.PerformClick();
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    /// <inheritdoc/>
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        // While the settings are being written the window stays, so that the user sees how it ended.
        if (busy || (presenter.HasChanges && !ask(this, SettingsPresenter.DiscardConfirmation())))
        {
            e.Cancel = true;
        }

        base.OnFormClosing(e);
        if (!e.Cancel)
        {
            closing.Cancel();
        }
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
        var button = new Button { Name = name, Text = DesktopText.Get(textKey), AccessibleName = DesktopText.Get(textKey), Margin = new Padding(Spacing.Small, 0, 0, 0) };
        Theme.StyleSecondary(button);
        return button;
    }

    private ListView BuildFindings()
    {
        var view = new ListView
        {
            Name = "settingsFindings",
            AccessibleName = DesktopText.Get("Settings_FindingsGroup"),
            AccessibleRole = AccessibleRole.List,
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            HeaderStyle = ColumnHeaderStyle.Nonclickable,
            ShowItemToolTips = true,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Theme.Window,
            ForeColor = Theme.Text,
        };
        view.Columns.Add(new ColumnHeader { Name = "colFindingSymbol", Text = string.Empty });
        view.Columns.Add(new ColumnHeader { Name = "colFindingPlace", Text = DesktopText.Get("Settings_ColPlace") });
        view.Columns.Add(new ColumnHeader { Name = "colFindingText", Text = DesktopText.Get("Settings_ColFinding") });
        view.KeepColumnsFitted(() => FitColumns(view));
        view.ItemActivate += (_, _) => GoToFinding();
        return view;
    }

    // Also after the findings changed: a vertical scroll bar takes some of the width.
    private void FitColumns(ListView view)
    {
        var symbol = LogicalToDeviceUnits(3 * Spacing.Unit);
        var rest = Math.Max(0, view.ClientSize.Width - symbol);
        view.Columns[0].Width = symbol;
        view.Columns[1].Width = rest * 30 / 100;
        view.Columns[2].Width = rest - view.Columns[1].Width;
    }

    // Double click or Enter on a finding goes to its value.
    private void GoToFinding()
    {
        if (findings.SelectedItems.Count == 0 || findings.SelectedItems[0].Tag is not SettingsFindingView { Tab: >= 0 } finding)
        {
            return;
        }

        tabs.SelectedIndex = finding.Tab;
        pages[finding.Tab].GoTo(finding.Row, finding.Field);
    }

    private async Task LoadAsync()
    {
        await RunAsync(() => presenter.LoadAsync(closing.Token), "Settings_LoadFailed").ConfigureAwait(true);
    }

    private static string? PickInvoice(IWin32Window owner)
    {
        using var dialog = new OpenFileDialog
        {
            Title = DesktopText.Get("Settings_LetterheadPick"),
            Filter = DesktopText.Get("Documents_OpenFilter"),
            CheckFileExists = true,
        };
        return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.FileName : null;
    }

    private async Task TakeLetterheadAsync()
    {
        if (!busy && pickInvoice(this) is { } path)
        {
            await RunAsync(() => presenter.TakeLetterheadAsync(path, closing.Token), "Settings_LetterheadReadFailed").ConfigureAwait(true);
        }
    }

    private async Task SaveAsync()
    {
        if (busy || !presenter.CanSave || !ask(this, presenter.SaveConfirmation()))
        {
            return;
        }

        var end = SettingsSaveEnd.Failed;
        await RunAsync(async () => end = await presenter.SaveAsync(closing.Token).ConfigureAwait(true), "Settings_SaveFailed").ConfigureAwait(true);
        if (end == SettingsSaveEnd.Conflict && !IsDisposed && ask(this, SettingsPresenter.ReloadConfirmation()))
        {
            await LoadAsync().ConfigureAwait(true);
        }
    }

    // Reads or writes in the background; nothing can be changed meanwhile, and whatever goes wrong is said in the window.
    private async Task RunAsync(Func<Task> work, string failureKey)
    {
        busy = true;
        tabs.Enabled = false;
        save.Enabled = false;
        var failure = string.Empty;
        try
        {
            await work().ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return;
        }
#pragma warning disable CA1031 // An unexpected failure is shown in the window; the draft is still there.
        catch (Exception)
#pragma warning restore CA1031
        {
            failure = DesktopText.Get(failureKey);
        }
        finally
        {
            busy = false;
        }

        if (!IsDisposed)
        {
            ShowTabs();
            ShowState(failure);
            await ShowPageAsync().ConfigureAwait(true);
        }
    }

    private async Task ShowPageAsync()
    {
        var index = tabs.SelectedIndex;
        if (busy || index < 0 || index >= pages.Count || index >= presenter.Tabs.Count)
        {
            return;
        }

        var tab = presenter.Tabs[index];
        pages[index].ShowTab(tab);
        if (tab is not TenantTab tenant)
        {
            return;
        }

        try
        {
            await tenant.ReadLogoAsync(closing.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return;
        }
#pragma warning disable CA1031 // The preview is only shown; an unexpected failure leaves it as it was.
        catch (Exception)
#pragma warning restore CA1031
        {
            return;
        }

        // Without a running message loop (tests, screenshot tool) the reading ends on another thread; the controls belong to this one.
        if (InvokeRequired)
        {
            BeginInvoke(() => pages[index].ShowTab(tab));
        }
        else if (!IsDisposed)
        {
            pages[index].ShowTab(tab);
        }
    }

    private void ShowTabs()
    {
        for (var index = 0; index < presenter.Tabs.Count; index++)
        {
            if (index < pages.Count)
            {
                pages[index].ShowTab(presenter.Tabs[index]);
                continue;
            }

            var page = new SettingsPage(presenter.Tabs[index]);
            page.Edited += (_, _) => ShowState(string.Empty);
            page.LetterheadRequested += async (_, _) => await TakeLetterheadAsync().ConfigureAwait(true);
            pages.Add(page);
            tabs.TabPages.Add(page);
        }

        tabs.Enabled = presenter.Tabs.Count > 0;
    }

    private void ShowState(string failure)
    {
        var problem = failure.Length > 0 ? failure : presenter.Problem;
        var text = problem is not null
            ? DesktopText.Format("Settings_Problem", DesktopText.Get("Symbol_Problem"), problem)
            : presenter.Notice.Length > 0 ? presenter.Notice : presenter.Status;
        status.Text = text;
        status.AccessibleName = text.Length > 0 ? text : Text;
        save.Enabled = presenter.CanSave;
        findings.BeginUpdate();
        findings.Items.Clear();
        foreach (var finding in presenter.Findings)
        {
            findings.Items.Add(new ListViewItem([finding.Symbol, finding.Place, finding.Text]) { ToolTipText = finding.Text, Tag = finding });
        }

        if (findings.Items.Count == 0 && problem is null)
        {
            findings.Items.Add(new ListViewItem([string.Empty, DesktopText.Get("Settings_NoFindings"), string.Empty]));
        }

        findings.EndUpdate();
        FitColumns(findings);
    }
}
