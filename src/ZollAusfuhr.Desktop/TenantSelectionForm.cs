using System.ComponentModel;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.Tenants;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop;

/// <summary>
/// The tenant selection (<c>docs/ui-guidelines.md</c> 3): one tile with logo and name per tenant. Arrow keys and Tab move between the
/// tiles, Enter or a click chooses, Esc closes without a choice. It lays out a <see cref="TenantSelectionState"/>; the tenants are read
/// by the presenter while the form already shows „Mandanten werden gelesen …“.
/// </summary>
internal sealed class TenantSelectionForm : Form
{
    private readonly ToolTip toolTip = new();
    private readonly Label heading = new();
    private readonly Label text = new();
    private readonly Label noticeSymbol = new();
    private readonly Label notice = new();
    private readonly FlowLayoutPanel tiles = new();
    private readonly FlowLayoutPanel message = new();
    private readonly Label messageSymbol = new();
    private readonly Label messageText = new();
    private readonly ProgressBar progress = new();
    private readonly Button cancel = new();
    private string? initialId;

    public TenantSelectionForm(TenantSelectionState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = Theme.Body;
        BackColor = Theme.Window;
        ForeColor = Theme.Text;
        MinimumSize = new Size(Spacing.TileWidth * 3, Spacing.TileHeight * 2);
        ClientSize = new Size(Spacing.TileWidth * 4 + Spacing.Large * 2, Spacing.TileHeight * 2 + Spacing.Large * 5);
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        CancelButton = cancel;

        var root = new TableLayoutPanel
        {
            Name = "root",
            AccessibleName = DesktopText.Get("Tenant_TilesName"),
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Margin = Padding.Empty,
            Padding = Theme.All(Spacing.Large),
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        heading.Name = "heading";
        heading.Font = Theme.Heading;
        heading.AutoSize = true;
        heading.Margin = new Padding(0, 0, 0, Spacing.Small);
        text.Name = "text";
        text.ForeColor = Theme.TextMuted;
        text.AutoSize = true;
        text.Margin = new Padding(0, 0, 0, Spacing.Medium);
        var head = new FlowLayoutPanel
        {
            Name = "head",
            AccessibleName = DesktopText.Get("Main_HeaderName"),
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            Margin = Padding.Empty,
        };
        head.Controls.Add(heading);
        head.Controls.Add(text);
        root.Controls.Add(head, 0, 0);

        var noticeRow = new FlowLayoutPanel
        {
            Name = "noticeRow",
            AccessibleName = DesktopText.Get("Tenant_SelectStatusName"),
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, Spacing.Medium),
        };
        noticeSymbol.Name = "noticeSymbol";
        noticeSymbol.Text = DesktopText.Get("Symbol_Problem");
        noticeSymbol.AccessibleName = DesktopText.Get("Main_StatusProblemSymbolName");
        noticeSymbol.ForeColor = Theme.StatusMissing;
        noticeSymbol.AutoSize = true;
        noticeSymbol.Margin = new Padding(0, 0, Spacing.Half, 0);
        notice.Name = "notice";
        notice.AutoSize = true;
        notice.MaximumSize = new Size(Spacing.TileWidth * 4, 0);
        notice.Margin = Padding.Empty;
        noticeRow.Controls.Add(noticeSymbol);
        noticeRow.Controls.Add(notice);
        root.Controls.Add(noticeRow, 0, 1);

        tiles.Name = "tiles";
        tiles.AccessibleName = DesktopText.Get("Tenant_TilesName");
        tiles.AccessibleRole = AccessibleRole.Grouping;
        tiles.Dock = DockStyle.Fill;
        tiles.AutoScroll = true;
        tiles.FlowDirection = FlowDirection.LeftToRight;
        tiles.WrapContents = true;
        tiles.Margin = Padding.Empty;
        message.Name = "message";
        message.AccessibleName = DesktopText.Get("Tenant_SelectStatusName");
        message.Dock = DockStyle.Fill;
        message.FlowDirection = FlowDirection.TopDown;
        message.WrapContents = false;
        message.Margin = Padding.Empty;
        var messageLine = new FlowLayoutPanel
        {
            Name = "messageLine",
            AccessibleName = DesktopText.Get("Tenant_SelectStatusName"),
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, Spacing.Small),
        };
        messageSymbol.Name = "messageSymbol";
        messageSymbol.Text = DesktopText.Get("Symbol_Problem");
        messageSymbol.AccessibleName = DesktopText.Get("Main_StatusProblemSymbolName");
        messageSymbol.ForeColor = Theme.StatusMissing;
        messageSymbol.AutoSize = true;
        messageSymbol.Margin = new Padding(0, 0, Spacing.Half, 0);
        messageText.Name = "messageText";
        messageText.AutoSize = true;
        messageText.MaximumSize = new Size(Spacing.TileWidth * 4, 0);
        messageText.Margin = Padding.Empty;
        messageLine.Controls.Add(messageSymbol);
        messageLine.Controls.Add(messageText);
        progress.Name = "progress";
        progress.AccessibleName = DesktopText.Get("Tenant_Loading");
        progress.Style = ProgressBarStyle.Marquee;
        progress.Width = LogicalToDeviceUnits(Spacing.TileWidth * 2);
        progress.Margin = Padding.Empty;
        message.Controls.Add(messageLine);
        message.Controls.Add(progress);

