using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.OpenExports;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

public sealed class DocumentListTests
{
    private readonly FakeDocumentChecker checker = new();

    private DocumentList Create() => new(checker, "MUSTER");

    [Fact]
    public void AnEmptyListHasNoRowsAndNoSummary()
    {
        var state = Create().State;

        state.DocumentCount.ShouldBe(0);
        state.Rows.ShouldBeEmpty();
        state.Summary.ShouldBeEmpty();
        state.IsChecking.ShouldBeFalse();
    }

    [Fact]
    public void AddedFilesWaitUntilTheyAreChecked()
    {
        var list = Create();

        var result = list.Add([@"C:\in\a.pdf", @"C:\in\b.PDF"]);

        result.ShouldBe(new AddResult(2, 0, 0));
        list.State.Rows.Select(row => row.Name).ShouldBe(["a.pdf", "b.PDF"]);
        list.State.Rows.ShouldAllBe(row => row.Status == DocumentStatus.Queued);
        list.State.Rows[0].StatusText.ShouldBe("… wartet");
    }

    [Fact]
    public async Task FilesAreCheckedOneAfterTheOtherAndGetTheirStatus()
    {
        var list = Create();
        checker.Answers["b.pdf"] = FakeDocumentChecker.WithWarning("2");
        checker.Answers["c.pdf"] = FakeDocumentChecker.WithErrors("3", 2);
        list.Add([@"C:\in\a.pdf", @"C:\in\b.pdf", @"C:\in\c.pdf"]);

        await list.CheckPendingAsync(TestContext.Current.CancellationToken);

        checker.Checked.ShouldBe(["a.pdf", "b.pdf", "c.pdf"]);
        var rows = list.State.Rows;
        rows.Select(row => row.StatusText).ShouldBe(["✔ bereit", "▲ prüfen", "✖ Daten fehlen"]);
        rows.Select(row => row.Findings).ShouldBe(["keine", "1 Warnung", "2 Fehler"]);
        list.State.Summary.ShouldBe("3 Dokumente · 1 bereit · 1 prüfen · 1 Daten fehlen");
        list.IsChecking.ShouldBeFalse();
    }

    [Fact]
    public async Task AfterAChangeOfTheSettingsEverythingButTheExportedDocumentsIsCheckedAgain()
    {
        var list = Create();
        list.Add([@"C:\in\a.pdf", @"C:\in\b.pdf", @"C:\in\c.pdf"]);
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);
        list.MarkExported(list.Entries[1].Id, DocumentStatus.Exported);
        list.MarkExported(list.Entries[2].Id, DocumentStatus.ExportOpen);

        list.RecheckAll();

