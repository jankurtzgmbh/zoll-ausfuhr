using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.History;
using ZollAusfuhr.Domain.Declarations;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

public sealed class HistoryPresenterTests
{
    private static ExportLogEntry Entry(string invoice, DateTimeOffset when, ExportLogStatus status = ExportLogStatus.Published, string user = "a.mustermann", string destination = "CH", string delivery = "")
        => new()
        {
            Timestamp = when,
            User = user,
            Machine = "PC-1",
            ApplicationVersion = "0.3.0",
            InvoiceNumbers = [invoice],
            DeliveryNoteReference = delivery,
            Destination = destination,
            Value = 1234.5m,
            Currency = "EUR",
            GrossMassKilograms = 12.5m,
            PreferenceMode = "None",
            FileName = $"E_EXP_DAT_{invoice}.xml",
            InvoiceFileName = $"{invoice}.pdf",
            OperationId = "op-" + invoice,
            Status = status,
        };

    private static DateTimeOffset Day(int day) => new(2026, 12, day, 10, 0, 0, TimeSpan.Zero);

    private static HistoryPresenter Presenter(FakeHistory fake, string search = "") => new(fake, "MUSTER", search);

    [Fact]
    public async Task EveryDeclarationIsListedNewestFirstWithItsStateInWords()
    {
        var fake = new FakeHistory(
            Entry("R-1", Day(1)),
            Entry("R-2", Day(2), ExportLogStatus.Started),
            Entry("R-3", Day(3), ExportLogStatus.ResolvedImported),
            Entry("R-4", Day(4), ExportLogStatus.ResolvedNotImported),
            Entry("R-5", Day(5), ExportLogStatus.RolledBack));
        var presenter = Presenter(fake);

        await presenter.LoadAsync(TestContext.Current.CancellationToken);

        presenter.Rows.Select(row => row.Invoices).ShouldBe(["R-5", "R-4", "R-3", "R-2", "R-1"]);
        presenter.Rows.Select(row => row.StateText).ShouldBe(["zurückgenommen", "nicht in Z-ATLAS", "abgeschlossen", "Export offen", "erzeugt"]);
        presenter.Overview.ShouldBe("5 Anmeldungen im Protokoll: 1 erzeugt, 1 Export offen, 1 abgeschlossen, 1 nicht in Z-ATLAS, 1 zurückgenommen");
        presenter.Matching.ShouldBeEmpty();
    }

    [Fact]
    public async Task AnEmptyLogSaysSoAndAProblemOfTheLogIsShownInstead()
    {
        var empty = Presenter(new FakeHistory());
        await empty.LoadAsync(TestContext.Current.CancellationToken);
        empty.Overview.ShouldBe("Für diesen Mandanten wurde noch nichts exportiert.");

        var broken = Presenter(new FakeHistory { Problem = "Das Exportprotokoll ist nicht lesbar." });
        await broken.LoadAsync(TestContext.Current.CancellationToken);
        broken.Problem.ShouldBe("Das Exportprotokoll ist nicht lesbar.");
        broken.Rows.ShouldBeEmpty();
        broken.Overview.ShouldBeEmpty();
    }

    [Fact]
    public async Task ADamagedLineThatWasLeftOutIsNamed()
    {
        var presenter = Presenter(new FakeHistory(Entry("R-1", Day(1))) { LogProblems = ["export-log.jsonl, Zeile 2"] });

        await presenter.LoadAsync(TestContext.Current.CancellationToken);

        presenter.Rows.ShouldHaveSingleItem();
        presenter.LogNotice.ShouldBe("Nicht gelesen und im Verlauf ausgelassen: export-log.jsonl, Zeile 2");
    }

    [Fact]
    public async Task TheSearchTakesEveryWordAndLooksInInvoiceDeliveryNoteCountryUserAndFileName()
    {
        var presenter = Presenter(new FakeHistory(
            Entry("R-1001", Day(1), delivery: "LS-77"),
            Entry("R-1002", Day(2), user: "b.beispiel", destination: "NO"),
            Entry("R-2001", Day(3), destination: "NO")));
        await presenter.LoadAsync(TestContext.Current.CancellationToken);

        presenter.SetSearch("r-100");
        presenter.Rows.Select(row => row.Invoices).ShouldBe(["R-1002", "R-1001"]);
        presenter.Matching.ShouldBe("2 von 3 Anmeldungen passen.");

        presenter.SetSearch("ls-77");
        presenter.Rows.Select(row => row.Invoices).ShouldBe(["R-1001"]);

        presenter.SetSearch("R-100 NO");
        presenter.Rows.Select(row => row.Invoices).ShouldBe(["R-1002"]);

        presenter.SetSearch("b.beispiel");
        presenter.Rows.Select(row => row.Invoices).ShouldBe(["R-1002"]);

        presenter.SetSearch("E_EXP_DAT_R-2001");
        presenter.Rows.Select(row => row.Invoices).ShouldBe(["R-2001"]);

        presenter.SetSearch("gibt-es-nicht");
        presenter.Rows.ShouldBeEmpty();
        presenter.Matching.ShouldContain("Keine Anmeldung passt");
    }

