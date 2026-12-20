using System.Reflection;
using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Details;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.Shell;
using ZollAusfuhr.Desktop.Presentation.Startup;
using ZollAusfuhr.Desktop.Presentation.Tenants;

namespace ZollAusfuhr.Desktop.Tests;

public sealed class DetailsPanelTests
{
    private const string HsPath = "invoices[0].items[1].hsCode";

    private static StartupOptions Found { get; } = new() { ConfigRoot = @"C:\config", ConfigStatus = ConfigFolderStatus.Found };

    private static ActiveTenant Tenant { get; } = new() { Id = "MUSTER", DisplayName = "Muster Möbel GmbH" };

    [Fact]
    public void AnInvoiceShowsHeaderItemsAndFindingsWithSymbolAndWord()
    {
        Sta.Run(() =>
        {
            using var form = Show(new() { ["a.pdf"] = Check() });

            form.OpenFiles([@"C:\in\a.pdf"]);
            Pump();

            var panel = form.DataPanel!;
            panel.HeaderFields.Select(box => box.AccessibleName).ShouldBe(["Rechnungsnummer: R1", "Position 2: Warennummer: ✖ nicht gelesen"]);
            panel.HeaderFields.All(box => box.ReadOnly).ShouldBeTrue();
            panel.ItemGrid.Rows.Count.ShouldBe(2);
            panel.ItemGrid.Rows[1].Cells[0].Value.ShouldBe("✖ nicht gelesen");
            panel.FindingList.Items.Cast<ListViewItem>().Select(Row).ShouldBe(
                ["✖ | Fehler | Position 2: Warennummer | Warennummer fehlt.", "ℹ | Hinweis | Positionen | Vereinfachtes Verfahren."]);
            Find<Label>(form, "detailsFindingsSummary").Text.ShouldBe("2 Befunde");
            Find<GroupBox>(form, "detailsItemsGroup").Text.ShouldBe("Positionen (2)");
            Find<GroupBox>(form, "detailsHeaderGroup").Text.ShouldBe("Kopfdaten – Rechnung R1");
        });
    }

    [Fact]
    public void ADoubleClickOnAFindingSelectsTheValueAndAsksThePdfForItsPlace()
    {
        Sta.Run(() =>
        {
            using var form = Show(new() { ["a.pdf"] = Check() });
            form.OpenFiles([@"C:\in\a.pdf"]);
            Pump();
            var panel = form.DataPanel!;
            var asked = new List<string>();
            panel.RevealInPdf = (paths, activated) =>
            {
                asked.AddRange(paths);
                activated.ShouldBeTrue();
                return false;
            };

            panel.FindingList.Items[0].Selected = true;
            Activate(panel.FindingList);
            Pump();

            asked[0].ShouldBe(HsPath);
            panel.Presenter.State.SelectedField.ShouldBe(HsPath);
            panel.ItemGrid.CurrentCell!.RowIndex.ShouldBe(1);
            panel.Presenter.State.Note.ShouldContain("keine Stelle im PDF");
            Find<Label>(form, "detailsNote").Visible.ShouldBeTrue();
        });
    }

    [Fact]
    public void ClickingAValueInTheHeaderAsksThePdfWithoutBringingItToTheFront()
    {
        Sta.Run(() =>
        {
            using var form = Show(new() { ["a.pdf"] = Check() });
            form.OpenFiles([@"C:\in\a.pdf"]);
            Pump();
            var panel = form.DataPanel!;
            var asked = new List<(string, bool)>();
            panel.RevealInPdf = (paths, activated) =>
            {
                asked.Add((paths[0], activated));
                return true;
            };

            panel.HeaderFields[0].Focus();
            panel.HeaderFields[0].Select();
            Pump();

            asked.ShouldBe([("invoices[0].number", false)]);
        });
    }

    [Fact]
    public void AClickOnAMarkInThePdfSelectsTheValueInThePanel()
    {
        Sta.Run(() =>
        {
            using var form = Show(new() { ["a.pdf"] = Check() });
            form.OpenFiles([@"C:\in\a.pdf"]);
            Pump();

            form.DataPanel!.SelectFromPdf("invoices[0].number");
            Pump();

            form.DataPanel.HeaderFields[0].BackColor.ShouldBe(Theme.SelectionFill);
            form.DataPanel.HeaderFields[1].BackColor.ShouldBe(Theme.ReadOnlyField);
        });
    }

    [Fact]
    public void PdfAndDataAreAlwaysShownSideBySide()
    {
        Sta.Run(() =>
        {
            using var form = Show(new() { ["a.pdf"] = Check() });
            form.OpenFiles([@"C:\in\a.pdf"]);
            Pump();

            var split = Find<SplitContainer>(form, "invoiceSplit");
            split.Panel1Collapsed.ShouldBeFalse();
            split.Panel2Collapsed.ShouldBeFalse();
        });
    }