        list.Entries.Select(entry => entry.Status).ShouldBe([DocumentStatus.Queued, DocumentStatus.Exported, DocumentStatus.ExportOpen]);
    }

    [Fact]
    public async Task TheSummaryNamesOnlyTheStatesThatOccur()
    {
        var list = Create();
        list.Add([@"C:\in\a.pdf"]);
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);

        list.State.Summary.ShouldBe("1 Dokument · 1 bereit");
    }

    [Fact]
    public void AFileAlreadyInTheListIsNotAddedAgainWhateverTheCase()
    {
        var list = Create();
        list.Add([@"C:\in\a.pdf"]);

        var result = list.Add([@"c:\IN\A.PDF"]);

        result.ShouldBe(new AddResult(0, 1, 0));
        list.Entries.Count.ShouldBe(1);
        list.State.Notice.ShouldBe("1 Datei übersprungen: schon in der Liste.");
    }

    [Fact]
    public void FilesThatAreNotPdfAreSkippedWithANote()
    {
        var list = Create();

        var result = list.Add([@"C:\in\a.pdf", @"C:\in\b.docx", @"C:\in\folder", " "]);

        result.ShouldBe(new AddResult(1, 0, 3));
        list.State.Notice.ShouldBe("3 Dateien übersprungen: keine PDF-Datei.");
        list.Add([@"C:\in\a.pdf", @"C:\in\x.txt"]);
        list.State.Notice.ShouldBe("2 Dateien übersprungen: schon in der Liste oder keine PDF-Datei.");
    }

    [Fact]
    public void ANoteGoesAwayWithTheNextCleanAdding()
    {
        var list = Create();
        list.Add([@"C:\in\b.docx"]);

        list.Add([@"C:\in\a.pdf"]);

        list.State.Notice.ShouldBeEmpty();
    }

    [Fact]
    public async Task ADocumentWithSeveralInvoicesShowsThemIndentedBelowIt()
    {
        var list = Create();
        checker.Answers["sammel.pdf"] = new DocumentCheck
        {
            Invoices = [new InvoiceCheck("900201", 1, DocumentStatus.Ready, 0, 0), new InvoiceCheck("900202", 2, DocumentStatus.DataMissing, 1, 0)],
            Errors = 1,
        };
        list.Add([@"C:\in\sammel.pdf", @"C:\in\einzeln.pdf"]);
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);

        var rows = list.State.Rows;

        rows.Select(row => (row.IsInvoice, row.EntryIndex, row.Name)).ShouldBe(
        [
            (false, 0, "sammel.pdf"),
            (true, 0, "Rechnung 900201 (ab Seite 1)"),
            (true, 0, "Rechnung 900202 (ab Seite 2)"),
            (false, 1, "einzeln.pdf"),
        ]);
        rows[0].StatusText.ShouldBe("✖ Daten fehlen");
        rows[1].StatusText.ShouldBe("✔ bereit");
        rows[2].StatusText.ShouldBe("✖ Daten fehlen");
        list.State.DocumentCount.ShouldBe(2);
        list.State.Summary.ShouldBe("2 Dokumente · 1 bereit · 1 Daten fehlen");
    }

    [Fact]
    public async Task AFileThatCannotBeReadIsMarkedWithTheReason()
    {
        var list = Create();
        checker.Answers["kaputt.pdf"] = new DocumentCheck { ReadProblem = "Die Datei ist keine lesbare PDF." };
        list.Add([@"C:\in\kaputt.pdf"]);
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);

        var row = list.State.Rows.Single();

        row.StatusText.ShouldBe("✖ nicht lesbar");
        row.ToolTip.ShouldContain("Die Datei ist keine lesbare PDF.");
        list.State.Summary.ShouldBe("1 Dokument · 1 nicht lesbar");
    }

    [Fact]
    public async Task AnUnexpectedFailureOfOneFileDoesNotStopTheOthers()
    {
        var list = Create();
        checker.Throwing.Add("a.pdf");
        list.Add([@"C:\in\a.pdf", @"C:\in\b.pdf"]);

        await list.CheckPendingAsync(TestContext.Current.CancellationToken);

        list.State.Rows.Select(row => row.StatusText).ShouldBe(["✖ nicht lesbar", "✔ bereit"]);
        list.State.Rows[0].ToolTip.ShouldNotContain("boom");
    }

    [Fact]
    public async Task ProgressCountsTheDocumentsOfTheRunAndCancelLeavesTheRestUnchecked()
    {
        var list = Create();
        checker.Gate = new TaskCompletionSource();
        list.Add([@"C:\in\a.pdf", @"C:\in\b.pdf", @"C:\in\c.pdf"]);

        var run = list.CheckPendingAsync(TestContext.Current.CancellationToken);

        var running = list.State;
        running.IsChecking.ShouldBeTrue();
        running.ProgressText.ShouldBe("Prüfe Dokument 1 von 3 …");
        running.ProgressMax.ShouldBe(3);
        running.Rows[0].StatusText.ShouldBe("… wird geprüft");

        list.CancelChecking();
        await run;

        list.State.IsChecking.ShouldBeFalse();
        list.State.Rows.ShouldAllBe(row => row.Status == DocumentStatus.NotChecked);
        list.State.Summary.ShouldBe("3 Dokumente · 3 nicht geprüft");
    }

    [Fact]
    public async Task ADocumentThatWasNotCheckedIsCheckedWhenTheUserLoadsItAgain()
    {
        var list = Create();
        checker.Gate = new TaskCompletionSource();
        list.Add([@"C:\in\a.pdf"]);
        var run = list.CheckPendingAsync(TestContext.Current.CancellationToken);
        list.CancelChecking();
        await run;
        checker.Gate = null;

        var result = list.Add([@"C:\in\a.pdf"]);
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);

        result.Added.ShouldBe(1);
        list.State.Rows.Single().StatusText.ShouldBe("✔ bereit");
    }

    [Fact]
    public async Task FilesAddedDuringARunAreTakenByTheRunningCheck()
    {
        var list = Create();
        checker.Gate = new TaskCompletionSource();
        list.Add([@"C:\in\a.pdf"]);
        var run = list.CheckPendingAsync(TestContext.Current.CancellationToken);

        list.Add([@"C:\in\b.pdf"]);
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);
        list.State.ProgressMax.ShouldBe(2);
        checker.Gate.SetResult();
        await run;

        list.State.Rows.ShouldAllBe(row => row.Status == DocumentStatus.Ready);
    }

    [Fact]
    public async Task RemovingTheDocumentThatIsBeingCheckedDropsItAndGoesOn()
    {
        var list = Create();
        checker.Gate = new TaskCompletionSource();
        list.Add([@"C:\in\a.pdf", @"C:\in\b.pdf"]);
        var run = list.CheckPendingAsync(TestContext.Current.CancellationToken);

        list.Remove(0);
        checker.Gate.SetResult();
        await run;

        list.State.Rows.Select(row => row.Name).ShouldBe(["b.pdf"]);
        list.State.Rows.Single().Status.ShouldBe(DocumentStatus.Ready);
    }

    [Fact]
    public void RemovingTakesTheDocumentOutOfTheListAndOutOfTheCount()
    {
        var list = Create();
        list.Add([@"C:\in\a.pdf", @"C:\in\b.pdf"]);

        list.Remove(1);
        list.Remove(7);

        list.Entries.Select(entry => entry.FileName).ShouldBe(["a.pdf"]);
    }

    [Fact]
    public async Task ALineIsFoundAgainByItsKeyWhenAnEarlierDocumentGetsInvoiceLines()
    {
        var list = Create();
        checker.Answers["sammel.pdf"] = new DocumentCheck
        {
            Invoices = [new InvoiceCheck("1", 1, DocumentStatus.Ready, 0, 0), new InvoiceCheck("2", 2, DocumentStatus.Ready, 0, 0)],
        };
        list.Add([@"C:\in\sammel.pdf", @"C:\in\einzeln.pdf"]);
        var before = list.State;
        var selected = before.Rows[1].Key;

        await list.CheckPendingAsync(TestContext.Current.CancellationToken);

        var after = list.State;
        after.Rows.Count.ShouldBe(4);
        after.Find([selected]).ShouldBe([3]);
        after.Rows[3].Name.ShouldBe("einzeln.pdf");
    }

    [Fact]
    public async Task AnInvoiceLineThatIsGoneFallsBackToItsDocumentAndARemovedDocumentToNothing()
    {
        var list = Create();
        checker.Answers["sammel.pdf"] = new DocumentCheck
        {
            Invoices = [new InvoiceCheck("1", 1, DocumentStatus.Ready, 0, 0), new InvoiceCheck("2", 2, DocumentStatus.Ready, 0, 0)],
        };
        list.Add([@"C:\in\sammel.pdf"]);
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);
        var invoiceKey = list.State.Rows[2].Key;
        var documentKey = list.State.Rows[0].Key;

        // The same document as it looks after another check: one invoice only (the first document of a list always has the id 0).
        checker.Answers["sammel.pdf"] = FakeDocumentChecker.Clean("1");
        var again = Create();
        again.Add([@"C:\in\sammel.pdf"]);
        await again.CheckPendingAsync(TestContext.Current.CancellationToken);

        again.State.Find([invoiceKey]).ShouldBe([0]);
        again.RemoveEntry(documentKey.EntryId);
        again.State.Find([invoiceKey, documentKey]).ShouldBeEmpty();
    }

    [Fact]
    public void ADocumentKeepsItsIdWhateverIsAddedOrRemovedAroundIt()
    {
        var list = Create();
        list.Add([@"C:\in\a.pdf", @"C:\in\b.pdf", @"C:\in\c.pdf"]);
        var idOfC = list.Entries[2].Id;

        list.RemoveEntry(list.Entries[0].Id);
        list.Add([@"C:\in\d.pdf"]);

        list.Find(idOfC)!.FileName.ShouldBe("c.pdf");
        list.Entries.Select(entry => entry.Id).Distinct().Count().ShouldBe(3);
        list.State.Rows.Select(row => row.EntryId).ShouldBe([.. list.Entries.Select(entry => entry.Id)]);
    }

    [Fact]
    public async Task ADocumentLoadedRightAfterCancelIsCheckedAndNotGivenUp()
    {
        var list = Create();
        checker.Gate = new TaskCompletionSource();
        list.Add([@"C:\in\a.pdf", @"C:\in\b.pdf"]);
        var run = list.CheckPendingAsync(TestContext.Current.CancellationToken);

        // „Abbrechen“, and the next PDF is loaded before the check that was cancelled has returned.
        list.CancelChecking();
        list.Add([@"C:\in\c.pdf"]);
        checker.Gate = null;
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);
        await run;

        list.State.Rows.Select(row => row.Status).ShouldBe([DocumentStatus.NotChecked, DocumentStatus.NotChecked, DocumentStatus.Ready]);
        list.IsChecking.ShouldBeFalse();
    }

    [Fact]
    public async Task ClosingTheWindowGivesUpTheDocumentsThatWait()
    {
        var list = Create();
        checker.Gate = new TaskCompletionSource();
        list.Add([@"C:\in\a.pdf", @"C:\in\b.pdf"]);
        using var closing = new CancellationTokenSource();
        var run = list.CheckPendingAsync(closing.Token);

        await closing.CancelAsync();
        await run;

        list.State.Rows.ShouldAllBe(row => row.Status == DocumentStatus.NotChecked);
    }

    [Fact]
    public async Task ChangedIsRaisedForEveryChange()
    {
        var list = Create();
        var raised = 0;
        list.Changed += (_, _) => raised++;

        list.Add([@"C:\in\a.pdf"]);
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);
        list.Remove(0);

        raised.ShouldBeGreaterThanOrEqualTo(4);
    }

    [Fact]
    public void TheStatusOfADocumentIsTheWorstOfItsInvoices()
    {
        new DocumentCheck { Invoices = [Inv(DocumentStatus.Ready), Inv(DocumentStatus.Review)] }.Status.ShouldBe(DocumentStatus.Review);
        new DocumentCheck { Invoices = [Inv(DocumentStatus.Review), Inv(DocumentStatus.DataMissing)] }.Status.ShouldBe(DocumentStatus.DataMissing);
        new DocumentCheck { Invoices = [Inv(DocumentStatus.Ready)], Errors = 1 }.Status.ShouldBe(DocumentStatus.DataMissing);
        new DocumentCheck { Invoices = [Inv(DocumentStatus.Ready)], Warnings = 1 }.Status.ShouldBe(DocumentStatus.Review);
        new DocumentCheck().Status.ShouldBe(DocumentStatus.DataMissing);
        new DocumentCheck { ReadProblem = "x" }.Status.ShouldBe(DocumentStatus.Unreadable);

        static InvoiceCheck Inv(DocumentStatus status) => new("1", 1, status, 0, 0);
    }

    [Fact]
    public void RemovingNeedsAConfirmationWithNamedButtons()
    {
        var one = DocumentRemovePresenter.Confirmation(1);
        var many = DocumentRemovePresenter.Confirmation(3);

        one.Heading.ShouldBe("Dokument aus der Liste entfernen?");
        many.Heading.ShouldBe("3 Dokumente aus der Liste entfernen?");
        one.ConfirmButton.ShouldBe("Entfernen");
        one.CancelButton.ShouldBe("Abbrechen");
        one.Text.ShouldContain("bleibt unverändert");
        Should.Throw<ArgumentOutOfRangeException>(() => DocumentRemovePresenter.Confirmation(0));
    }

    [Fact]
    public async Task EntriesByHandAreGivenToTheNextCheckOfThatDocumentOnly()
    {
        var list = Create();
        list.Add([@"C:\in\a.pdf", @"C:\in\b.pdf"]);
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);
        checker.Given.ShouldAllBe(given => given.IsEmpty);
        checker.Given.Clear();
        checker.Checked.Clear();
        var given = new ManualInput { Packages = 5 };

        list.SetManual(1, given);

        list.Entries[0].Status.ShouldBe(DocumentStatus.Ready);
        list.Entries[1].Status.ShouldBe(DocumentStatus.Queued);
        list.Entries[1].Check.ShouldNotBeNull();
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);
        checker.Checked.ShouldBe(["b.pdf"]);
        checker.Given.ShouldBe([given]);
        list.Entries[1].Manual.ShouldBe(given);
        list.Entries[0].Manual.IsEmpty.ShouldBeTrue();
    }

    [Fact]
    public async Task EntriesGivenWhileTheDocumentIsBeingCheckedLeadToAnotherCheck()
    {
        var list = Create();
        list.Add([@"C:\in\a.pdf"]);
        checker.Gate = new TaskCompletionSource();
        var running = list.CheckPendingAsync(TestContext.Current.CancellationToken);
        list.Entries[0].Status.ShouldBe(DocumentStatus.Checking);
        var given = new ManualInput { Packages = 2 };

        list.SetManual(0, given);
        checker.Gate.SetResult();
        await running;

        // The same run checks it again, now with the entries.
        checker.Given.ShouldBe([ManualInput.None, given]);
        list.Entries[0].Status.ShouldBe(DocumentStatus.Ready);
    }

    [Fact]
    public async Task AnExportedDocumentSaysSoAndNewEntriesBringItBackToTheStateOfItsCheck()
    {
        var list = Create();
        list.Add([@"C:\in\a.pdf", @"C:\in\b.pdf"]);
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);
        var first = list.Entries[0];

        list.MarkExported(first.Id, DocumentStatus.Exported);

        list.State.Rows[0].StatusText.ShouldBe("✔ erzeugt");
        list.State.Summary.ShouldContain("1 erzeugt");
        list.State.Summary.ShouldContain("1 bereit");

        list.SetManual(0, new ManualInput { Packages = 3 });
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);

        list.Entries[0].Status.ShouldBe(DocumentStatus.Ready);
    }

    [Fact]
    public async Task ClearingAnOpenExportBringsItsDocumentUpToDateAndLeavesTheOthersOpen()
    {
        var list = Create();
        string[] names = ["imported", "missing", "half", "other"];
        checker.Answers["imported.pdf"] = FakeDocumentChecker.WithWarning("R-1");
        checker.Answers["missing.pdf"] = FakeDocumentChecker.WithWarning("R-2");
        checker.Answers["half.pdf"] = FakeDocumentChecker.WithWarning("R-3");
        checker.Answers["other.pdf"] = FakeDocumentChecker.WithWarning("R-4");
        list.Add([.. names.Select(name => @"C:\in\" + name + ".pdf")]);
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);
        list.Entries.ToList().ForEach(entry => list.MarkExported(entry.Id, DocumentStatus.ExportOpen));

        list.ApplyClearing(
            [new ClearedExport(["R-1"], Imported: true), new ClearedExport(["r-2"], Imported: false), new ClearedExport(["R-3"], Imported: false)],
            ["R-3"]);
        list.Entries.Select(entry => entry.Status).ShouldBe([DocumentStatus.Exported, DocumentStatus.Queued, DocumentStatus.ExportOpen, DocumentStatus.ExportOpen]);

        await list.CheckPendingAsync(TestContext.Current.CancellationToken);
        list.Entries[1].Status.ShouldBe(DocumentStatus.Review);
    }

    // Two declarations of one PDF, cleared one after the other in two visits of the window: „Nicht in Z-ATLAS“ of the first visit still counts.
    [Theory]
    [InlineData(false, true, DocumentStatus.Queued)]
    [InlineData(true, false, DocumentStatus.Queued)]
    [InlineData(true, true, DocumentStatus.Exported)]
    public async Task AnswersOfEarlierVisitsCountForADocumentWithTwoOpenExports(bool first, bool second, DocumentStatus expected)
    {
        var list = Create();
        checker.Answers["two.pdf"] = FakeDocumentChecker.WithWarning("R-1", "R-2");
        list.Add([@"C:\in\two.pdf"]);
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);
        list.MarkExported(list.Entries[0].Id, DocumentStatus.ExportOpen);

        list.ApplyClearing([new ClearedExport(["R-1"], first)], ["R-2"]);
        list.Entries[0].Status.ShouldBe(DocumentStatus.ExportOpen);

        list.ApplyClearing([new ClearedExport(["R-2"], second)], []);
        list.Entries[0].Status.ShouldBe(expected);
    }

    // The other declaration was cleared at another workplace: the answer is not known here, so the check looks in the log.
    [Fact]
    public async Task ADocumentWithAnInvoiceClearedElsewhereIsCheckedAgain()
    {
        var list = Create();
        checker.Answers["two.pdf"] = FakeDocumentChecker.WithWarning("R-1", "R-2");
        list.Add([@"C:\in\two.pdf"]);
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);
        list.MarkExported(list.Entries[0].Id, DocumentStatus.ExportOpen);

        list.ApplyClearing([new ClearedExport(["R-2"], Imported: true)], []);

        list.Entries[0].Status.ShouldBe(DocumentStatus.Queued);
    }

    [Fact]
    public async Task ADeclarationEnteredAsNotInZAtlasMakesItsCreatedDocumentExportableAgain()
    {
        var list = Create();
        checker.Answers["refused.pdf"] = FakeDocumentChecker.WithWarning("R-1");
        checker.Answers["other.pdf"] = FakeDocumentChecker.WithWarning("R-2");
        list.Add([@"C:\in\refused.pdf", @"C:\in\other.pdf"]);
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);
        list.Entries.ToList().ForEach(entry => list.MarkExported(entry.Id, DocumentStatus.Exported));

        list.ApplyNotImported(["r-1"]);
        list.Entries.Select(entry => entry.Status).ShouldBe([DocumentStatus.Queued, DocumentStatus.Exported]);

        await list.CheckPendingAsync(TestContext.Current.CancellationToken);
        list.Entries[0].Status.ShouldBe(DocumentStatus.Review);
    }

    [Fact]
    public async Task AnOpenExportIsShownAsAProblemAndOnlyExportStatesCanBeMarked()
    {
        var list = Create();
        list.Add([@"C:\in\a.pdf"]);
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);
        var entry = list.Entries[0];

        list.MarkExported(entry.Id, DocumentStatus.DataMissing);
        entry.Status.ShouldBe(DocumentStatus.Ready);

        list.MarkExported(entry.Id, DocumentStatus.ExportOpen);

        list.State.Rows[0].StatusText.ShouldBe("✖ Export offen");
        list.MarkExported(12345, DocumentStatus.Exported);
        list.State.Rows.Count.ShouldBe(1);
    }
}