        // Tiles and message share one cell: a layout panel gives every control its own cell, so they sit in a panel of their own.
        var content = new Panel { Name = "content", AccessibleName = DesktopText.Get("Tenant_TilesName"), Dock = DockStyle.Fill, Margin = Padding.Empty };
        content.Controls.Add(tiles);
        content.Controls.Add(message);
        root.Controls.Add(content, 0, 2);

        cancel.Name = "cancel";
        cancel.Anchor = AnchorStyles.Right;
        cancel.DialogResult = DialogResult.Cancel;
        cancel.Margin = new Padding(0, Spacing.Medium, 0, 0);
        Theme.StyleSecondary(cancel);
        root.Controls.Add(cancel, 0, 3);

        Controls.Add(root);
        ApplyState(state);
        ResumeLayout(performLayout: true);
    }

    /// <summary>Gets the tenant the user chose, or <see langword="null"/> if the selection was closed without a choice.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ActiveTenant? Chosen { get; private set; }

    /// <summary>
    /// Gets or sets what happens with the choice while the selection is still on the screen. At the start the main window is opened here,
    /// so that the application does not disappear between the two windows.
    /// </summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Action<ActiveTenant>? BeforeClose { get; set; }

    /// <summary>Shows a new state: the loading state first, then the tiles.</summary>
    public void SetState(TenantSelectionState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        SuspendLayout();
        ApplyState(state);
        ResumeLayout(performLayout: true);
        FocusInitialTile(state);
    }

    /// <inheritdoc/>
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (tiles.Visible)
        {
            tiles.Controls.OfType<TenantTile>().FirstOrDefault(t => t.TenantId == initialId)?.Focus();
        }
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

    private void ApplyState(TenantSelectionState state)
    {
        Text = state.WindowTitle;
        AccessibleName = state.WindowTitle;
        heading.Text = state.Heading;
        heading.AccessibleName = state.Heading;
        text.Text = state.Text;
        text.AccessibleName = state.Text;
        messageText.AccessibleName = state.Message ?? DesktopText.Get("Tenant_SelectStatusName");
        notice.Text = state.Notice ?? string.Empty;
        notice.AccessibleName = state.Notice ?? DesktopText.Get("Tenant_SelectStatusName");
        noticeSymbol.Parent!.Visible = state.Notice is not null;
        cancel.Text = state.CancelButton;
        cancel.AccessibleName = state.CancelButton;

        foreach (var old in tiles.Controls.OfType<TenantTile>().ToList())
        {
            tiles.Controls.Remove(old);
            old.Dispose();
        }

        initialId = state.InitialId;
        var showTiles = state.Message is null;
        tiles.Visible = showTiles;
        message.Visible = !showTiles;
        if (showTiles)
        {
            foreach (var tile in state.Tiles)
            {
                var control = new TenantTile(tile, toolTip);
                control.Chosen += OnChosen;
                tiles.Controls.Add(control);
            }
        }
        else
        {
            messageText.Text = state.Message;
            messageSymbol.Visible = state.MessageIsProblem;
            progress.Visible = state.IsLoading;
        }
    }

    private void FocusInitialTile(TenantSelectionState state)
    {
        var target = tiles.Controls.OfType<TenantTile>().FirstOrDefault(t => t.TenantId == state.InitialId);
        if (target is not null && Visible)
        {
            target.Focus();
        }
        else if (state.Message is not null && Visible)
        {
            cancel.Focus();
        }
    }

    private void OnChosen(object? sender, EventArgs e)
    {
        if (sender is TenantTile { Tenant: { } tenant })
        {
            Chosen = tenant;
            BeforeClose?.Invoke(tenant);
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
