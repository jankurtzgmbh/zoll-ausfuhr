using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop;

/// <summary>
/// The dialog „Angaben ergänzen“ (plan D6): Colli, Ladungsträger, Fracht, Ausgangszollstelle, Warenort, Präferenzerklärung je Rechnung and the
/// Eigenmasse of rows that print none, in one window in the look of the main window. The cursor starts at the first value the check lacks, Enter
/// applies, Esc cancels. The form builds what <see cref="ManualEntriesPresenter"/> lays out and holds no rule.
/// </summary>
internal sealed class ManualEntriesForm : Form
{
    private const int InputWidth = 18 * Spacing.Unit;
    private const int WideInputWidth = 40 * Spacing.Unit;
    private const int CaptionWidth = 32 * Spacing.Unit;
    private const int HintWidth = 28 * Spacing.Unit;

    private readonly ManualEntriesLayout layout;
    private readonly Dictionary<(EntryField Field, int Index), (Control Input, Label Problem)> fields = [];
    private readonly Dictionary<(EntryField Field, int Index), (Label Side, bool Missing, string Hint)> sides = [];
    private readonly List<TextBox> statements = [];
    private readonly List<TextBox> masses = [];
    private TextBox packages = null!;
    private CheckBox repacked = null!;
    private TextBox carriers = null!;
    private TextBox freight = null!;
    private TextBox office = null!;
    private ComboBox location = null!;

    public ManualEntriesForm(ManualEntriesLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        this.layout = layout;
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = layout.Title;
        AccessibleName = layout.Title;
        Font = Theme.Body;
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        KeyPreview = true;

        var apply = new Button { Name = "applyEntries", Text = DesktopText.Get("Entries_Apply"), AccessibleName = DesktopText.Get("Entries_Apply"), DialogResult = DialogResult.None };
        var cancel = new Button { Name = "cancelEntries", Text = DesktopText.Get("Entries_Cancel"), AccessibleName = DesktopText.Get("Entries_Cancel"), DialogResult = DialogResult.Cancel };
        Theme.StylePrimary(apply);
        Theme.StyleSecondary(cancel);
        apply.Click += (_, _) => Apply();
        AcceptButton = apply;
        CancelButton = cancel;

        var content = new TableLayoutPanel
        {
            Name = "entriesContent",
            AccessibleName = layout.Title,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            Dock = DockStyle.Top,
            Margin = Padding.Empty,
            Padding = Theme.All(Spacing.Small),
        };
        content.Controls.Add(BuildPackages());
        if (layout.Declarations.Count > 0)
        {
            content.Controls.Add(BuildDeclarations());
        }

        content.Controls.Add(BuildShipment());
        content.Controls.Add(BuildStatements());
        if (layout.NetMasses.Count > 0)
        {
            content.Controls.Add(BuildNetMasses());
        }

        var scroll = new Panel
        {
            Name = "entriesScroll",
            AccessibleName = layout.Title,
            AutoScroll = true,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
        };
        scroll.Controls.Add(content);

        var buttons = new FlowLayoutPanel
        {
            Name = "entriesButtons",
            AccessibleName = DesktopText.Get("Entries_Apply"),
            AutoSize = true,
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = Theme.All(Spacing.Small),
        };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(apply);

        Controls.Add(scroll);
        Controls.Add(buttons);
        ResumeLayout(performLayout: true);

        // The dialog is as high as its content, but never higher than the screen leaves room for; the rest scrolls.
        var wanted = content.PreferredSize.Width + SystemInformation.VerticalScrollBarWidth;
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize = new Size(
            Math.Min(wanted, area.Width - 40),
            Math.Min(content.PreferredSize.Height + buttons.PreferredSize.Height, area.Height - 120));
        Shown += (_, _) => FocusField(layout.FirstFocus, 0);
    }

    /// <summary>Gets what the user entered, after „Übernehmen“; <see langword="null"/> if the dialog was cancelled.</summary>
    public ManualInput? Result { get; private set; }

    internal bool TryApply() => CheckInput();

