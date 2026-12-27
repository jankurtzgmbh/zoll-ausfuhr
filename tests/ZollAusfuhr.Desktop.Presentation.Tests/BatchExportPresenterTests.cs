using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Details;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.Export;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

/// <summary>The batch export (plan D9): a box per document, documents without data or tick are skipped, and a follow-up failure stops the rest.</summary>
public sealed class BatchExportPresenterTests
{
    private static ExportFinding Finding(int id, FindingLevel level, string code) => new(id, level, "x", level.ToString(), code, "Text " + code);

    private static ExportReviewView Review(string name, params ExportFinding[] findings) => new()
    {
        Findings = findings,
        Declarations =
        [
            new DeclarationSummary(
                string.Empty,
                [
                    new SummaryLine("Rechnung(en)", "R-" + name),
                    new SummaryLine("Empfänger", "Muster AG, Wien"),
                    new SummaryLine("Bestimmungsland", "AT"),
                    new SummaryLine("Warenwert", "100,00 EUR"),
                    new SummaryLine("Colli", "3"),
                    new SummaryLine("Ladungsträger", "0"),
                    new SummaryLine("Rohmasse", "12,00 kg"),
                    new SummaryLine("Präferenznachweis", "Ausführererklärung (REX)"),
                ]),
        ],
        Stamp = "stamp-" + name,
    };

