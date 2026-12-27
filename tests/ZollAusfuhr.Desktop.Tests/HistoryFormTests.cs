using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.History;
using ZollAusfuhr.Desktop.Presentation.Shell;
using ZollAusfuhr.Desktop.Presentation.Startup;
using ZollAusfuhr.Desktop.Presentation.Tenants;
using ZollAusfuhr.Domain.Declarations;

namespace ZollAusfuhr.Desktop.Tests;

public sealed class HistoryFormTests
{
    private static void PumpUntil(Func<bool> done)
    {
        for (var i = 0; i < 400 && !done(); i++)
        {
            System.Windows.Forms.Application.DoEvents();
            Thread.Sleep(5);
        }

        done().ShouldBeTrue();
    }

    private static ExportLogEntry Entry(string invoice, int day, ExportLogStatus status = ExportLogStatus.Published) => new()
    {
        Timestamp = new DateTimeOffset(2026, 12, day, 10, 5, 0, TimeSpan.Zero),
        User = "a.mustermann",
        Machine = "PC",
        ApplicationVersion = "0.3.0",
        InvoiceNumbers = [invoice],
        Destination = "CH",
        Value = 100m,
        Currency = "EUR",
        GrossMassKilograms = 1m,
        PreferenceMode = "None",
        FileName = $"E_EXP_DAT_{invoice}.xml",
        InvoiceFileName = $"{invoice}.pdf",
        OperationId = "op-" + invoice,
        Status = status,
    };

    private static HistoryForm Show(FakeHistory fake, string search = "") =>
        ControlTree.ShowInvisibly(new HistoryForm(new HistoryPresenter(fake, "MUSTER", search)));

    [Fact]
    public void EveryControlHasAnAccessibleNameAndTheDeclarationsAreListedNewestFirst()
    {
        Sta.Run(() =>
        {
            using var form = Show(new FakeHistory(Entry("R-1", 1), Entry("R-2", 2, ExportLogStatus.Started)));
            var list = ControlTree.Find<ListView>(form, "historyList");
            PumpUntil(() => list.Items.Count == 2);

            form.Text.ShouldBe("Verlauf");
            ControlTree.All(form).Where(c => string.IsNullOrWhiteSpace(c.AccessibleName)).Select(c => c.Name).ShouldBeEmpty();
            form.CancelButton.ShouldBe(ControlTree.Find<Button>(form, "closeHistory"));
            list.Items[0].SubItems[2].Text.ShouldBe("R-2");
            list.Items[0].SubItems[5].Text.ShouldBe("Export offen");
            list.Items[1].SubItems[5].Text.ShouldBe("erzeugt");
            ControlTree.Find<Label>(form, "historyOverview").Text.ShouldStartWith("2 Anmeldungen im Protokoll");
        });
    }

    [Fact]
    public void ChoosingADeclarationShowsItsDetailsAndFilesAndEnablesTheButtons()
    {
        Sta.Run(() =>
        {
            using var form = Show(new FakeHistory(Entry("R-1", 1)));
            var list = ControlTree.Find<ListView>(form, "historyList");
            PumpUntil(() => list.Items.Count == 1);
            var folder = ControlTree.Find<Button>(form, "openHistoryFolder");
            var invoice = ControlTree.Find<Button>(form, "openHistoryInvoice");

            folder.Enabled.ShouldBeFalse();
            ControlTree.Find<TextBox>(form, "historyDetails").Text.ShouldBeEmpty();

            list.Items[0].Selected = true;
            PumpUntil(() => folder.Enabled);

            invoice.Enabled.ShouldBeTrue();
            var details = ControlTree.Find<TextBox>(form, "historyDetails").Text;
            details.ShouldContain("Rechnung(en): R-1");
            details.ShouldContain("Anmeldung: E_EXP_DAT_R-1.xml");
            ControlTree.Find<Button>(form, "clearOpenFromHistory").Visible.ShouldBeFalse();
        });
    }