    private void Apply()
    {
        if (CheckInput())
        {
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    private bool CheckInput()
    {
        foreach (var (_, problem) in fields.Values)
        {
            problem.Text = string.Empty;
            problem.Visible = false;
        }

        var draft = new ManualEntriesDraft
        {
            Packages = packages.Text,
            Repacked = repacked.Checked,
            LoadCarriers = carriers.Text,
            Freight = freight.Text,
            ExitCustomsOffice = office.Text,
            GoodsLocationIndex = location.SelectedIndex,
            Declarations = [.. declarationBoxes.Select(row => new DeclarationDraft(row.Packages.Text, row.Carriers.Text, row.Freight.Text))],
            Statements = [.. statements.Select(box => box.Text)],
            NetMasses = [.. masses.Select(box => box.Text)],
        };
        var result = ManualEntriesPresenter.Validate(layout, draft);

        // „fehlt“ only stands beside a field that is still empty; a value that was typed wrongly has its own message.
        foreach (var (key, (side, missing, hint)) in sides)
        {
            var empty = fields[key].Input is not TextBox box || string.IsNullOrWhiteSpace(box.Text);
            side.Text = SideText(missing && empty, hint);
            side.ForeColor = missing && empty ? Theme.Text : Theme.TextMuted;
        }

        if (result.Input is null)
        {
            foreach (var problem in result.Problems)
            {
                if (fields.TryGetValue((problem.Field, problem.Index), out var field))
                {
                    field.Problem.Text = DesktopText.Format("Entries_ProblemLine", problem.Text);
                    field.Problem.AccessibleName = problem.Text;
                    field.Problem.Visible = true;
                }
            }

            FocusField(result.Problems[0].Field, result.Problems[0].Index);
            return false;
        }

        Result = result.Input;
        return true;
    }

    private void FocusField(EntryField field, int index)
    {
        if (fields.TryGetValue((field, index), out var target))
        {
            // Select makes it the active control of the form even if Windows has not activated the form (yet); focus follows with the activation.
            target.Input.Select();
            if (target.Input is TextBox box)
            {
                box.SelectAll();
            }
        }
    }

    private readonly List<(TextBox Packages, TextBox Carriers, TextBox Freight)> declarationBoxes = [];

    // A document that the tenant declares invoice by invoice: Colli, Ladungsträger and Fracht belong to each declaration, so they are asked for per invoice.
    private GroupBox BuildDeclarations()
    {
        var grid = Grid("declarationsGrid", DesktopText.Get("Entries_GroupDeclarations"));
        for (var row = 0; row < layout.Declarations.Count; row++)
        {
            var declaration = layout.Declarations[row];
            var rowPackages = Input("entryDeclarationPackages" + row, DesktopText.Format("Entries_DeclarationPackages", declaration.Invoice), declaration.Packages, InputWidth);
            AddRow(grid, EntryField.DeclarationPackages, row, DesktopText.Format("Entries_DeclarationPackages", declaration.Invoice), rowPackages, declaration.PackagesMissing, string.Empty);
            var rowCarriers = Input("entryDeclarationLoadCarriers" + row, DesktopText.Format("Entries_DeclarationCarriers", declaration.Invoice), declaration.LoadCarriers, InputWidth);
            AddRow(grid, EntryField.DeclarationLoadCarriers, row, DesktopText.Format("Entries_DeclarationCarriers", declaration.Invoice), rowCarriers, declaration.LoadCarriersMissing, DesktopText.Get("Entries_LoadCarriersHint"));
            var rowFreight = Input("entryDeclarationFreight" + row, DesktopText.Format("Entries_DeclarationFreight", declaration.Invoice), declaration.Freight, InputWidth);
            AddRow(grid, EntryField.DeclarationFreight, row, DesktopText.Format("Entries_DeclarationFreight", declaration.Invoice), rowFreight, missing: false, DesktopText.Get("Entries_FreightHint"));
            declarationBoxes.Add((rowPackages, rowCarriers, rowFreight));
        }

        return Frame(grid);
    }

    private GroupBox BuildPackages()
    {
        var grid = Grid("packagesGrid", DesktopText.Get("Entries_GroupPackages"));
        packages = Input("entryPackages", DesktopText.Get("Entries_Packages"), layout.Packages, InputWidth);
        carriers = Input("entryLoadCarriers", DesktopText.Get("Entries_LoadCarriers"), layout.LoadCarriers, InputWidth);
        freight = Input("entryFreight", DesktopText.Get("Entries_Freight"), layout.Freight, InputWidth);
        if (layout.Declarations.Count == 0)
        {
            AddRow(grid, EntryField.Packages, 0, DesktopText.Get("Entries_Packages"), packages, layout.PackagesMissing, string.Empty);
        }
        repacked = new CheckBox
        {
            Name = "entryRepacked",
            Text = DesktopText.Get("Entries_Repacked"),
            AccessibleName = DesktopText.Get("Entries_Repacked"),
            Checked = layout.Repacked,
            AutoSize = true,
            Margin = new Padding(0, Spacing.Half, 0, Spacing.Half),
        };
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.Controls.Add(repacked, 1, grid.RowCount++);
        if (layout.Declarations.Count == 0)
        {
            AddRow(grid, EntryField.LoadCarriers, 0, DesktopText.Get("Entries_LoadCarriers"), carriers, layout.LoadCarriersMissing, DesktopText.Get("Entries_LoadCarriersHint"));
        }

        return Frame(grid);
    }

    private GroupBox BuildShipment()
    {
        var grid = Grid("shipmentGrid", DesktopText.Get("Entries_GroupShipment"));
        if (layout.Declarations.Count == 0)
        {
            AddRow(grid, EntryField.Freight, 0, DesktopText.Get("Entries_Freight"), freight, missing: false, DesktopText.Get("Entries_FreightHint"));
        }

        office = Input("entryExitOffice", DesktopText.Get("Entries_ExitOffice"), layout.ExitCustomsOffice, InputWidth);
        office.CharacterCasing = CharacterCasing.Upper;
        AddRow(grid, EntryField.ExitCustomsOffice, 0, DesktopText.Get("Entries_ExitOffice"), office, layout.ExitCustomsOfficeMissing, DesktopText.Get("Entries_ExitOfficeHint"));
        location = new ComboBox
        {
            Name = "entryLocation",
            AccessibleName = DesktopText.Get("Entries_Location"),
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = WideInputWidth / 2,
            Margin = new Padding(0, Spacing.Half, Spacing.Small, Spacing.Half),
        };
        location.Items.AddRange([.. layout.GoodsLocations]);
        location.SelectedIndex = Math.Clamp(layout.GoodsLocationIndex, 0, Math.Max(0, location.Items.Count - 1));
        AddRow(grid, EntryField.GoodsLocation, 0, DesktopText.Get("Entries_Location"), location, missing: false, string.Empty);
        return Frame(grid);
    }

    private GroupBox BuildStatements()
    {
        var grid = Grid("statementsGrid", DesktopText.Get("Entries_GroupStatements"));
        for (var row = 0; row < layout.Statements.Count; row++)
        {
            var statement = layout.Statements[row];
            var caption = statement.Destination.Length > 0
                ? DesktopText.Format("Entries_StatementDestination", statement.Invoice, statement.Destination)
                : DesktopText.Format("Entries_StatementInvoice", statement.Invoice);
            var box = new TextBox
            {
                Name = "entryStatement" + row,
                AccessibleName = caption,
                Text = statement.Text,
                Multiline = true,
                AcceptsReturn = false,
                WordWrap = true,
                ScrollBars = ScrollBars.Vertical,
                Width = WideInputWidth,
                Height = 4 * Spacing.Unit * 3,
                Margin = new Padding(0, Spacing.Half, Spacing.Small, Spacing.Half),
            };
            statements.Add(box);
            var hint = statement.DefaultText.Length > 0
                ? DesktopText.Format("Entries_StatementDefault", statement.DefaultText) + Environment.NewLine + DesktopText.Get("Entries_StatementHint")
                : DesktopText.Get("Entries_StatementNoDefault") + Environment.NewLine + DesktopText.Get("Entries_StatementHint");
            AddRow(grid, EntryField.Statement, row, caption, box, missing: false, hint);
        }

        return Frame(grid);
    }

    private GroupBox BuildNetMasses()
    {
        var grid = Grid("netMassGrid", DesktopText.Get("Entries_GroupNetMasses"));
        for (var row = 0; row < layout.NetMasses.Count; row++)
        {
            var item = layout.NetMasses[row];
            var many = layout.Statements.Count > 1;
            var caption = many
                ? DesktopText.Format("Entries_NetMassRowInvoice", item.Invoice, item.Position, item.Description).TrimEnd(' ', ':')
                : DesktopText.Format("Entries_NetMassRow", item.Position, item.Description).TrimEnd(' ', ':');
            var box = Input("entryNetMass" + row, caption, item.Text, InputWidth);
            masses.Add(box);
            AddRow(grid, EntryField.NetMass, row, caption, box, missing: item.Text.Length == 0, DesktopText.Get("Entries_NetMassHint"));
        }

        return Frame(grid);
    }

    private static TableLayoutPanel Grid(string name, string accessibleName)
    {
        var grid = new TableLayoutPanel
        {
            Name = name,
            AccessibleName = accessibleName,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 3,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        return grid;
    }

    private static GroupBox Frame(TableLayoutPanel grid)
    {
        var frame = new GroupBox
        {
            Name = grid.Name + "Group",
            Text = grid.AccessibleName,
            AccessibleName = grid.AccessibleName,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Top,
            Margin = new Padding(0, 0, 0, Spacing.Small),
            Padding = new Padding(Spacing.Small, Spacing.Half, Spacing.Small, Spacing.Small),
        };
        frame.Controls.Add(grid);
        return frame;
    }

    private static string SideText(bool missing, string hint)
    {
        var marker = missing ? DesktopText.Get("Documents_SymbolMissing") + " " + DesktopText.Get("Entries_Missing") : string.Empty;
        return marker.Length > 0 && hint.Length > 0 ? marker + "   " + hint : marker.Length > 0 ? marker : hint;
    }

    private static TextBox Input(string name, string accessibleName, string text, int width) => new()
    {
        Name = name,
        AccessibleName = accessibleName,
        Text = text,
        Width = width,
        Margin = new Padding(0, Spacing.Half, Spacing.Small, Spacing.Half),
    };

    // One row: caption, input, then the hint of the value (and „✖ fehlt“ where the check lacks it); a problem with the typed value shows in its own line below.
    private void AddRow(TableLayoutPanel grid, EntryField field, int index, string caption, Control input, bool missing, string hint)
    {
        var row = grid.RowCount++;
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.Controls.Add(
            new Label { Text = caption, AccessibleName = caption, AutoSize = true, MaximumSize = new Size(CaptionWidth, 0), Anchor = AnchorStyles.Left, Margin = new Padding(0, Spacing.Half, Spacing.Medium, Spacing.Half) }, 0, row);
        grid.Controls.Add(input, 1, row);
        var side = SideText(missing, hint);
        var sideLabel = new Label
        {
            Name = "side_" + field + index,
            Text = side,
            AccessibleName = caption + ": " + (hint.Length > 0 ? hint : DesktopText.Get("Entries_Missing")),
            AutoSize = true,
            MaximumSize = new Size(HintWidth, 0),
            ForeColor = missing ? Theme.Text : Theme.TextMuted,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, Spacing.Half, 0, Spacing.Half),
        };
        grid.Controls.Add(sideLabel, 2, row);
        sides[(field, index)] = (sideLabel, missing, hint);
        var problem = new Label
        {
            Name = "problem_" + field + index,
            AccessibleName = caption,
            AutoSize = true,
            MaximumSize = new Size(WideInputWidth + HintWidth, 0),
            ForeColor = Theme.Text,
            Visible = false,
            Margin = new Padding(0, 0, 0, Spacing.Half),
        };
        var problemRow = grid.RowCount++;
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.Controls.Add(problem, 1, problemRow);
        grid.SetColumnSpan(problem, 2);
        fields[(field, index)] = (input, problem);
    }
}
