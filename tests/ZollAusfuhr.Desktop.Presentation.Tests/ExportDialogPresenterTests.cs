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
        new() { Findings = findings, Declarations = [Declaration], Stamp = "stamp-" + findings.Length };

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
    public async Task TheReleaseHandsBackTheStampOfTheReviewThatWasShown()
    {
        var exporter = new FakeExporter(ReviewOf(Finding(0, FindingLevel.Warning)));
        var presenter = Create(exporter);
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.SetAccepted(0, true);

        await presenter.ReleaseAsync(TestContext.Current.CancellationToken);

        // The warnings accepted are those of this review: the core writes only what has this stamp.
        exporter.LastStamp.ShouldBe("stamp-1");
    }

    [Fact]
    public async Task AChangeSinceTheReviewWritesNothingAndShowsTheNewReviewWithEveryBoxCleared()
    {
        var first = ReviewOf(Finding(0, FindingLevel.Warning));
        var second = ReviewOf(Finding(0, FindingLevel.Warning), new ExportFinding(1, FindingLevel.Warning, "x", "Warnung", "EXP013", "Schon exportiert"));
        var exporter = new FakeExporter(first) { Next = second, ChangedOnce = true };
        var presenter = Create(exporter);
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.SetAccepted(0, true);

        var result = await presenter.ReleaseAsync(TestContext.Current.CancellationToken);

        result.ShouldNotBeNull().Kind.ShouldBe(ExportResultKind.Changed);
        presenter.Result.ShouldBeNull();
        presenter.Phase.ShouldBe(ExportPhase.Review);
        presenter.Review.ShouldBe(second);
        presenter.Notice.ShouldContain("geändert");
        presenter.IsAccepted(0).ShouldBeFalse();
        presenter.CanRelease.ShouldBeFalse();

        presenter.SetAccepted(0, true);
        presenter.SetAccepted(1, true);
        var created = await presenter.ReleaseAsync(TestContext.Current.CancellationToken);

        created.ShouldNotBeNull().Kind.ShouldBe(ExportResultKind.Created);
        exporter.LastStamp.ShouldBe("stamp-2");
        exporter.Exports.ShouldBe(2);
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
        private ExportReviewView current = review;

        public int Exports { get; private set; }

        public string? LastStamp { get; private set; }

        // The review after the first export, which finds a change, when ChangedOnce is set.
        public ExportReviewView? Next { get; init; }

        public bool ChangedOnce { get; set; }

        public Task<ExportReviewView> ReviewAsync(string tenantId, string path, ManualInput manual, DateOnly? presentationDate, CancellationToken cancellationToken) =>
            Task.FromResult(current);

        public Task<ExportResultView> ExportAsync(
            string tenantId, string path, ManualInput manual, DateOnly? presentationDate, string? reviewStamp, CancellationToken cancellationToken)
        {
            Exports++;
            LastStamp = reviewStamp;
            if (ChangedOnce)
            {
                ChangedOnce = false;
                current = Next ?? current;
                return Task.FromResult(new ExportResultView { Kind = ExportResultKind.Changed, Title = "Nichts erzeugt" });
            }

            return Task.FromResult(new ExportResultView { Kind = ExportResultKind.Created, Title = "Export erzeugt." });
        }
    }
}
