using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.Shell;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop;

/// <summary>
/// The main window. In this first step it shows the header, an empty state and the status bar; tenant, document list,
/// invoice and findings follow in the next steps (<c>docs/ui-guidelines.md</c> 3). It only lays out <see cref="MainWindowState"/>.
/// </summary>
internal sealed class MainForm : Form
{
    private readonly ToolTip toolTip = new();

    public MainForm(MainWindowState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = state.WindowTitle;
        AccessibleName = state.WindowTitle;
        Font = Theme.Body;
        BackColor = Theme.Window;
        ForeColor = Theme.Text;
        MinimumSize = new Size(1280, 720);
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

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            toolTip.Dispose();
        }

        base.Dispose(disposing);
    }

    private static TableLayoutPanel BuildHeader(MainWindowState state)
    {
        var header = new TableLayoutPanel
        {
            Name = "header",
            AccessibleName = DesktopText.Get("Main_HeaderName"),
            AccessibleRole = AccessibleRole.Grouping,
            Dock = DockStyle.Fill,
            AutoSize = true,
            BackColor = Theme.Surface,
            ColumnCount = 1,
            RowCount = 1,
            Margin = Padding.Empty,
            Padding = new Padding(Spacing.Medium, Spacing.Small, Spacing.Medium, Spacing.Small),
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        // The tenant logo box (48 px high) comes with the tenant selection; until then the row keeps its height.
        header.Controls.Add(new Label
        {
            Name = "headerTitle",
            Text = state.HeaderTitle,
            AccessibleName = state.HeaderTitle,
            Font = Theme.HeaderTitle,
            ForeColor = Theme.Text,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            MinimumSize = new Size(0, Spacing.HeaderLogoHeight),
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = Padding.Empty,
        });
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

        var status = new Label
        {
            Name = "statusText",
            Text = state.StatusText,
            AccessibleName = state.StatusText,
            ForeColor = state.StatusIsProblem ? Theme.Text : Theme.TextMuted,
            AutoSize = false,
            AutoEllipsis = true,
            Dock = DockStyle.Fill,

            // The row takes its height from the version label (one line); a minimal height here keeps long texts on one line, cut with „…“.
            Height = 1,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = Padding.Empty,
        };

        // Long paths are cut with „…“; the tooltip shows the whole text.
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