    [Fact]
    public void TheSearchNarrowsTheListAndTheFilterButtonShowsEverythingAgain()
    {
        Sta.Run(() =>
        {
            using var form = Show(new FakeHistory(Entry("R-1", 1), Entry("R-2", 2), Entry("R-3", 3)));
            var list = ControlTree.Find<ListView>(form, "historyList");
            PumpUntil(() => list.Items.Count == 3);

            ControlTree.Find<TextBox>(form, "historySearch").Text = "R-2";

            list.Items.Count.ShouldBe(1);
            ControlTree.Find<Label>(form, "historyMatching").Text.ShouldBe("1 von 3 Anmeldungen passen.");

            var state = ControlTree.Find<ComboBox>(form, "historyState");
            state.SelectedIndex = 2;
            list.Items.Count.ShouldBe(0);
            ControlTree.Find<Label>(form, "historyMatching").Text.ShouldContain("Keine Anmeldung passt");

            ControlTree.Find<Button>(form, "clearHistoryFilters").PerformClick();

            list.Items.Count.ShouldBe(3);
            ControlTree.Find<TextBox>(form, "historySearch").Text.ShouldBeEmpty();
            state.SelectedIndex.ShouldBe(0);
        });
    }

    // Many declarations: the list only makes the lines it shows, and the chosen declaration stays chosen when the search moves it.
    [Fact]
    public void AListOfManyDeclarationsKeepsTheChosenOneThroughTheSearch()
    {
        Sta.Run(() =>
        {
            var entries = Enumerable.Range(1, 5000).Select(number => Entry($"R-{number:0000}", 1 + (number % 28))).ToArray();
            using var form = Show(new FakeHistory(entries));
            var list = ControlTree.Find<ListView>(form, "historyList");
            PumpUntil(() => list.Items.Count == 5000);
            list.VirtualMode.ShouldBeTrue();

            var chosen = list.Items[4000];
            var invoice = chosen.SubItems[2].Text;
            chosen.Selected = true;
            var details = ControlTree.Find<TextBox>(form, "historyDetails");
            PumpUntil(() => details.Text.Contains("Rechnung(en): " + invoice, StringComparison.Ordinal));

            ControlTree.Find<TextBox>(form, "historySearch").Text = invoice;

            list.Items.Count.ShouldBe(1);
            list.SelectedIndices.Count.ShouldBe(1);
            list.Items[0].SubItems[2].Text.ShouldBe(invoice);
            details.Text.ShouldContain("Rechnung(en): " + invoice);

            ControlTree.Find<TextBox>(form, "historySearch").Text = "nichts davon";

            list.Items.Count.ShouldBe(0);
            details.Text.ShouldBeEmpty();
        });
    }

    [Fact]
    public void TheWindowOpenedFromTheExportDialogStartsWithTheSearchForTheInvoice()
    {
        Sta.Run(() =>
        {
            using var form = Show(new FakeHistory(Entry("R-1", 1), Entry("R-2", 2)), search: "R-1");
            var list = ControlTree.Find<ListView>(form, "historyList");
            PumpUntil(() => list.Items.Count == 1);

            list.Items[0].SubItems[2].Text.ShouldBe("R-1");
            ControlTree.Find<TextBox>(form, "historySearch").Text.ShouldBe("R-1");
        });
    }

    [Fact]
    public void AnOpenExportOffersClearingItAndAProblemOfTheLogIsShownInTheWindow()
    {
        Sta.Run(() =>
        {
            using var form = Show(new FakeHistory(Entry("R-1", 1, ExportLogStatus.Started)));
            var list = ControlTree.Find<ListView>(form, "historyList");
            PumpUntil(() => list.Items.Count == 1);

            list.Items[0].Selected = true;
            var clear = ControlTree.Find<Button>(form, "clearOpenFromHistory");
            PumpUntil(() => clear.Visible);

            clear.Enabled.ShouldBeTrue();
            ControlTree.Find<TextBox>(form, "historyDetails").Text.ShouldContain("Offene Exporte klären");

            using var broken = Show(new FakeHistory { Problem = "Das Exportprotokoll ist nicht lesbar." });
            var overview = ControlTree.Find<Label>(broken, "historyOverview");
            PumpUntil(() => overview.Text.Contains("nicht lesbar", StringComparison.Ordinal));
        });
    }

    [Fact]
    public void ADamagedLineThatWasLeftOutIsSaidInTheWindow()
    {
        Sta.Run(() =>
        {
            using var form = Show(new FakeHistory(Entry("R-1", 1)) { LogProblems = ["export-log.jsonl, Zeile 2"] });
            var notice = ControlTree.Find<Label>(form, "historyLogNotice");

            PumpUntil(() => notice.Text.Contains("Zeile 2", StringComparison.Ordinal));
        });
    }

