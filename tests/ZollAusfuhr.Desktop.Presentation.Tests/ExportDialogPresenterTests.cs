using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Details;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.Export;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

/// <summary>The logic of the export dialog: one box per warning, errors block, the files are written once.</summary>
public sealed class ExportDialogPresenterTests
{
    private static readonly DeclarationSummary Declaration = new(string.Empty, [new SummaryLine("Empfänger", "Muster AG, Wien")]);

    private static ExportFinding Finding(int id, FindingLevel level) => new(id, level, "x", level.ToString(), "EXP0" + id, "Text");

    private static ExportReviewView ReviewOf(params ExportFinding[] findings) =>
        new() { Findings = findings, Declarations = [Declaration] };

    private static ExportDialogPresenter Create(FakeExporter exporter) =>
        new(exporter, "MUSTER", @"C:\in\a.pdf", ManualInput.None, null);

    [Fact]
    public async Task ADocumentWithoutFindingsCanBeReleasedAtOnce()
    {
        var presenter = Create(new FakeExporter(ReviewOf()));
        presenter.Phase.ShouldBe(ExportPhase.Loading);

        await presenter.LoadAsync(TestContext.Current.CancellationToken);

        presenter.Phase.ShouldBe(ExportPhase.Review);
        presenter.CanRelease.ShouldBeTrue();
        presenter.Hint.ShouldBeEmpty();
    }

    [Fact]
    public async Task EveryWarningNeedsItsOwnBoxBeforeTheExportCanBeReleased()
    {
        var presenter = Create(new FakeExporter(ReviewOf(Finding(0, FindingLevel.Warning), Finding(1, FindingLevel.Warning), Finding(2, FindingLevel.Info))));
        await presenter.LoadAsync(TestContext.Current.CancellationToken);

        presenter.Warnings.Count.ShouldBe(2);
        presenter.CanRelease.ShouldBeFalse();
        presenter.Hint.ShouldContain("Häkchen");

        presenter.SetAccepted(0, true);
        presenter.CanRelease.ShouldBeFalse();

        presenter.SetAccepted(1, true);
        presenter.CanRelease.ShouldBeTrue();

        presenter.SetAccepted(0, false);
        presenter.CanRelease.ShouldBeFalse();
    }

    [Fact]
    public async Task ANoteNeedsNoBoxAndAnUnknownBoxChangesNothing()
    {
        var presenter = Create(new FakeExporter(ReviewOf(Finding(0, FindingLevel.Info))));
        await presenter.LoadAsync(TestContext.Current.CancellationToken);

        presenter.SetAccepted(0, true);
        presenter.SetAccepted(99, true);

        presenter.IsAccepted(0).ShouldBeFalse();
        presenter.CanRelease.ShouldBeTrue();
    }

    [Fact]
    public async Task AnErrorBlocksTheExportWhateverIsTicked()
    {
        var presenter = Create(new FakeExporter(ReviewOf(Finding(0, FindingLevel.Error), Finding(1, FindingLevel.Warning))));
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.SetAccepted(1, true);

        presenter.CanRelease.ShouldBeFalse();
        presenter.Hint.ShouldContain("Fehler");
        (await presenter.ReleaseAsync(TestContext.Current.CancellationToken)).ShouldBeNull();
    }

    [Fact]
    public async Task AReviewWithoutDeclarationsOrWithAProblemCannotBeReleased()
    {
        var empty = Create(new FakeExporter(new ExportReviewView()));
        await empty.LoadAsync(TestContext.Current.CancellationToken);
        var problem = Create(new FakeExporter(new ExportReviewView { Problem = "Die Datei ist kein PDF." }));
        await problem.LoadAsync(TestContext.Current.CancellationToken);

        empty.CanRelease.ShouldBeFalse();
        problem.CanRelease.ShouldBeFalse();
    }

    [Fact]
    public async Task TheFilesAreWrittenOnceWhateverHowOftenTheButtonIsPressed()
    {
        var exporter = new FakeExporter(ReviewOf());
        var presenter = Create(exporter);
        await presenter.LoadAsync(TestContext.Current.CancellationToken);

        var first = await presenter.ReleaseAsync(TestContext.Current.CancellationToken);
        var second = await presenter.ReleaseAsync(TestContext.Current.CancellationToken);

        first.ShouldNotBeNull().Kind.ShouldBe(ExportResultKind.Created);
        second.ShouldBeNull();
        exporter.Exports.ShouldBe(1);
        presenter.Phase.ShouldBe(ExportPhase.Done);
        presenter.Result.ShouldBe(first);
    }

    [Fact]
    public async Task OnlyWarningsThatWereShownCountAsAccepted()
    {
        var withWarning = new FakeExporter(ReviewOf(Finding(0, FindingLevel.Warning)));
        var presenter = Create(withWarning);
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.SetAccepted(0, true);
        await presenter.ReleaseAsync(TestContext.Current.CancellationToken);

        var without = new FakeExporter(ReviewOf());
        var clean = Create(without);
        await clean.LoadAsync(TestContext.Current.CancellationToken);
        await clean.ReleaseAsync(TestContext.Current.CancellationToken);

        withWarning.LastWarningsAccepted.ShouldBeTrue();

        // A warning that shows up only at the export was never seen: it stops the export instead of being accepted blindly.
        without.LastWarningsAccepted.ShouldBeFalse();
    }

    [Fact]
    public async Task ChangingTheBoxesAfterTheReleaseDoesNothing()
    {
        var presenter = Create(new FakeExporter(ReviewOf(Finding(0, FindingLevel.Warning))));
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.SetAccepted(0, true);
        await presenter.ReleaseAsync(TestContext.Current.CancellationToken);

        presenter.SetAccepted(0, false);

        presenter.IsAccepted(0).ShouldBeTrue();
        presenter.CanRelease.ShouldBeFalse();
    }

    private sealed class FakeExporter(ExportReviewView review) : IDocumentExporter
    {
        public int Exports { get; private set; }

        public bool LastWarningsAccepted { get; private set; }

        public Task<ExportReviewView> ReviewAsync(string tenantId, string path, ManualInput manual, DateOnly? presentationDate, CancellationToken cancellationToken) =>
            Task.FromResult(review);

        public Task<ExportResultView> ExportAsync(
            string tenantId, string path, ManualInput manual, DateOnly? presentationDate, bool warningsAccepted, CancellationToken cancellationToken)
        {
            Exports++;
            LastWarningsAccepted = warningsAccepted;
            return Task.FromResult(new ExportResultView { Kind = ExportResultKind.Created, Title = "Export erzeugt." });
        }
    }
}
