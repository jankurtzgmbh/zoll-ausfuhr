using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Details;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.Export;

namespace ZollAusfuhr.Desktop.Tests;

public sealed class BatchExportFormTests
{
    private static readonly ExportFinding Warning = new(0, FindingLevel.Warning, "▲", "Warnung", "INV301", "Die Ursprungsangabe weicht ab.");

    private static ExportReviewView Review(string name, params ExportFinding[] findings) => new()
    {
        Findings = findings,
        Declarations = [new DeclarationSummary(string.Empty, [new SummaryLine("Rechnung(en)", name), new SummaryLine("Empfänger", "Muster AG, Wien"), new SummaryLine("Rohmasse", "333,92 kg")])],
        Stamp = "stamp-" + name,
    };

    private static void PumpUntil(Func<bool> done)
    {
        for (var i = 0; i < 400 && !done(); i++)
        {
            System.Windows.Forms.Application.DoEvents();
            Thread.Sleep(5);
        }

        done().ShouldBeTrue();
    }

    private static BatchExportForm Show(FakeExporter exporter, out BatchExportPresenter presenter)
    {
        presenter = new BatchExportPresenter(
            exporter,
            "MUSTER",
            [
                new BatchDocument(1, "a.pdf", @"C:\in\a.pdf", ManualInput.None, DocumentStatus.Ready),
                new BatchDocument(2, "b.pdf", @"C:\in\b.pdf", ManualInput.None, DocumentStatus.Review),
                new BatchDocument(3, "c.pdf", @"C:\in\c.pdf", ManualInput.None, DocumentStatus.DataMissing),
            ],
            new DateOnly(2027, 1, 13));
        return ControlTree.ShowInvisibly(new BatchExportForm(presenter, "13.01.2027 (Vorschlag)"));
    }

    [Fact]
    public void EveryControlHasAnAccessibleNameAndTheTableHasOneLinePerDocument()
    {
        Sta.Run(() =>
        {
            var exporter = new FakeExporter();
            using var form = Show(exporter, out _);
            var list = ControlTree.Find<ListView>(form, "batchList");
            PumpUntil(() => list.Items.Count == 3 && ControlTree.All(form).Any(c => c.Name == "seen2"));

            form.Text.ShouldBe("Alle bereiten exportieren");
            ControlTree.All(form).Where(c => string.IsNullOrWhiteSpace(c.AccessibleName)).Select(c => c.Name).ShouldBeEmpty();
            list.Items.Cast<ListViewItem>().Select(item => item.Text).ShouldBe(["a.pdf", "b.pdf", "c.pdf"]);
            list.Items[1].SubItems[9].Text.ShouldContain("übersprungen");
            list.Items[2].SubItems[10].Text.ShouldBe("Daten fehlen");
            form.CancelButton.ShouldBe(ControlTree.Find<Button>(form, "cancelBatch"));
        });
    }

    [Fact]
    public void ADocumentWithWarningsIsSkippedUntilItsBoxIsTickedAndTheButtonCountsTheDocuments()
    {
        Sta.Run(() =>
        {
            using var form = Show(new FakeExporter(), out _);
            PumpUntil(() => ControlTree.All(form).Any(c => c.Name == "seen2"));
            var release = ControlTree.Find<Button>(form, "releaseBatch");
            var box = ControlTree.Find<CheckBox>(form, "seen2");
            var list = ControlTree.Find<ListView>(form, "batchList");

            release.Enabled.ShouldBeTrue();
            release.Text.ShouldBe("1 Dokument(e) exportieren");
            form.AcceptButton.ShouldBeNull();

            box.Checked = true;

            release.Text.ShouldBe("2 Dokument(e) exportieren");
            list.Items[1].SubItems[9].Text.ShouldContain("wird exportiert");

            box.Checked = false;

            release.Text.ShouldBe("1 Dokument(e) exportieren");
        });
    }

    [Fact]
    public void ReleasingExportsTheDocumentsAndShowsEveryResultWithTheFiles()
    {
        Sta.Run(() =>
        {
            var exporter = new FakeExporter();
            using var form = Show(exporter, out var presenter);
            PumpUntil(() => ControlTree.All(form).Any(c => c.Name == "seen2"));
            ControlTree.Find<CheckBox>(form, "seen2").Checked = true;
            var release = ControlTree.Find<Button>(form, "releaseBatch");

            release.PerformClick();
            PumpUntil(() => presenter.Phase == BatchPhase.Done && !release.Visible);

            exporter.Exported.ShouldBe(["a", "b"]);
            ControlTree.Find<Button>(form, "cancelBatch").Text.ShouldBe("Schließen");
            ControlTree.Find<Button>(form, "openBatchFolder").Visible.ShouldBeTrue();
            ControlTree.Find<Label>(form, "batchStatus").Text.ShouldContain("2 erzeugt, 1 übersprungen");
            ControlTree.Find<ListView>(form, "batchList").Items[0].SubItems[9].Text.ShouldContain("erzeugt");
        });
    }

    [Fact]
    public void AnOpenExportStopsTheBatchAndOffersToClearIt()
    {
        Sta.Run(() =>
        {
            var exporter = new FakeExporter { OpenFor = "a" };
            using var form = Show(exporter, out var presenter);
            PumpUntil(() => ControlTree.All(form).Any(c => c.Name == "seen2"));
            ControlTree.Find<CheckBox>(form, "seen2").Checked = true;

            ControlTree.Find<Button>(form, "releaseBatch").PerformClick();
            PumpUntil(() => presenter.Phase == BatchPhase.Done);

            exporter.Exported.ShouldBe(["a"]);
            presenter.Items[1].End.ShouldBe(BatchEnd.Stopped);
            ControlTree.Find<Button>(form, "clearOpenExportsFromBatch").Visible.ShouldBeTrue();
            ControlTree.Find<ListView>(form, "batchList").Items[1].SubItems[9].Text.ShouldContain("unberührt");
        });
    }

    private sealed class FakeExporter : IDocumentExporter
    {
        public List<string> Exported { get; } = [];

        public string? OpenFor { get; init; }

        public Task<ExportReviewView> ReviewAsync(string tenantId, string path, ManualInput manual, DateOnly? presentationDate, CancellationToken cancellationToken) =>
            Task.FromResult(Path.GetFileNameWithoutExtension(path) == "b" ? Review("b", Warning) : Review(Path.GetFileNameWithoutExtension(path)));

        public Task<ExportResultView> ExportAsync(
            string tenantId, string path, ManualInput manual, DateOnly? presentationDate, string? reviewStamp, CancellationToken cancellationToken)
        {
            var name = Path.GetFileNameWithoutExtension(path);
            Exported.Add(name);
            return Task.FromResult(new ExportResultView
            {
                Kind = name == OpenFor ? ExportResultKind.Open : ExportResultKind.Created,
                Title = "Export erzeugt.",
                Files = [new ExportedFile(name + ".xml", @"C:\out\" + name + ".xml")],
                Folder = @"C:\out",
            });
        }
    }
}