    [Fact]
    public async Task TheWindowCanBeOpenedWithASearchForOneInvoice()
    {
        var presenter = Presenter(new FakeHistory(Entry("R-1", Day(1)), Entry("R-2", Day(2))), search: " R-2 ");

        await presenter.LoadAsync(TestContext.Current.CancellationToken);

        presenter.Search.ShouldBe("R-2");
        presenter.Rows.Select(row => row.Invoices).ShouldBe(["R-2"]);
    }

    [Fact]
    public async Task TheStateFilterAndThePeriodNarrowTheListAndClearingShowsEverything()
    {
        var presenter = Presenter(new FakeHistory(
            Entry("R-1", Day(1)),
            Entry("R-2", Day(10), ExportLogStatus.Started),
            Entry("R-3", Day(15)),
            Entry("R-4", Day(20), ExportLogStatus.Started)));
        await presenter.LoadAsync(TestContext.Current.CancellationToken);

        presenter.SetState(HistoryState.Open);
        presenter.Rows.Select(row => row.Invoices).ShouldBe(["R-4", "R-2"]);

        // Both days are part of the period.
        presenter.SetPeriod(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 15));
        presenter.Rows.Select(row => row.Invoices).ShouldBe(["R-2"]);

        presenter.SetState(null);
        presenter.Rows.Select(row => row.Invoices).ShouldBe(["R-3", "R-2"]);
        presenter.IsFiltered.ShouldBeTrue();

