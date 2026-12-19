using System.ComponentModel;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.Shell;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop;

/// <summary>
/// The main window. So far it shows the header with the tenant (logo, name, code, „Mandant wechseln …“), an empty state and the
/// status bar; document list, invoice and findings follow in the next steps (<c>docs/ui-guidelines.md</c> 3).
/// It only lays out <see cref="MainWindowState"/>.
/// </summary>
internal sealed class MainForm : Form
{
    private readonly ToolTip toolTip = new();
    private readonly bool canSwitchTenant;

    /// <summary>Gets the minimum window size of the guidelines in logical pixels. Windows lowers it on a screen that is smaller.</summary>
    public static Size MinimumLogicalSize { get; } = new(1280, 720);

    public MainForm(MainWindowState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        canSwitchTenant = state.Tenant is not null;
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = state.WindowTitle;
        AccessibleName = state.WindowTitle;
        Font = Theme.Body;
        BackColor = Theme.Window;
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
            RowCount = 5,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 1f));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 1f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(BuildHeader(state), 0, 0);
        root.Controls.Add(Separator("headerLine"), 0, 1);
        root.Controls.Add(BuildContent(state), 0, 2);
        root.Controls.Add(Separator("statusLine"), 0, 3);
        root.Controls.Add(BuildStatusBar(state), 0, 4);
        Controls.Add(root);
        ResumeLayout(performLayout: true);
    }

    /// <summary>Raised when the user wants to switch to another tenant (button or Strg+M). The host shows the selection.</summary>
    public event EventHandler? SwitchTenantRequested;

    /// <summary>Gets or sets how many documents are in the list. A switch empties it, so the host asks first if there are any.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int OpenDocumentCount { get; set; }

    /// <inheritdoc/>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.M) && canSwitchTenant)
        {
            SwitchTenantRequested?.Invoke(this, EventArgs.Empty);
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            toolTip.Dispose();
        }

        base.Dispose(disposing);
    }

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
            ColumnCount = 3,
            RowCount = 1,
            Margin = Padding.Empty,
            Padding = new Padding(Spacing.Medium, Spacing.Small, Spacing.Medium, Spacing.Small),
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        // The logo box is 48 px high and at most 200 px wide; without a logo the box is not shown (ui-guidelines 2.1).
        // A file that passed the header check but cannot be decoded is reported like a rejected one.
        var subtitle = state.TenantSubtitle;
        var subtitleIsProblem = state.TenantSubtitleIsProblem;
        if (state.Tenant?.Logo is { } logo)
        {
            var box = new LogoBox(logo, DesktopText.Format("Tenant_LogoAccessible", state.Tenant.DisplayName))
            {
                Name = "headerLogo",
                BackColor = Theme.Surface,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 0, Spacing.Medium, 0),
            };
            if (box.IsDecoded)
            {
                header.Controls.Add(box, 0, 0);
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

        var names = new TableLayoutPanel
        {
            Name = "headerNames",
            AccessibleName = state.HeaderTitle,
            AccessibleRole = AccessibleRole.Grouping,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 2,
            Anchor = AnchorStyles.Left,
            Margin = Padding.Empty,
            MinimumSize = new Size(0, Spacing.HeaderLogoHeight),
        };
        names.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        names.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        names.Controls.Add(
            new Label
            {
                Name = "headerTitle",
                Text = state.HeaderTitle,
                AccessibleName = state.HeaderTitle,
                Font = Theme.HeaderTitle,
                ForeColor = Theme.Text,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = Padding.Empty,
            },
            0,
            0);
        if (subtitle.Length > 0)
        {
            names.Controls.Add(
                new Label
                {
                    Name = "headerSubtitle",
                    Text = subtitle,
                    AccessibleName = subtitle,
                    ForeColor = subtitleIsProblem ? Theme.Text : Theme.TextMuted,
                    AutoSize = true,
                    Anchor = AnchorStyles.Left,
                    Margin = Padding.Empty,
                },
                0,
                1);
        }

        header.Controls.Add(names, 1, 0);

        if (state.Tenant is not null)
        {
            var switchButton = new Button
            {
                Name = "switchTenant",
                Text = state.SwitchTenantText,
                AccessibleName = state.SwitchTenantText,
                Anchor = AnchorStyles.Right,
                Margin = new Padding(Spacing.Medium, 0, 0, 0),
            };
            Theme.StyleSecondary(switchButton);
            switchButton.Click += (_, _) => SwitchTenantRequested?.Invoke(this, EventArgs.Empty);
            toolTip.SetToolTip(switchButton, state.SwitchTenantToolTip);
            header.Controls.Add(switchButton, 2, 0);
        }

        return header;
    }

    private static TableLayoutPanel BuildContent(MainWindowState state)
    {
        var content = new TableLayoutPanel
        {
            Name = "content",
            AccessibleName = DesktopText.Get("Main_ContentName"),
            AccessibleRole = AccessibleRole.Grouping,
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 3,
            Margin = Padding.Empty,
            Padding = Theme.All(Spacing.Large),
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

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
            Margin = Padding.Empty,
        });
        content.Controls.Add(empty, 1, 1);
        return content;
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
            ColumnCount = 3,
            RowCount = 1,
            Margin = Padding.Empty,
            Padding = new Padding(Spacing.Medium, Spacing.Half, Spacing.Medium, Spacing.Half),
        };
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        // A problem is marked with a symbol and its words, never by colour alone.
        var symbolName = DesktopText.Get("Main_StatusProblemSymbolName");
        bar.Controls.Add(
            new Label
            {
                Name = "statusSymbol",
                Text = DesktopText.Get("Symbol_Problem"),
                AccessibleName = symbolName,
                ForeColor = Theme.StatusMissing,
                AutoSize = true,
                Visible = state.StatusIsProblem,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 0, Spacing.Half, 0),
            },
            0,
            0);

        // Always one line: a long path is cut with „…“, the tooltip shows the whole text.
        var status = new SingleLineLabel
        {
            Name = "statusText",
            Text = state.StatusText,
            AccessibleName = state.StatusText,
            ForeColor = state.StatusIsProblem ? Theme.Text : Theme.TextMuted,
            BackColor = Theme.Surface,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
        };

        toolTip.SetToolTip(status, state.StatusToolTip);
        bar.Controls.Add(status, 1, 0);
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
            2,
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
