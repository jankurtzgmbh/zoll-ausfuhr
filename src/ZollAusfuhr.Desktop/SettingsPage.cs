using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.SettingsDialog;
using ZollAusfuhr.Desktop.Presentation.Tenants;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop;

/// <summary>
/// A tab of the settings: the list of entries on the left, the values of the chosen entry on the right, or only the values for a tab without a
/// list. It builds its rows from <see cref="SettingsTab.Fields"/>, so a new value needs no change here. The tab „Mandant“ also shows the logo.
/// </summary>
internal sealed class SettingsPage : TabPage
{
    private const int CaptionWidth = 22 * Spacing.Unit;
    private const int InputWidth = 48 * Spacing.Unit;

    private readonly Dictionary<string, FieldControls> fields = new(StringComparer.Ordinal);
    private readonly ListView? list;
    private readonly Button? remove;
    private readonly TableLayoutPanel grid;
    private SettingsTab tab;
    private FlowLayoutPanel? preview;
    private (LogoView? Logo, string Note, string Name) previewed;
    private bool filling;

    public SettingsPage(SettingsTab tab)
    {
        ArgumentNullException.ThrowIfNull(tab);
        this.tab = tab;
        Name = "page_" + tab.Section;
        Text = tab.Title;
        AccessibleName = tab.Title;
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
        Padding = Theme.All(Spacing.Small);

        var intro = new Label
        {
            Name = "intro_" + tab.Section,
            Text = tab.Intro,
            AccessibleName = tab.Intro,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, Spacing.Small),
        };
        grid = BuildGrid();
        var scroll = new Panel
        {
            Name = "values_" + tab.Section,
            AccessibleName = tab.Title,
            AutoScroll = true,
            Dock = DockStyle.Fill,
            Margin = tab.HasList ? new Padding(Spacing.Medium, 0, 0, 0) : Padding.Empty,
        };
        if (tab is TenantTab)
        {
            preview = BuildPreview();
            scroll.Controls.Add(preview);
        }

        // Added last, so that it is docked above the logo preview.
        scroll.Controls.Add(grid);
        if (!tab.HasList)
        {
            var single = new TableLayoutPanel
            {
                Name = "layout_" + tab.Section,
                AccessibleName = tab.Title,
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = Padding.Empty,
            };
            single.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            single.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            single.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            single.Controls.Add(intro, 0, 0);
            single.Controls.Add(scroll, 0, 1);
            Controls.Add(single);
            ShowTab(tab);
            return;
        }