    [Fact]
    public void TheMainWindowOffersTheHistoryInTheFileMenu()
    {
        Sta.Run(() =>
        {
            var tenant = new ActiveTenant { Id = "MUSTER", DisplayName = "Muster Möbel GmbH" };
            var options = new StartupOptions { ConfigRoot = @"C:\config", ConfigStatus = ConfigFolderStatus.Found };
            using var with = ControlTree.ShowInvisibly(
                new MainForm(MainWindowPresenter.Initial(options, "0.3.0", tenant), new DocumentList(new NoChecks(), tenant.Id), new FakePdfRenderer(), history: new FakeHistory()));
            using var without = ControlTree.ShowInvisibly(
                new MainForm(MainWindowPresenter.Initial(options, "0.3.0", tenant), new DocumentList(new NoChecks(), tenant.Id), new FakePdfRenderer()));

            ControlTree.FindItem(with, "menuHistory").ShouldNotBeNull().Text.ShouldBe("Verlauf …");
            ControlTree.FindItem(without, "menuHistory").ShouldBeNull();
        });
    }

    [Fact]
    public void NotInZAtlasIsShownForACreatedDeclarationAndActiveOnlyWhenItsFileIsGone()
    {
        Sta.Run(() =>
        {
            using var form = Show(new FakeHistory(Entry("R-1", 1), Entry("R-2", 2, ExportLogStatus.ResolvedImported)) { Declaration = HistoryFilePresence.Absent });
            var list = ControlTree.Find<ListView>(form, "historyList");
            PumpUntil(() => list.Items.Count == 2);
            var button = ControlTree.Find<Button>(form, "markNotImported");
            button.Visible.ShouldBeFalse();

            list.Items[1].Selected = true;
            PumpUntil(() => button.Enabled);
            button.Visible.ShouldBeTrue();
            button.Text.ShouldBe("Nicht in Z-ATLAS");
            button.Height.ShouldBe(ControlTree.Find<Button>(form, "refreshHistory").Height);
            // What to do is read without scrolling.
            ControlTree.Find<TextBox>(form, "historyDetails").Text.ShouldStartWith("Die Importdatei wurde für Z-ATLAS bereitgestellt.");

            list.Items[0].Selected = true;
            PumpUntil(() => !button.Visible);

            using var waiting = Show(new FakeHistory(Entry("R-1", 1)));
            var other = ControlTree.Find<ListView>(waiting, "historyList");
            PumpUntil(() => other.Items.Count == 1);
            other.Items[0].Selected = true;
            PumpUntil(() => ControlTree.Find<TextBox>(waiting, "historyDetails").Text.Contains("liegt noch im Importordner", StringComparison.Ordinal));
            ControlTree.Find<Button>(waiting, "markNotImported").Visible.ShouldBeTrue();
            ControlTree.Find<Button>(waiting, "markNotImported").Enabled.ShouldBeFalse();
        });
    }

    private sealed class NoChecks : IDocumentChecker
    {
        public Task<DocumentCheck> CheckAsync(string tenantId, string path, ManualInput manual, CancellationToken cancellationToken) =>
            Task.FromResult(new DocumentCheck());
    }

    private sealed class FakeHistory(params ExportLogEntry[] entries) : IExportHistory
    {
        public string? Problem { get; init; }

        public IReadOnlyList<string> LogProblems { get; init; } = [];

        public HistoryFilePresence Declaration { get; init; } = HistoryFilePresence.Present;

        public Task<HistoryMarking> MarkNotImportedAsync(string tenantId, HistoryRow row, CancellationToken cancellationToken) =>
            Task.FromResult(new HistoryMarking(true, "eingetragen"));

        public Task<HistoryView> ListAsync(string tenantId, CancellationToken cancellationToken) =>
            Task.FromResult(new HistoryView { Problem = Problem, Rows = [.. entries.Select(ExportHistoryAdapter.Row)], Problems = LogProblems });

        public Task<IReadOnlyList<HistoryFileRow>> FilesAsync(string tenantId, HistoryRow row, CancellationToken cancellationToken)
        {
            IReadOnlyList<HistoryFileRow> files =
            [
                new HistoryFileRow("Anmeldung", row.Source.FileName, @"C:\Import", Declaration, "…"),
                new HistoryFileRow("Korrigierte Rechnung", row.Source.InvoiceFileName, @"C:\HR", HistoryFilePresence.Present, "vorhanden"),
            ];
            return Task.FromResult(files);
        }
    }
}
