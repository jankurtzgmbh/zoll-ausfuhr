using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Details;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.Export;

namespace ZollAusfuhr.Desktop.Tests;

public sealed class ExportFormTests
{
    private static ExportReviewView Review(params ExportFinding[] findings) => new()
    {
        Findings = findings,
        Declarations = [new DeclarationSummary(string.Empty, [new SummaryLine("Empfänger", "Muster AG, Wien"), new SummaryLine("Rohmasse", "333,92 kg")])],
        Corrections = ["Colli ergänzt"],
    };

    private static readonly ExportFinding Warning = new(0, FindingLevel.Warning, "▲", "Warnung", "EXP013", "Die Rechnung wurde schon exportiert.");

    private static void PumpUntil(Func<bool> done)
    {
        for (var i = 0; i < 400 && !done(); i++)
        {
            System.Windows.Forms.Application.DoEvents();
            Thread.Sleep(5);
        }

        done().ShouldBeTrue();
    }

    private static ExportForm Show(IDocumentExporter exporter, Action<DateOnly?>? preview = null) => ControlTree.ShowInvisibly(
        new ExportForm("a.pdf", new ExportDialogPresenter(exporter, "MUSTER", @"C:\in\a.pdf", ManualInput.None, null), preview));

    [Fact]
    public void EveryControlHasAnAccessibleNameAndTheTitleNamesTheFile()
    {
        Sta.Run(() =>
        {
            using var form = Show(new FakeExporter(Review(Warning)));
            PumpUntil(() => ControlTree.Find<Button>(form, "releaseExport") is not null && ControlTree.All(form).Any(c => c.Name == "accept0"));

            form.Text.ShouldBe("Export freigeben – a.pdf");
            ControlTree.All(form).Where(c => string.IsNullOrWhiteSpace(c.AccessibleName)).Select(c => c.Name).ShouldBeEmpty();
            form.CancelButton.ShouldBe(ControlTree.Find<Button>(form, "cancelExport"));
        });
    }

    [Fact]
    public void AnInvoiceExportedBeforeOffersTheLinkToTheHistoryWithItsNumber()
    {
        Sta.Run(() =>
        {
            var earlier = Warning with { Subject = "R-1001" };
            using var form = Show(new FakeExporter(Review(earlier)));
            PumpUntil(() => ControlTree.All(form).Any(c => c.Name == "accept0"));
            var link = ControlTree.Find<Button>(form, "showHistory");

            link.Visible.ShouldBeTrue();
            link.Text.ShouldBe("Im Verlauf zeigen");
            form.HistoryInvoice.ShouldBeEmpty();

            link.PerformClick();

            form.HistoryInvoice.ShouldBe("R-1001");
        });
    }

    [Fact]
    public void WithoutAnEarlierExportThereIsNoLinkToTheHistory()
    {
        Sta.Run(() =>
        {
            using var form = Show(new FakeExporter(Review()));
            PumpUntil(() => ControlTree.Find<Button>(form, "releaseExport").Enabled);

            ControlTree.Find<Button>(form, "showHistory").Visible.ShouldBeFalse();
        });
    }

    [Fact]
    public void TheMainButtonWaitsForTheBoxOfEveryWarning()
    {
        Sta.Run(() =>
        {
            using var form = Show(new FakeExporter(Review(Warning)));
            PumpUntil(() => ControlTree.All(form).Any(c => c.Name == "accept0"));
            var release = ControlTree.Find<Button>(form, "releaseExport");
            var box = ControlTree.Find<CheckBox>(form, "accept0");

            release.Enabled.ShouldBeFalse();
            form.AcceptButton.ShouldBeNull();

            box.Checked = true;
            release.Enabled.ShouldBeTrue();

            box.Checked = false;
            release.Enabled.ShouldBeFalse();
        });
    }