        list = BuildList();
        var add = Button("add_" + tab.Section, "Settings_Add");
        add.Click += (_, _) => AddEntry();
        remove = Button("remove_" + tab.Section, "Settings_Remove");
        remove.Click += (_, _) => RemoveEntry();
        var buttons = new FlowLayoutPanel
        {
            Name = "entryButtons_" + tab.Section,
            AccessibleName = tab.Title,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, Spacing.Half, 0, 0),
        };
        buttons.Controls.AddRange([add, remove]);

        var layout = new TableLayoutPanel
        {
            Name = "layout_" + tab.Section,
            AccessibleName = tab.Title,
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 3,
            Margin = Padding.Empty,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68f));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(intro, 0, 0);
        layout.SetColumnSpan(intro, 2);
        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(buttons, 0, 2);
        layout.Controls.Add(scroll, 1, 1);
        layout.SetRowSpan(scroll, 2);
        Controls.Add(layout);
        ShowTab(tab);
    }

    /// <summary>Raised after the user changed something, so that the window shows the findings and buttons again.</summary>
    public event EventHandler? Edited;

    /// <summary>Raised when the user wants to take a letterhead from an invoice; the window asks for the file.</summary>
    public event EventHandler? LetterheadRequested;

    /// <summary>Shows the tab, also another one with the same values after the settings were loaded again.</summary>
    public void ShowTab(SettingsTab current)
    {
        ArgumentNullException.ThrowIfNull(current);
        tab = current;
        ShowRows();
        ShowFields(typing: null);
        ShowPreview();
    }

    /// <summary>Goes to an entry and a value, for a finding.</summary>
    public void GoTo(int row, string field)
    {
        if (row >= 0)
        {
            tab.Select(row);
            ShowRows();
            ShowFields(typing: null);
        }

        if (fields.TryGetValue(field, out var controls) && controls.Input.Enabled)
        {
            controls.Input.Select();
        }
        else
        {
            list?.Select();
        }
    }

    private static Button Button(string name, string textKey)
    {
        var button = new Button { Name = name, Text = DesktopText.Get(textKey), AccessibleName = DesktopText.Get(textKey) };
        Theme.StyleSecondary(button);
        return button;
    }

    private ListView BuildList()
    {
        var view = new ListView
        {
            Name = "list_" + tab.Section,
            AccessibleName = tab.Title,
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
            Margin = Padding.Empty,
        };
        view.Columns.Add(new ColumnHeader { Name = "colSymbol", Text = string.Empty });
        view.Columns.Add(new ColumnHeader { Name = "colTitle", Text = tab.TitleColumn });
        view.Columns.Add(new ColumnHeader { Name = "colDetails", Text = tab.DetailsColumn });
        view.KeepColumnsFitted(FitColumns);
        view.SelectedIndexChanged += (_, _) =>
        {
            // A click on another line first reports that nothing is selected; the values stay until the new line comes.
            if (!filling && view.SelectedIndices.Count > 0)
            {
                tab.Select(view.SelectedIndices[0]);
                ShowFields(typing: null);
            }
        };
        view.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Delete)
            {
                e.Handled = true;
                RemoveEntry();
            }
        };
        return view;
    }

    private void FitColumns()
    {
        if (list is null)
        {
            return;
        }

        var symbol = LogicalToDeviceUnits(3 * Spacing.Unit);
        var rest = Math.Max(0, list.ClientSize.Width - symbol);
        list.Columns[0].Width = symbol;
        list.Columns[1].Width = rest * 55 / 100;
        list.Columns[2].Width = rest - list.Columns[1].Width;
    }

    private TableLayoutPanel BuildGrid()
    {
        var panel = new TableLayoutPanel
        {
            Name = "grid_" + tab.Section,
            AccessibleName = tab.Title,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            Dock = DockStyle.Top,
            Margin = Padding.Empty,
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var group = string.Empty;
        foreach (var field in tab.Fields)
        {
            if (field.Group != group)
            {
                group = field.Group;
                var heading = new Label
                {
                    Name = "group_" + field.Name,
                    Text = group,
                    AccessibleName = group,
                    AutoSize = true,
                    Font = Theme.BodyStrong,
                    Margin = new Padding(0, Spacing.Medium, 0, 0),
                };
                panel.Controls.Add(heading, 0, panel.RowCount++);
                panel.SetColumnSpan(heading, 2);
            }

            var controls = new FieldControls(Input(field), Note("hint_" + field.Name, Theme.TextMuted), Note("problem_" + field.Name, Theme.Text));
            fields.Add(field.Name, controls);
            var caption = field.Kind == SettingsInputKind.Check ? string.Empty : field.Label;
            panel.Controls.Add(
                new Label
                {
                    Name = "label_" + field.Name,
                    Text = caption,
                    AccessibleName = field.Label,
                    AutoSize = true,
                    MaximumSize = new Size(LogicalToDeviceUnits(CaptionWidth), 0),
                    MinimumSize = new Size(LogicalToDeviceUnits(CaptionWidth), 0),
                    Margin = new Padding(0, Spacing.Small, Spacing.Small, 0),
                },
                0,
                panel.RowCount);
            panel.Controls.Add(controls.Input, 1, panel.RowCount++);
            if (tab is GeneralTab && field.Name == GeneralTab.LetterheadsField)
            {
                var take = Button("takeLetterhead", "Settings_TakeLetterhead");
                take.AutoSize = true;
                take.Margin = new Padding(0, Spacing.Half, 0, 0);
                take.Click += (_, _) => LetterheadRequested?.Invoke(this, EventArgs.Empty);
                panel.Controls.Add(take, 1, panel.RowCount++);
            }

            panel.Controls.Add(controls.Hint, 1, panel.RowCount++);
            panel.Controls.Add(controls.Problem, 1, panel.RowCount++);
        }

        return panel;
    }

    // The page is built after the window was scaled, so its fixed sizes have to follow the resolution of the screen here.
    private Label Note(string name, Color color) => new()
    {
        Name = name,
        AutoSize = true,
        MaximumSize = new Size(LogicalToDeviceUnits(InputWidth), 0),
        ForeColor = color,
        Visible = false,
        Margin = Padding.Empty,
    };

    private Control Input(SettingsFieldView field)
    {
        var width = LogicalToDeviceUnits(InputWidth);
        Control input = field.Kind switch
        {
            SettingsInputKind.Check => new CheckBox { Text = field.Label, AutoSize = true },
            SettingsInputKind.Choice => new QuietComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = width },
            SettingsInputKind.Code => new QuietComboBox { DropDownStyle = ComboBoxStyle.DropDown, Width = width },
            SettingsInputKind.Lines => new TextBox { Multiline = true, AcceptsReturn = true, WordWrap = true, ScrollBars = ScrollBars.Vertical, Width = width, Height = LogicalToDeviceUnits(10 * Spacing.Unit) },
            SettingsInputKind.LongText => new TextBox { Multiline = true, AcceptsReturn = false, WordWrap = true, ScrollBars = ScrollBars.Vertical, Width = width, Height = LogicalToDeviceUnits(8 * Spacing.Unit) },
            _ => new TextBox { Width = width },
        };
        input.Name = "input_" + field.Name;
        input.AccessibleName = field.Label;
        input.Margin = new Padding(0, Spacing.Half, 0, 0);
        switch (input)
        {
            case CheckBox check:
                check.CheckedChanged += (_, _) => Change(field.Name, check.Checked ? SettingsFieldView.Yes : SettingsFieldView.No);
                break;
            case ComboBox { DropDownStyle: ComboBoxStyle.DropDownList } choice:
                choice.SelectedIndexChanged += (_, _) =>
                {
                    if (choice.SelectedItem is ChoiceItem item)
                    {
                        Change(field.Name, item.Choice.Value);
                    }
                };
                break;
            case ComboBox code:
                code.TextChanged += (_, _) => Change(field.Name, CodeOf(code));

                // The list shows code and name; the box keeps only the code. Windows sets the text after this event, so it is replaced afterwards.
                code.SelectionChangeCommitted += (_, _) => code.BeginInvoke(() =>
                {
                    code.Text = CodeOf(code);
                    code.SelectAll();
                });
                break;
            default:
                input.TextChanged += (_, _) => Change(field.Name, input.Text);
                break;
        }

        return input;
    }

    private static string CodeOf(ComboBox box) =>
        box.Items.Cast<ChoiceItem>().FirstOrDefault(item => item.Choice.Text == box.Text)?.Choice.Value ?? box.Text;

    private void Change(string field, string value)
    {
        if (filling)
        {
            return;
        }

        tab.SetValue(field, value);
        AfterEdit(typing: field);
    }

    private void AddEntry()
    {
        tab.Add();
        AfterEdit(typing: null);
        fields.Values.First().Input.Select();
    }

    private void RemoveEntry()
    {
        if (tab.Selected >= 0)
        {
            tab.Remove();
            AfterEdit(typing: null);
        }
    }

    private void AfterEdit(string? typing)
    {
        ShowRows();
        ShowFields(typing);
        Edited?.Invoke(this, EventArgs.Empty);
    }

    // The logo in its three boxes of the application, on a light background (ui-guidelines 2.1).
    private static FlowLayoutPanel BuildPreview() => new()
    {
        Name = "logoPreview",
        AccessibleName = DesktopText.Get("Settings_LogoBoxGroup"),
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Dock = DockStyle.Top,
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        Margin = Padding.Empty,
    };

    private void ShowPreview()
    {
        // Nothing to show before the logo was read.
        if (preview is null || tab is not TenantTab tenant || (tenant.Logo is null && tenant.LogoNote.Length == 0) || previewed == (tenant.Logo, tenant.LogoNote, tenant.DisplayName))
        {
            return;
        }

        previewed = (tenant.Logo, tenant.LogoNote, tenant.DisplayName);
        preview.SuspendLayout();
        while (preview.Controls.Count > 0)
        {
            preview.Controls[0].Dispose();
        }

        preview.Controls.Add(Caption("logoCaption", DesktopText.Get("Settings_LogoBoxGroup"), Theme.BodyStrong));
        if (tenant.Logo is { } logo)
        {
            AddBox("Header", logo, Spacing.HeaderLogoHeight, Spacing.HeaderLogoMaxWidth, tenant.DisplayName);
            AddBox("Toolbar", logo, Spacing.ToolbarLogoHeight, Spacing.HeaderLogoMaxWidth, tenant.DisplayName);
            AddBox("Tile", logo, Spacing.TileLogoSize, Spacing.TileLogoSize, tenant.DisplayName);
        }

        if (tenant.LogoNote.Length > 0)
        {
            preview.Controls.Add(Caption("logoNote", tenant.LogoNote, Theme.Body));
        }

        preview.ResumeLayout(performLayout: true);
    }

    private void AddBox(string place, LogoView logo, int logicalHeight, int logicalMaxWidth, string tenantName)
    {
        var caption = DesktopText.Get("Settings_LogoBox" + place);
        preview!.Controls.Add(Caption("logoCaption" + place, caption, Theme.Body));
        var box = new LogoBox(logo, DesktopText.Format("Tenant_LogoAccessible", tenantName), logicalHeight, logicalMaxWidth)
        {
            Name = "logo" + place,
            BackColor = Theme.Window,
        };
        preview.Controls.Add(box);
        if (!box.IsDecoded)
        {
            preview.Controls.Add(Caption("logoBroken" + place, DesktopText.Get("Logo_Invalid"), Theme.Body));
        }
    }

    private Label Caption(string name, string text, Font font) => new()
    {
        Name = name,
        Text = text,
        AccessibleName = text,
        AutoSize = true,
        Font = font,
        MaximumSize = new Size(LogicalToDeviceUnits(CaptionWidth + InputWidth), 0),
        Margin = new Padding(0, Spacing.Small, 0, Spacing.Half),
    };

    private void ShowRows()
    {
        if (list is null)
        {
            return;
        }

        filling = true;
        try
        {
            var rows = tab.Rows;
            list.BeginUpdate();
            while (list.Items.Count > rows.Count)
            {
                list.Items.RemoveAt(list.Items.Count - 1);
            }

            for (var index = 0; index < rows.Count; index++)
            {
                if (index == list.Items.Count)
                {
                    list.Items.Add(new ListViewItem([string.Empty, string.Empty, string.Empty]));
                }

                var item = list.Items[index];
                item.SubItems[0].Text = rows[index].Symbol;
                item.SubItems[1].Text = rows[index].Title;
                item.SubItems[2].Text = rows[index].Details;
                item.ToolTipText = rows[index].Title;
                item.Selected = index == tab.Selected;
                item.Focused = index == tab.Selected;
            }

            list.EndUpdate();
            FitColumns();
            if (tab.Selected >= 0)
            {
                list.EnsureVisible(tab.Selected);
            }

            remove!.Enabled = tab.Selected >= 0;
        }
        finally
        {
            filling = false;
        }
    }

    // Shows the values of the chosen entry. The box the user types in keeps its text: „DK, “ would otherwise become „DK“ at once.
    private void ShowFields(string? typing)
    {
        filling = true;
        grid.SuspendLayout();
        try
        {
            foreach (var field in tab.Fields)
            {
                var controls = fields[field.Name];
                if (field.Name != typing)
                {
                    ShowValue(controls.Input, field);
                }

                controls.Input.Enabled = field.Enabled;
                ShowNote(controls.Hint, field.Hint, field.Label);
                ShowNote(controls.Problem, field.Problem, field.Label);
            }
        }
        finally
        {
            grid.ResumeLayout(performLayout: true);
            filling = false;
        }
    }

    private static void ShowNote(Label note, string text, string label)
    {
        note.Text = text;
        note.AccessibleName = text.Length > 0 ? text : label;
        note.Visible = text.Length > 0;
    }

    private static void ShowValue(Control input, SettingsFieldView field)
    {
        switch (input)
        {
            case CheckBox check:
                check.Checked = field.Value == SettingsFieldView.Yes;
                break;
            case ComboBox box:
                if (!box.Items.Cast<ChoiceItem>().Select(item => item.Choice).SequenceEqual(field.Choices))
                {
                    box.Items.Clear();
                    box.Items.AddRange([.. field.Choices.Select(choice => new ChoiceItem(choice))]);
                }

                if (box.DropDownStyle == ComboBoxStyle.DropDownList)
                {
                    box.SelectedIndex = field.Choices.ToList().FindIndex(choice => choice.Value == field.Value);
                }
                else
                {
                    box.Text = field.Value;
                }

                break;
            default:
                input.Text = field.Value;
                break;
        }
    }

    private sealed record FieldControls(Control Input, Label Hint, Label Problem);

    // What a pick list holds: the box shows ToString.
    private sealed record ChoiceItem(SettingsChoice Choice)
    {
        public override string ToString() => Choice.Text;
    }

    // Scrolling the page with the wheel must not change the value of the box that happens to have the focus.
    private sealed class QuietComboBox : ComboBox
    {
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (!DroppedDown && e is HandledMouseEventArgs handled)
            {
                handled.Handled = true;
            }

            base.OnMouseWheel(e);
        }
    }
}