    [Fact]
    public void TheListCanBeFoldedAwayAndBroughtBack()
    {
        Sta.Run(() =>
        {
            using var form = Show(new() { ["a.pdf"] = Check() });
            form.OpenFiles([@"C:\in\a.pdf"]);
            Pump();
            var split = Find<SplitContainer>(form, "contentSplit");
            var toggle = (ToolStripButton)ControlTree.FindItem(form, "toggleList")!;
            toggle.Checked.ShouldBeTrue();

            toggle.PerformClick();
            Pump();

            form.ListFolded.ShouldBeTrue();
            split.Panel1Collapsed.ShouldBeTrue();
            toggle.Checked.ShouldBeFalse();
            ((ToolStripMenuItem)ControlTree.FindItem(form, "menuList")!).Checked.ShouldBeFalse();

            ControlTree.FindItem(form, "menuList")!.PerformClick();
            Pump();

            form.ListFolded.ShouldBeFalse();
            split.Panel1Collapsed.ShouldBeFalse();
            toggle.Checked.ShouldBeTrue();
        });
    }

    [Fact]
    public void ADocumentThatCannotBeReadSaysWhyInsteadOfShowingData()
    {
        Sta.Run(() =>
        {
            using var form = Show(new() { ["a.pdf"] = new DocumentCheck { ReadProblem = "Datei beschädigt." } });
            form.OpenFiles([@"C:\in\a.pdf"]);
            Pump();

            var message = Find<Label>(form, "detailsMessage");
            message.Visible.ShouldBeTrue();
            message.Text.ShouldContain("Datei beschädigt.");
            Find<Control>(form, "detailsBody").Visible.ShouldBeFalse();
        });
    }

    [Fact]
    public void EveryControlOfThePanelHasAnAccessibleName()
    {
        Sta.Run(() =>
        {
            using var form = Show(new() { ["a.pdf"] = Check() });
            form.OpenFiles([@"C:\in\a.pdf"]);
            Pump();

            ControlTree.All(form).Where(c => string.IsNullOrWhiteSpace(c.AccessibleName)).Select(c => c.Name).ShouldBeEmpty();
        });
    }

    private static string Row(ListViewItem item) => string.Join(" | ", item.SubItems.Cast<ListViewItem.ListViewSubItem>().Select(sub => sub.Text));

    private static void Activate(ListView list) =>
        typeof(ListView).GetMethod("OnItemActivate", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(list, [EventArgs.Empty]);

    private static DocumentCheck Check()
    {
        var number = new FieldView("invoices[0].number", "Rechnungsnummer", "R1", false, null, string.Empty, string.Empty);
        var hs = new FieldView(HsPath, "Position 2: Warennummer", "nicht gelesen", true, FindingLevel.Error, "✖", "✖ Fehler INV017: Warennummer fehlt.");
        var position = new FieldView("invoices[0].items[0].position", "Position 1: Positionsnummer", "1", false, null, string.Empty, string.Empty);
        var findings = new List<FindingView>
        {
            new(FindingLevel.Error, "✖", "Fehler", "INV017", "Warennummer fehlt.", FindingTarget.Field, HsPath, "Position 2: Warennummer"),
            new(FindingLevel.Info, "ℹ", "Hinweis", "INV038", "Vereinfachtes Verfahren.", FindingTarget.ItemTable, string.Empty, "Positionen"),
        };
        return new DocumentCheck
        {
            Invoices = [new InvoiceCheck("R1", 1, DocumentStatus.DataMissing, 1, 0)],
            Errors = 1,
            Details =
            [
                new InvoiceDetails(
                    0,
                    "R1",
                    [number, hs with { Path = "invoices[0].items[1].hsCode" }],
                    ["Pos."],
                    ["position"],
                    [new ItemRowView(0, [position]), new ItemRowView(1, [hs])],
                    findings),
            ],
            Pages = [new PageSize(595, 842)],
        };
    }

    private static void Pump()
    {
        for (var i = 0; i < 5; i++)
        {
            System.Windows.Forms.Application.DoEvents();
        }
    }

    private static MainForm Show(Dictionary<string, DocumentCheck> answers) => ControlTree.ShowInvisibly(
        new MainForm(MainWindowPresenter.Initial(Found, "0.3.0", Tenant), new DocumentList(new Checker(answers), Tenant.Id), new FakePdfRenderer()));

    private static T Find<T>(Control root, string name)
        where T : Control => ControlTree.Find<T>(root, name);

    private sealed class Checker(Dictionary<string, DocumentCheck> answers) : IDocumentChecker
    {
        public Task<DocumentCheck> CheckAsync(string tenantId, string path, ManualInput manual, CancellationToken cancellationToken)
        {
            var name = path[(path.LastIndexOf('\\') + 1)..];
            return Task.FromResult(answers[name]);
        }
    }
}