    [Fact]
    public void AReviewWithoutFindingsCanBeReleasedAndShowsTheResultWithTheFiles()
    {
        Sta.Run(() =>
        {
            var exporter = new FakeExporter(Review());
            using var form = Show(exporter);
            var release = ControlTree.Find<Button>(form, "releaseExport");
            PumpUntil(() => release.Enabled);

            release.PerformClick();
            PumpUntil(() => form.Result is not null && !release.Visible);

            exporter.Exports.ShouldBe(1);
            form.Result!.Kind.ShouldBe(ExportResultKind.Created);
            ControlTree.Find<Button>(form, "openExportFolder").Visible.ShouldBeTrue();
            ControlTree.Find<Button>(form, "cancelExport").Text.ShouldBe("Schließen");
            ControlTree.Find<Label>(form, "exportStatus").Text.ShouldContain("Export erzeugt");
        });
    }

    [Fact]
    public void AnUnexpectedFailureOffersTheOpenExportsAndIsKnownToTheMainWindow()
    {
        Sta.Run(() =>
        {
            using var form = Show(new FailingExporter());
            var release = ControlTree.Find<Button>(form, "releaseExport");
            PumpUntil(() => release.Enabled);

            release.PerformClick();
            PumpUntil(() => form.OutcomeUnknown);

            form.Result.ShouldBeNull();
            PumpUntil(() => ControlTree.Find<Button>(form, "clearOpenExports").Visible);
        });
    }

    [Fact]
    public void ThePreviewIsMadeForThePresentationDateOfTheReview()
    {
        Sta.Run(() =>
        {
            DateOnly? shown = null;
            using var form = Show(new FakeExporter(Review() with { PresentationDate = new DateOnly(2027, 1, 13) }), date => shown = date);
            var preview = ControlTree.Find<Button>(form, "exportPreview");
            PumpUntil(() => preview.Enabled);

            preview.PerformClick();

            shown.ShouldBe(new DateOnly(2027, 1, 13));
        });
    }

    private sealed class FailingExporter : IDocumentExporter
    {
        public Task<ExportReviewView> ReviewAsync(string tenantId, string path, ManualInput manual, DateOnly? presentationDate, CancellationToken cancellationToken) =>
            Task.FromResult(Review());

        public Task<ExportResultView> ExportAsync(
            string tenantId, string path, ManualInput manual, DateOnly? presentationDate, string? reviewStamp, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("unerwartet");
    }

    [Fact]
    public void ABlockedReviewCannotBeReleased()
    {
        Sta.Run(() =>
        {
            var blocked = new ExportReviewView { Findings = [new ExportFinding(0, FindingLevel.Error, "✖", "Fehler", "INV015", "Colli fehlt.")] };
            using var form = Show(new FakeExporter(blocked));
            PumpUntil(() => ControlTree.All(form).Any(c => c.Name == "exportFindings"));

            ControlTree.Find<Button>(form, "releaseExport").Enabled.ShouldBeFalse();
            ControlTree.Find<Button>(form, "exportPreview").Enabled.ShouldBeFalse();
        });
    }

    [Fact]
    public void AProblemOfTheReviewIsShownInTheDialog()
    {
        Sta.Run(() =>
        {
            using var form = Show(new FakeExporter(new ExportReviewView { Problem = "Der Mandant wird gerade benutzt." }));
            var status = ControlTree.Find<Label>(form, "exportStatus");
            PumpUntil(() => status.Text.Contains("Mandant", StringComparison.Ordinal));

            ControlTree.Find<Button>(form, "releaseExport").Enabled.ShouldBeFalse();
        });
    }

    private sealed class FakeExporter(ExportReviewView review) : IDocumentExporter
    {
        public int Exports { get; private set; }

        public Task<ExportReviewView> ReviewAsync(string tenantId, string path, ManualInput manual, DateOnly? presentationDate, CancellationToken cancellationToken) =>
            Task.FromResult(review);

        public Task<ExportResultView> ExportAsync(
            string tenantId, string path, ManualInput manual, DateOnly? presentationDate, string? reviewStamp, CancellationToken cancellationToken)
        {
            Exports++;
            return Task.FromResult(new ExportResultView
            {
                Kind = ExportResultKind.Created,
                Title = "Export erzeugt.",
                Files = [new ExportedFile("a_HR.pdf", @"C:\out\a_HR.pdf")],
                Folder = @"C:\out",
            });
        }
    }
}