        presenter.ClearFilters();
        presenter.Rows.Count.ShouldBe(4);
        presenter.IsFiltered.ShouldBeFalse();
    }

    [Fact]
    public async Task TheDetailsNameWhoExportedWhenWithWhichRateAndWarnings()
    {
        var entry = Entry("R-1", Day(1), delivery: "LS-1") with
        {
            Rates = [new ExportLogRate("USD", 1.085m, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31))],
            AcceptedWarnings = ["INV012", "EXT003"],
            EmbeddedFonts = ["Arial-BoldMT (installed)"],
        };
        var presenter = Presenter(new FakeHistory(entry));
        await presenter.LoadAsync(TestContext.Current.CancellationToken);

        presenter.Details.ShouldBeEmpty();
        presenter.Select(0);

        var details = presenter.Details.ToDictionary(line => line.Label, line => line.Value);
        details["Status"].ShouldBe("erzeugt");
        details["Rechnung(en)"].ShouldBe("R-1");
        details["Lieferschein"].ShouldBe("LS-1");
        details["Bestimmungsland"].ShouldBe("CH");
        details["Wert"].ShouldBe("1.234,50 EUR");
        details["Rohmasse"].ShouldBe("12,500 kg");
        details["Exportiert von"].ShouldBe("a.mustermann am 01.12.2026 10:00 auf PC-1 (Version 0.3.0)");
        details["Zollkurs"].ShouldBe("USD: 1,085 je Euro, gültig 01.12.2026 bis 31.12.2026");
        details["Bestätigte Warnungen"].ShouldBe("INV012, EXT003");
        details["Schrift der eingefügten Texte"].ShouldBe("Arial-BoldMT (installed)");
        presenter.StateHint.ShouldContain("Ob Z-ATLAS sie übernommen oder abgewiesen hat, ist nicht bekannt");
    }

    [Fact]
    public async Task AnAcceptedWarningIsShownWithItsInvoiceAndText()
    {
        var presenter = Presenter(new FakeHistory(Entry("R-1", Day(1)) with
        {
            AcceptedWarnings = ["INV012"],
            AcceptedWarningDetails = [new ExportLogWarning("INV012", ["R-1"], "Die Summe weicht ab.")],
        }));
        await presenter.LoadAsync(TestContext.Current.CancellationToken);

        presenter.Select(0);

        presenter.Details.Single(line => line.Label == "Bestätigte Warnung").Value.ShouldBe("INV012 (Rechnung R-1): Die Summe weicht ab.");
        presenter.Details.ShouldNotContain(line => line.Label == "Bestätigte Warnungen");
    }

    [Fact]
    public async Task OnlyAnOpenExportOffersClearingIt()
    {
        var presenter = Presenter(new FakeHistory(Entry("R-1", Day(1)), Entry("R-2", Day(2), ExportLogStatus.Started)));
        await presenter.LoadAsync(TestContext.Current.CancellationToken);

        presenter.Select(0);
        presenter.Selected!.Invoices.ShouldBe("R-2");
        presenter.CanClearOpen.ShouldBeTrue();
        presenter.StateHint.ShouldContain("Offene Exporte klären");

        presenter.Select(1);
        presenter.CanClearOpen.ShouldBeFalse();

        presenter.Select(-1);
        presenter.Selected.ShouldBeNull();
        presenter.StateHint.ShouldBeEmpty();
    }

    [Fact]
    public async Task TheFilesAreLookedUpForTheChosenDeclarationAndAnAnswerForAnotherOneIsDropped()
    {
        var fake = new FakeHistory(Entry("R-1", Day(1)), Entry("R-2", Day(2)));
        var presenter = Presenter(fake);
        await presenter.LoadAsync(TestContext.Current.CancellationToken);

        presenter.Select(1);
        await presenter.LookUpFilesAsync(TestContext.Current.CancellationToken);

        presenter.Files.Select(file => file.Name).ShouldBe(["E_EXP_DAT_R-1.xml", "R-1.pdf"]);
        presenter.FolderFile.ShouldNotBeNull().Label.ShouldBe("Anmeldung");
        presenter.InvoiceFile.ShouldNotBeNull().Name.ShouldBe("R-1.pdf");

        // The user chose the other row while the lookup was running: its answer is not shown for the new row.
        var gate = new TaskCompletionSource<IReadOnlyList<HistoryFileRow>>();
        fake.FilesGate = gate;
        presenter.Select(0);
        var slow = presenter.LookUpFilesAsync(TestContext.Current.CancellationToken);
        presenter.Select(1);
        gate.SetResult([new HistoryFileRow("Anmeldung", "alt.xml", @"C:\x", HistoryFilePresence.Present, "vorhanden")]);
        await slow;

        presenter.Files.ShouldBeEmpty();
    }

    [Fact]
    public async Task AFileThatIsGoneOrWhoseNameIsNotAPlainFileNameIsNotOpened()
    {
        var presenter = Presenter(new FakeHistory(Entry("R-1", Day(1)))
        {
            Files =
            [
                new HistoryFileRow("Anmeldung", "E_EXP_DAT_R-1.xml", @"C:\Import", HistoryFilePresence.Absent, "weg"),
                new HistoryFileRow("Korrigierte Rechnung", @"..\..\evil.pdf", @"C:\HR", HistoryFilePresence.Present, "vorhanden"),
            ],
        });
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.Select(0);
        await presenter.LookUpFilesAsync(TestContext.Current.CancellationToken);

        presenter.FolderFile.ShouldNotBeNull().Name.ShouldBe("E_EXP_DAT_R-1.xml");
        presenter.InvoiceFile.ShouldBeNull();
    }

    [Fact]
    public async Task ReloadingKeepsTheChosenDeclarationEvenWhenItsStateChanged()
    {
        var fake = new FakeHistory(Entry("R-1", Day(1), ExportLogStatus.Started), Entry("R-2", Day(2)));
        var presenter = Presenter(fake);
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.Select(1);
        presenter.Selected!.State.ShouldBe(HistoryState.Open);

        // Somebody cleared it: the last line of the declaration is now another one with the same export.
        fake.Rows = [Entry("R-1", Day(3), ExportLogStatus.ResolvedImported), Entry("R-2", Day(2))];
        await presenter.LoadAsync(TestContext.Current.CancellationToken);

        presenter.Selected.ShouldNotBeNull().State.ShouldBe(HistoryState.Completed);
        presenter.CanClearOpen.ShouldBeFalse();
    }

    private static HistoryFileRow Declaration(HistoryFilePresence presence) => new("Anmeldung", "E_EXP_DAT_R-1.xml", @"C:\Import", presence, "…");

    [Theory]
    [InlineData(HistoryFilePresence.Absent, true, "abgewiesen")]
    [InlineData(HistoryFilePresence.Present, false, "liegt noch im Importordner")]
    [InlineData(HistoryFilePresence.Unknown, false, "nicht möglich")]
    public async Task ACreatedDeclarationCanBeEnteredAsNotInZAtlasOnlyWhenItsFileIsGone(HistoryFilePresence presence, bool possible, string hint)
    {
        var presenter = Presenter(new FakeHistory(Entry("R-1", Day(1))) { Files = [Declaration(presence)] });
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.Select(0);
        // Until the file was looked up nothing is known about it.
        presenter.CanMarkNotImported.ShouldBeFalse();

        await presenter.LookUpFilesAsync(TestContext.Current.CancellationToken);

        presenter.OffersNotImported.ShouldBeTrue();
        presenter.CanMarkNotImported.ShouldBe(possible);
        (presenter.NotImportedConfirmation() is not null).ShouldBe(possible);
        presenter.StateHint.ShouldContain(hint);
        (await presenter.MarkNotImportedAsync(TestContext.Current.CancellationToken)).ShouldBe(possible);
        presenter.NotImported.ShouldBe(possible ? ["R-1"] : []);
    }

    [Theory]
    [InlineData(ExportLogStatus.Started)]
    [InlineData(ExportLogStatus.ResolvedImported)]
    [InlineData(ExportLogStatus.ResolvedNotImported)]
    [InlineData(ExportLogStatus.RolledBack)]
    public async Task NoOtherStateOffersNotInZAtlas(ExportLogStatus status)
    {
        var presenter = Presenter(new FakeHistory(Entry("R-1", Day(1), status)) { Files = [Declaration(HistoryFilePresence.Absent)] });
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.Select(0);
        await presenter.LookUpFilesAsync(TestContext.Current.CancellationToken);

        presenter.OffersNotImported.ShouldBeFalse();
        presenter.CanMarkNotImported.ShouldBeFalse();
    }

    [Fact]
    public async Task ALineWithoutAnIdentifierCannotBeEnteredAsNotInZAtlas()
    {
        var presenter = Presenter(new FakeHistory(Entry("R-1", Day(1)) with { OperationId = string.Empty }) { Files = [Declaration(HistoryFilePresence.Absent)] });
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.Select(0);
        await presenter.LookUpFilesAsync(TestContext.Current.CancellationToken);

        presenter.OffersNotImported.ShouldBeFalse();
    }

    [Fact]
    public async Task AFailedEntryIsSaidAndNothingCountsAsEntered()
    {
        var presenter = Presenter(new FakeHistory(Entry("R-1", Day(1))) { Files = [Declaration(HistoryFilePresence.Absent)], MarkFailure = new IOException("weg") });
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.Select(0);
        await presenter.LookUpFilesAsync(TestContext.Current.CancellationToken);

        (await presenter.MarkNotImportedAsync(TestContext.Current.CancellationToken)).ShouldBeFalse();

        presenter.IsMarking.ShouldBeFalse();
        presenter.NotImported.ShouldBeEmpty();
        presenter.Notice.ShouldContain("nicht sicher");
    }

    private sealed class FakeHistory(params ExportLogEntry[] entries) : IExportHistory
    {
        public IReadOnlyList<ExportLogEntry> Rows { get; set; } = entries;

        public string? Problem { get; init; }

        public IReadOnlyList<string> LogProblems { get; init; } = [];

        public IReadOnlyList<HistoryFileRow>? Files { get; init; }

        public TaskCompletionSource<IReadOnlyList<HistoryFileRow>>? FilesGate { get; set; }

        public Exception? MarkFailure { get; init; }

        public Task<HistoryMarking> MarkNotImportedAsync(string tenantId, HistoryRow row, CancellationToken cancellationToken) =>
            MarkFailure is null ? Task.FromResult(new HistoryMarking(true, "eingetragen")) : Task.FromException<HistoryMarking>(MarkFailure);

        public Task<HistoryView> ListAsync(string tenantId, CancellationToken cancellationToken) =>
            Task.FromResult(new HistoryView { Problem = Problem, Rows = [.. Rows.Select(ExportHistoryAdapter.Row)], Problems = LogProblems });

        public Task<IReadOnlyList<HistoryFileRow>> FilesAsync(string tenantId, HistoryRow row, CancellationToken cancellationToken)
        {
            if (FilesGate is { } gate)
            {
                FilesGate = null;
                return gate.Task;
            }

            IReadOnlyList<HistoryFileRow> files = Files ??
            [
                new HistoryFileRow("Anmeldung", row.Source.FileName, @"C:\Import", HistoryFilePresence.Present, "vorhanden"),
                new HistoryFileRow("Korrigierte Rechnung", row.Source.InvoiceFileName, @"C:\HR", HistoryFilePresence.Present, "vorhanden"),
            ];
            return Task.FromResult(files);
        }
    }
}