    private static BatchDocument Document(string name, int id, DocumentStatus status = DocumentStatus.Ready) =>
        new(id, name + ".pdf", @"C:\in\" + name + ".pdf", ManualInput.None, status);

    private static BatchExportPresenter Create(FakeBatchExporter exporter, params BatchDocument[] documents) =>
        new(exporter, "MUSTER", documents, new DateOnly(2026, 12, 22));

    private static async Task<BatchExportPresenter> LoadedAsync(FakeBatchExporter exporter, params BatchDocument[] documents)
    {
        var presenter = Create(exporter, documents);
        await presenter.LoadAsync(null, TestContext.Current.CancellationToken);
        return presenter;
    }

    [Fact]
    public async Task OnlyReadyAndReviewDocumentsAreReviewedAndTheOthersAreSkippedWithTheirReason()
    {
        var exporter = new FakeBatchExporter();
        exporter.Reviews["a"] = Review("a");
        var presenter = await LoadedAsync(
            exporter, Document("a", 1), Document("b", 2, DocumentStatus.DataMissing), Document("c", 3, DocumentStatus.Unreadable), Document("d", 4, DocumentStatus.Checking));

        exporter.Reviewed.ShouldBe(["a"]);
        presenter.Items[0].Decision.ShouldBe(BatchDecision.Export);
        presenter.Items.Skip(1).ShouldAllBe(item => item.Decision == BatchDecision.NotReady);
        presenter.Rows[1].Reason.ShouldBe("Daten fehlen");
        presenter.Rows[2].Reason.ShouldBe("nicht lesbar");
        presenter.Rows[3].Reason.ShouldBe("wird noch geprüft");
        presenter.Rows[1].Outcome.ShouldContain("übersprungen");
        presenter.ExportCount.ShouldBe(1);
    }

    [Fact]
    public async Task TheTableShowsWhatEachExportWouldContain()
    {
        var exporter = new FakeBatchExporter();
        exporter.Reviews["a"] = Review("a");
        var presenter = await LoadedAsync(exporter, Document("a", 1));

        var row = presenter.Rows.Single();
        row.Document.ShouldBe("a.pdf");
        row.Invoices.ShouldBe("R-a");
        row.Recipient.ShouldBe("Muster AG, Wien");
        row.Destination.ShouldBe("AT");
        row.Value.ShouldBe("100,00 EUR");
        row.Packages.ShouldBe("3");
        row.LoadCarriers.ShouldBe("0");
        row.GrossMass.ShouldBe("12,00 kg");
        row.Preference.ShouldBe("Ausführererklärung (REX)");
        row.Outcome.ShouldContain("wird exportiert");
    }

    // Two declarations with the same country and different values: the values stay in the order of the invoices, also where two are equal.
    [Fact]
    public async Task OfSeveralDeclarationsTheValuesStayInTheOrderOfTheInvoices()
    {
        var exporter = new FakeBatchExporter();
        exporter.Reviews["a"] = Review("a") with
        {
            Declarations = [Lines("R-1", "AT", "100,00 EUR", "3"), Lines("R-2", "AT", "200,00 EUR", "3"), Lines("R-3", "AT", "100,00 EUR", "5")],
        };
        var row = (await LoadedAsync(exporter, Document("a", 1))).Rows.Single();

        row.Invoices.ShouldBe("R-1 / R-2 / R-3");
        row.Destination.ShouldBe("AT");
        row.Value.ShouldBe("100,00 EUR / 200,00 EUR / 100,00 EUR");
        row.Packages.ShouldBe("3 / 3 / 5");
    }

    private static DeclarationSummary Lines(string invoice, string country, string value, string packages) => new(
        invoice,
        [new SummaryLine("Rechnung(en)", invoice), new SummaryLine("Bestimmungsland", country), new SummaryLine("Warenwert", value), new SummaryLine("Colli", packages)]);

    [Fact]
    public async Task ADocumentWithTheInvoiceOfAnEarlierOneSaysWithWhichDocumentItWasExported()
    {
        var exporter = new FakeBatchExporter();
        exporter.Reviews["a"] = Review("a");
        exporter.Reviews["b"] = Review("a") with { Stamp = "stamp-b" };
        exporter.Reviews["c"] = Review("c");
        var changed = new ExportResultView { Kind = ExportResultKind.Changed, Title = "Nichts erzeugt" };
        exporter.Results["b"] = changed;
        exporter.Results["c"] = changed;
        var presenter = await LoadedAsync(exporter, Document("a", 1), Document("b", 2), Document("c", 3));

        await presenter.ReleaseAsync(null, TestContext.Current.CancellationToken);

        presenter.Rows[1].Reason.ShouldContain("R-a wurde in diesem Sammelexport schon mit „a.pdf“ exportiert");
        presenter.Rows[2].Reason.ShouldContain("seit der Prüfung geändert");
    }

    [Fact]
    public async Task ADocumentWithWarningsIsNotExportedWithoutItsBoxAndOneBoxCoversAllItsWarnings()
    {
        var exporter = new FakeBatchExporter();
        exporter.Reviews["a"] = Review("a", Finding(0, FindingLevel.Warning, "INV010"), Finding(1, FindingLevel.Warning, "INV011"), Finding(2, FindingLevel.Info, "INV900"));
        var presenter = await LoadedAsync(exporter, Document("a", 1, DocumentStatus.Review));

        presenter.Items[0].Decision.ShouldBe(BatchDecision.WarningsUnseen);
        presenter.CanRelease.ShouldBeFalse();
        presenter.Hint.ShouldContain("Warnungen gesehen");

        presenter.SetWarningsSeen(1, true);

        presenter.Items[0].Decision.ShouldBe(BatchDecision.Export);
        presenter.CanRelease.ShouldBeTrue();
        presenter.Hint.ShouldBeEmpty();

        presenter.SetWarningsSeen(1, false);
        presenter.CanRelease.ShouldBeFalse();
    }

    [Theory]
    [InlineData("EXP013")]
    [InlineData("EXP025")]
    public async Task AnInvoiceExportedBeforeNeedsABoxOfItsOwn(string code)
    {
        var exporter = new FakeBatchExporter();
        exporter.Reviews["a"] = Review("a", Finding(0, FindingLevel.Warning, "INV010"), Finding(1, FindingLevel.Warning, code));
        var presenter = await LoadedAsync(exporter, Document("a", 1, DocumentStatus.Review));

        presenter.SetWarningsSeen(1, true);
        presenter.Items[0].Decision.ShouldBe(BatchDecision.DuplicateUnseen);
        presenter.Rows[0].Reason.ShouldContain("schon exportiert");

        presenter.SetDuplicateSeen(1, true);
        presenter.Items[0].Decision.ShouldBe(BatchDecision.Export);

        presenter.SetWarningsSeen(1, false);
        presenter.Items[0].Decision.ShouldBe(BatchDecision.WarningsUnseen);
    }

    [Fact]
    public async Task ABoxForADocumentWithoutSuchWarningsOrAnUnknownDocumentChangesNothing()
    {
        var exporter = new FakeBatchExporter();
        exporter.Reviews["a"] = Review("a");
        var presenter = await LoadedAsync(exporter, Document("a", 1));

        presenter.SetWarningsSeen(1, true);
        presenter.SetDuplicateSeen(1, true);
        presenter.SetWarningsSeen(99, true);

        presenter.Items[0].WarningsSeen.ShouldBeFalse();
        presenter.Items[0].DuplicateSeen.ShouldBeFalse();
    }

    [Fact]
    public async Task AnErrorAndAFailedReviewBlockOnlyTheirDocument()
    {
        var exporter = new FakeBatchExporter();
        exporter.Reviews["a"] = Review("a", Finding(0, FindingLevel.Error, "INV001"));
        exporter.Reviews["b"] = new ExportReviewView { Problem = "Nicht lesbar." };
        exporter.Reviews["c"] = Review("c");
        exporter.Fail.Add("d");
        exporter.Reviews["d"] = Review("d");
        var presenter = await LoadedAsync(exporter, Document("a", 1), Document("b", 2), Document("c", 3), Document("d", 4));

        presenter.Items.Select(item => item.Decision).ShouldBe([BatchDecision.Blocked, BatchDecision.ReviewFailed, BatchDecision.Export, BatchDecision.ReviewFailed]);
        presenter.Rows[1].Reason.ShouldBe("Nicht lesbar.");
        presenter.Rows[3].Reason.ShouldContain("nicht vorbereitet");
    }

    [Fact]
    public async Task AnOpenExportBlockingADocumentOffersToClearIt()
    {
        var exporter = new FakeBatchExporter();
        exporter.Reviews["a"] = Review("a", Finding(0, FindingLevel.Error, "EXP020"));
        var presenter = await LoadedAsync(exporter, Document("a", 1));

        presenter.Items[0].Decision.ShouldBe(BatchDecision.Blocked);
        presenter.OpenExportsToClear.ShouldBeTrue();
        presenter.Rows[0].Reason.ShouldContain("EXP020");
    }

    [Fact]
    public async Task FiveDocumentsOneWithMissingDataOneWithoutTickAndAFollowUpFailureStopsTheRest()
    {
        var exporter = new FakeBatchExporter();
        exporter.Reviews["ok1"] = Review("ok1");
        exporter.Reviews["warn"] = Review("warn", Finding(0, FindingLevel.Warning, "INV010"));
        exporter.Reviews["open"] = Review("open");
        exporter.Reviews["later"] = Review("later");
        exporter.Results["open"] = new ExportResultView { Kind = ExportResultKind.Open, Title = "Nachverarbeitung fehlgeschlagen", Files = [new ExportedFile("x.xml", @"C:\out\x.xml")], Folder = @"C:\out" };
        var presenter = await LoadedAsync(
            exporter, Document("ok1", 1), Document("missing", 2, DocumentStatus.DataMissing), Document("warn", 3, DocumentStatus.Review), Document("open", 4), Document("later", 5));

        var finished = new List<int>();
        await presenter.ReleaseAsync(item => finished.Add(item.Document.EntryId), TestContext.Current.CancellationToken);

        presenter.Phase.ShouldBe(BatchPhase.Done);
        presenter.Stopped.ShouldBeTrue();
        presenter.Items.Select(item => item.End).ShouldBe([BatchEnd.Created, BatchEnd.Skipped, BatchEnd.Skipped, BatchEnd.Open, BatchEnd.Stopped]);
        exporter.Exported.ShouldBe(["ok1", "open"]);
        presenter.Rows[1].Reason.ShouldBe("Daten fehlen");
        presenter.Rows[2].Reason.ShouldContain("Warnungen");
        presenter.Rows[3].Outcome.ShouldContain("Export offen");
        presenter.Rows[4].Outcome.ShouldContain("unberührt");
        presenter.Summary.ShouldContain("1 erzeugt");
        presenter.Summary.ShouldContain("2 übersprungen");
        presenter.Summary.ShouldContain("1 mit offenem Export");
        presenter.Summary.ShouldContain("1 unberührt");
        presenter.OpenExportsToClear.ShouldBeTrue();
        finished.ShouldBe([1, 2, 3, 4, 5]);
    }

    [Fact]
    public async Task EveryDocumentIsExportedWithTheStampOfItsOwnReview()
    {
        var exporter = new FakeBatchExporter();
        exporter.Reviews["a"] = Review("a");
        exporter.Reviews["b"] = Review("b");
        var presenter = await LoadedAsync(exporter, Document("a", 1), Document("b", 2));

        await presenter.ReleaseAsync(null, TestContext.Current.CancellationToken);

        exporter.Stamps.ShouldBe(["stamp-a", "stamp-b"]);
        exporter.Dates.ShouldAllBe(date => date == new DateOnly(2026, 12, 22));
        presenter.Items.ShouldAllBe(item => item.End == BatchEnd.Created);
        presenter.Summary.ShouldBe("2 erzeugt, 0 übersprungen.");
    }

    [Fact]
    public async Task ADocumentThatChangedSinceItsReviewIsSkippedAndTheBatchGoesOn()
    {
        var exporter = new FakeBatchExporter();
        exporter.Reviews["a"] = Review("a");
        exporter.Reviews["b"] = Review("b");
        exporter.Results["a"] = new ExportResultView { Kind = ExportResultKind.Changed, Title = "Nichts erzeugt" };
        var presenter = await LoadedAsync(exporter, Document("a", 1), Document("b", 2));

        await presenter.ReleaseAsync(null, TestContext.Current.CancellationToken);

        presenter.Items.Select(item => item.End).ShouldBe([BatchEnd.Changed, BatchEnd.Created]);
        presenter.Stopped.ShouldBeFalse();
        presenter.Rows[0].Reason.ShouldContain("geändert");
    }

    [Fact]
    public async Task ADocumentThatWasNotCreatedIsSkippedWithItsReasonAndTheBatchGoesOn()
    {
        var exporter = new FakeBatchExporter();
        exporter.Reviews["a"] = Review("a");
        exporter.Reviews["b"] = Review("b");
        exporter.Results["a"] = new ExportResultView { Kind = ExportResultKind.NotCreated, Title = "Nichts erzeugt", Details = ["Die Datei ist gesperrt."] };
        var presenter = await LoadedAsync(exporter, Document("a", 1), Document("b", 2));

        await presenter.ReleaseAsync(null, TestContext.Current.CancellationToken);

        presenter.Items.Select(item => item.End).ShouldBe([BatchEnd.NotCreated, BatchEnd.Created]);
        presenter.Rows[0].Reason.ShouldBe("Die Datei ist gesperrt.");
        presenter.Stopped.ShouldBeFalse();
    }

    [Fact]
    public async Task AnUnexpectedFailureStopsTheBatchBecauseNoOneKnowsWhatWasWritten()
    {
        var exporter = new FakeBatchExporter();
        exporter.Reviews["a"] = Review("a");
        exporter.Reviews["b"] = Review("b");
        exporter.Throw.Add("a");
        var presenter = await LoadedAsync(exporter, Document("a", 1), Document("b", 2));

        await presenter.ReleaseAsync(null, TestContext.Current.CancellationToken);

        presenter.Items.Select(item => item.End).ShouldBe([BatchEnd.Unknown, BatchEnd.Stopped]);
        presenter.Stopped.ShouldBeTrue();
        exporter.Exported.ShouldBe(["a"]);
        presenter.Rows[0].Outcome.ShouldContain("unklar");
        presenter.OpenExportsToClear.ShouldBeTrue();
    }

    [Fact]
    public async Task StoppingLeavesTheDocumentsAfterTheRunningOneUntouched()
    {
        var exporter = new FakeBatchExporter();
        exporter.Reviews["a"] = Review("a");
        exporter.Reviews["b"] = Review("b");
        exporter.Reviews["c"] = Review("c");
        var presenter = await LoadedAsync(exporter, Document("a", 1), Document("b", 2), Document("c", 3));
        exporter.AfterExport = _ => presenter.RequestStop();

        await presenter.ReleaseAsync(null, TestContext.Current.CancellationToken);

        presenter.Items.Select(item => item.End).ShouldBe([BatchEnd.Created, BatchEnd.Stopped, BatchEnd.Stopped]);
        exporter.Exported.ShouldBe(["a"]);
    }

    [Fact]
    public async Task TheBatchRunsOnlyOnceAndNothingChangesAfterTheRun()
    {
        var exporter = new FakeBatchExporter();
        exporter.Reviews["a"] = Review("a", Finding(0, FindingLevel.Warning, "INV010"));
        var presenter = await LoadedAsync(exporter, Document("a", 1, DocumentStatus.Review));
        presenter.SetWarningsSeen(1, true);

        await presenter.ReleaseAsync(null, TestContext.Current.CancellationToken);
        await presenter.ReleaseAsync(null, TestContext.Current.CancellationToken);
        presenter.SetWarningsSeen(1, false);

        exporter.Exported.ShouldBe(["a"]);
        presenter.Items[0].WarningsSeen.ShouldBeTrue();
        presenter.CanRelease.ShouldBeFalse();
    }

    [Fact]
    public async Task NothingToExportShowsTheReasonAndCannotBeReleased()
    {
        var exporter = new FakeBatchExporter();
        var presenter = await LoadedAsync(exporter, Document("a", 1, DocumentStatus.DataMissing));

        presenter.CanRelease.ShouldBeFalse();
        presenter.Hint.ShouldContain("nichts zu exportieren");
        await presenter.ReleaseAsync(null, TestContext.Current.CancellationToken);
        presenter.Phase.ShouldBe(BatchPhase.Review);
    }

    [Fact]
    public async Task TheDocumentsWithoutATickAreCountedInTheHint()
    {
        var exporter = new FakeBatchExporter();
        exporter.Reviews["a"] = Review("a");
        exporter.Reviews["b"] = Review("b", Finding(0, FindingLevel.Warning, "INV010"));
        var presenter = await LoadedAsync(exporter, Document("a", 1), Document("b", 2, DocumentStatus.Review));

        presenter.Hint.ShouldContain("1 Dokument(e) ohne Häkchen");
    }

    private sealed class FakeBatchExporter : IDocumentExporter
    {
        public Dictionary<string, ExportReviewView> Reviews { get; } = [];

        public Dictionary<string, ExportResultView> Results { get; } = [];

        public HashSet<string> Fail { get; } = [];

        public HashSet<string> Throw { get; } = [];

        public List<string> Reviewed { get; } = [];

        public List<string> Exported { get; } = [];

        public List<string?> Stamps { get; } = [];

        public List<DateOnly?> Dates { get; } = [];

        public Action<string>? AfterExport { get; set; }

        private static string Name(string path) => Path.GetFileNameWithoutExtension(path.Replace('\\', '/'));

        public Task<ExportReviewView> ReviewAsync(string tenantId, string path, ManualInput manual, DateOnly? presentationDate, CancellationToken cancellationToken)
        {
            var name = Name(path);
            Reviewed.Add(name);
            return Fail.Contains(name) ? throw new InvalidOperationException("kaputt") : Task.FromResult(Reviews[name]);
        }

        public Task<ExportResultView> ExportAsync(
            string tenantId, string path, ManualInput manual, DateOnly? presentationDate, string? reviewStamp, CancellationToken cancellationToken)
        {
            var name = Name(path);
            Exported.Add(name);
            Stamps.Add(reviewStamp);
            Dates.Add(presentationDate);
            AfterExport?.Invoke(name);
            if (Throw.Contains(name))
            {
                throw new InvalidOperationException("unerwartet");
            }

            return Task.FromResult(Results.TryGetValue(name, out var result) ? result : new ExportResultView { Kind = ExportResultKind.Created, Title = "Export erzeugt." });
        }
    }
}
