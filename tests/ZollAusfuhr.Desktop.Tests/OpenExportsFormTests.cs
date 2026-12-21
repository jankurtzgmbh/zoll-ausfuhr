using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.OpenExports;
using ZollAusfuhr.Desktop.Presentation.Shell;
using ZollAusfuhr.Desktop.Presentation.Startup;
using ZollAusfuhr.Desktop.Presentation.Tenants;
using ZollAusfuhr.Domain.Declarations;

namespace ZollAusfuhr.Desktop.Tests;

public sealed class OpenExportsFormTests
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

    private static OpenExportRow Row(string invoice, OpenExportFile file) => new(
        invoice,
        "21.12.2026 10:05 von a.mustermann",
        $"E_EXP_DAT_{invoice}.xml",
        file,
        file.ToString(),
        new OpenExport(
            new ExportLogEntry
            {
                Timestamp = new DateTimeOffset(2026, 12, 21, 10, 5, 0, TimeSpan.Zero),
                User = "a.mustermann",
                Machine = "PC",
                ApplicationVersion = "0.3.0",
                InvoiceNumbers = [invoice],
                Destination = "CH",
                Value = 1m,
                Currency = "EUR",
                GrossMassKilograms = 1m,
                PreferenceMode = "None",
                FileName = $"E_EXP_DAT_{invoice}.xml",
                OperationId = "op-" + invoice,
                Status = ExportLogStatus.Started,
            },
            file == OpenExportFile.Waiting ? FilePresence.Present : FilePresence.Absent));

    private static OpenExportsForm Show(FakeOpenExports fake) =>
        ControlTree.ShowInvisibly(new OpenExportsForm(new OpenExportsPresenter(fake, "MUSTER")));

    [Fact]
    public void EveryControlHasAnAccessibleNameAndTheOpenExportsAreListed()
    {
        Sta.Run(() =>
        {
            using var form = Show(new FakeOpenExports(Row("R-1", OpenExportFile.Gone), Row("R-2", OpenExportFile.Waiting)));
            PumpUntil(() => ControlTree.Find<ListView>(form, "openExportsList").Items.Count == 2);

            form.Text.ShouldBe("Offene Exporte klären");
            ControlTree.All(form).Where(c => string.IsNullOrWhiteSpace(c.AccessibleName)).Select(c => c.Name).ShouldBeEmpty();
            form.CancelButton.ShouldBe(ControlTree.Find<Button>(form, "closeOpenExports"));
            ControlTree.Find<Label>(form, "openExportsSummary").Text.ShouldStartWith("2 Exporte sind offen");
            ControlTree.Find<Button>(form, "answerImported").Enabled.ShouldBeFalse();
        });
    }

    [Fact]
    public void ARowWhoseFileWaitsOnlyOffersImportedAndSaysWhy()
    {
        Sta.Run(() =>
        {
            using var form = Show(new FakeOpenExports(Row("R-1", OpenExportFile.Waiting), Row("R-2", OpenExportFile.Gone)));
            var list = ControlTree.Find<ListView>(form, "openExportsList");
            PumpUntil(() => list.Items.Count == 2);

            list.Items[0].Selected = true;

            ControlTree.Find<Button>(form, "answerImported").Enabled.ShouldBeTrue();
            ControlTree.Find<Button>(form, "answerNotImported").Enabled.ShouldBeFalse();
            ControlTree.Find<Label>(form, "openExportsHint").Text.ShouldContain("wartet auf Z-ATLAS");

            list.Items[1].Selected = true;

            ControlTree.Find<Button>(form, "answerNotImported").Enabled.ShouldBeTrue();
        });
    }

    [Fact]
    public void ASingleOpenExportIsChosenForTheUser()
    {
        Sta.Run(() =>
        {
            using var form = Show(new FakeOpenExports(Row("R-1", OpenExportFile.Gone)));
            PumpUntil(() => ControlTree.Find<ListView>(form, "openExportsList").SelectedItems.Count == 1);

            ControlTree.Find<Button>(form, "answerImported").Enabled.ShouldBeTrue();
        });
    }

    [Fact]
    public void AProblemOfTheLogIsShownInTheDialog()
    {
        Sta.Run(() =>
        {
            using var form = Show(new FakeOpenExports { Problem = "Das Exportprotokoll ist nicht lesbar." });
            var summary = ControlTree.Find<Label>(form, "openExportsSummary");
            PumpUntil(() => summary.Text.Contains("nicht lesbar", StringComparison.Ordinal));

            ControlTree.Find<Button>(form, "answerImported").Enabled.ShouldBeFalse();
            ControlTree.Find<Button>(form, "answerNotImported").Enabled.ShouldBeFalse();
        });
    }

    [Fact]
    public void TheMainWindowShowsABannerWhileExportsAreOpenAndNoneOtherwise()
    {
        Sta.Run(() =>
        {
            var open = new FakeOpenExports(Row("R-1", OpenExportFile.Gone));
            var tenant = new ActiveTenant { Id = "MUSTER", DisplayName = "Muster Möbel GmbH" };
            var options = new StartupOptions { ConfigRoot = @"C:\config", ConfigStatus = ConfigFolderStatus.Found };
            using var form = ControlTree.ShowInvisibly(
                new MainForm(MainWindowPresenter.Initial(options, "0.3.0", tenant), new DocumentList(new NoChecks(), tenant.Id), new FakePdfRenderer(), openExports: open));
            var banner = ControlTree.Find<Control>(form, "openExportsBanner");
            PumpUntil(() => banner.Visible);

            ControlTree.Find<Label>(form, "openExportsText").Text.ShouldStartWith("Ein Export ist offen");
            ControlTree.FindItem(form, "menuOpenExports").ShouldNotBeNull();
            ControlTree.All(form).Where(c => string.IsNullOrWhiteSpace(c.AccessibleName)).Select(c => c.Name).ShouldNotContain("openExportsBanner");
        });
    }

    private sealed class NoChecks : IDocumentChecker
    {
        public Task<DocumentCheck> CheckAsync(string tenantId, string path, ManualInput manual, CancellationToken cancellationToken) =>
            Task.FromResult(new DocumentCheck());
    }

    private sealed class FakeOpenExports(params OpenExportRow[] rows) : IOpenExports
    {
        public IReadOnlyList<OpenExportRow> Rows { get; set; } = rows;

        public string? Problem { get; init; }

        public Task<OpenExportsView> ListAsync(string tenantId, CancellationToken cancellationToken) =>
            Task.FromResult(new OpenExportsView { Problem = Problem, Rows = Rows });

        public Task<OpenExportClearing> ClearAsync(string tenantId, OpenExportRow row, bool imported, CancellationToken cancellationToken)
        {
            Rows = [.. Rows.Where(candidate => candidate != row)];
            return Task.FromResult(new OpenExportClearing(true, "Geklärt."));
        }
    }
}
