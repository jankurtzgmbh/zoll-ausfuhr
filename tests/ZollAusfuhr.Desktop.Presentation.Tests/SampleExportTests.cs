using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Presentation;
using ZollAusfuhr.Composition;
using ZollAusfuhr.Desktop.Presentation.Details;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.Export;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Declarations;
using ZollAusfuhr.Domain.Items;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

/// <summary>The export dialog's code on the synthetic sample invoices: it writes what <c>declaration export</c> writes, and the review writes nothing.</summary>
public sealed class SampleExportTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "zollausfuhr-tests", Guid.NewGuid().ToString("N"));
    private readonly ServiceProvider services;

    public SampleExportTests()
    {
        var config = Path.Combine(root, "config");
        var source = Path.Combine(AppContext.BaseDirectory, "samples", "config");
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(config, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }

        var tenantFile = Path.Combine(config, "tenants", "MUSTER", "tenant.json");
        var json = File.ReadAllText(tenantFile)
            .Replace("%DOCUMENTS%\\\\Zoll\\\\%TENANT%\\\\XML", OutputFolder.Replace("\\", "\\\\", StringComparison.Ordinal), StringComparison.Ordinal)
            .Replace("%DOCUMENTS%\\\\Zoll\\\\%TENANT%\\\\HR", InvoiceFolder.Replace("\\", "\\\\", StringComparison.Ordinal), StringComparison.Ordinal);
        File.WriteAllText(tenantFile, json);
        services = new ServiceCollection().AddZollAusfuhr(config).BuildServiceProvider();
        Directory.CreateDirectory(OutputFolder);
    }

    private string OutputFolder => Path.Combine(root, "xml");

    private string InvoiceFolder => Path.Combine(root, "invoices");

    public void Dispose()
    {
        services.Dispose();
        Directory.Delete(root, recursive: true);
    }

    private static string Pdf(string sample) => Path.Combine(AppContext.BaseDirectory, "samples", "invoices", sample + ".pdf");

    private DocumentExporter Exporter() => new(services.GetRequiredService<DeclarationExportService>(), services.GetRequiredService<MessageCatalog>());

    [Theory]
    [InlineData("standard-single-invoice")]
    [InlineData("many-items")]
    public async Task TheSummaryNamesTheProofOfPreferenceOfEveryDeclaration(string sample)
    {
        var review = await Exporter().ReviewAsync("MUSTER", Pdf(sample), ManualInput.None, null, TestContext.Current.CancellationToken);

        review.Problem.ShouldBeNull();
        review.Declarations.ShouldNotBeEmpty();
        string[] words = ["keine Präferenz", "Ausführererklärung (Bewilligung)", "Ausführererklärung (REX)", "Ausführererklärung (ohne Nummer, bis zur Wertgrenze)", "Warenverkehrsbescheinigung EUR.1"];
        foreach (var declaration in review.Declarations)
        {
            declaration.Lines.Single(line => line.Label == "Präferenznachweis").Value.ShouldBeOneOf(words);
        }
    }

    [Fact]
    public async Task TheReviewShowsTheSummaryAndWritesNothing()
    {
        var review = await Exporter().ReviewAsync("MUSTER", Pdf("standard-single-invoice"), ManualInput.None, null, TestContext.Current.CancellationToken);

        review.Problem.ShouldBeNull();
        review.IsBlocked.ShouldBeFalse();
        var summary = review.Declarations.ShouldHaveSingleItem();
        summary.Title.ShouldBeEmpty();
        summary.Lines.Select(line => line.Label).ShouldBe(
            ["Rechnung(en)", "Empfänger", "Bestimmungsland", "Ausgangszollstelle", "Warenort", "Warenwert", "Rohmasse", "Colli", "Ladungsträger", "Präferenznachweis", "Gestellung"]);
        summary.Lines.ShouldAllBe(line => line.Value.Length > 0);
        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();
        Directory.Exists(InvoiceFolder).ShouldBeFalse();
        Directory.Exists(Path.Combine(root, "config", "tenants", "MUSTER", "data")).ShouldBeFalse();
    }

    [Fact]
    public async Task TheDeclarationFileIsTheOneTheCommandLineWouldWrite()
    {
        var manual = ManualInput.None;
        var expected = await services.GetRequiredService<DeclarationExportService>().PrepareAsync(
            TenantId.TryCreate("MUSTER").Value, Pdf("standard-single-invoice"), manual.ToExportInput() with { AcceptWarnings = true }, TestContext.Current.CancellationToken);
        expected.IsSuccess.ShouldBeTrue();
        var file = expected.Value.Files.ShouldHaveSingleItem();

        var result = await Exporter().ExportAsync("MUSTER", Pdf("standard-single-invoice"), manual, null, reviewStamp: null, TestContext.Current.CancellationToken);

        result.Kind.ShouldBe(ExportResultKind.Created, string.Join(" ", result.Details));
        var written = result.Files.Single(candidate => candidate.Name.EndsWith(".xml", StringComparison.Ordinal) && candidate.Path.StartsWith(OutputFolder, StringComparison.Ordinal));
        (await File.ReadAllBytesAsync(written.Path, TestContext.Current.CancellationToken)).ShouldBe(file.Content);
        result.Folder.ShouldBe(OutputFolder);
        result.Files.Any(candidate => candidate.Name.EndsWith(".pdf", StringComparison.Ordinal)).ShouldBeTrue();
    }

    [Fact]
    public async Task AWarningThatIsNotAcceptedWritesNothingAndAcceptingItWritesTheFiles()
    {
        var manual = new ManualInput { Packages = 3, LoadCarriers = 1 };
        var review = await Exporter().ReviewAsync("MUSTER", Pdf("non-eu-origin"), manual, null, TestContext.Current.CancellationToken);
        review.IsBlocked.ShouldBeFalse();
        review.Findings.ShouldContain(finding => finding.Level == FindingLevel.Warning);

        var refused = await Exporter().ExportAsync("MUSTER", Pdf("non-eu-origin"), manual, null, reviewStamp: null, TestContext.Current.CancellationToken);
        refused.Kind.ShouldBe(ExportResultKind.NotCreated);
        refused.Files.ShouldBeEmpty();
        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();

        var accepted = await Exporter().ExportAsync("MUSTER", Pdf("non-eu-origin"), manual, null, review.Stamp, TestContext.Current.CancellationToken);
        accepted.Kind.ShouldBe(ExportResultKind.Created);
        accepted.Files.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task OfTwoOpenDialogsTheSecondReleaseFindsTheFirstExportAndWritesNothingUntilItsWarningIsTicked()
    {
        var a = Dialog();
        var b = Dialog();
        await a.LoadAsync(TestContext.Current.CancellationToken);
        await b.LoadAsync(TestContext.Current.CancellationToken);
        a.CanRelease.ShouldBeTrue();

        (await b.ReleaseAsync(TestContext.Current.CancellationToken)).ShouldNotBeNull().Kind.ShouldBe(ExportResultKind.Created);
        var changed = await a.ReleaseAsync(TestContext.Current.CancellationToken);

        // The export of the other dialog is a warning that A never saw: nothing is written, A sees the new review.
        changed.ShouldNotBeNull().Kind.ShouldBe(ExportResultKind.Changed);
        DeclarationFiles().Count.ShouldBe(1);
        a.Phase.ShouldBe(ExportPhase.Review);
        a.Notice.ShouldNotBeEmpty();
        var twice = a.Warnings.ShouldHaveSingleItem();
        twice.Code.ShouldBe("EXP013");
        a.CanRelease.ShouldBeFalse();

        // The customs software has picked up the file of the first export (both exports may fall into the same second, which is part of the name).
        File.Delete(DeclarationFiles().Single());
        a.SetAccepted(twice.Id, true);
        var created = (await a.ReleaseAsync(TestContext.Current.CancellationToken)).ShouldNotBeNull();
        created.Kind.ShouldBe(ExportResultKind.Created, string.Join(" ", created.Details));
        DeclarationFiles().ShouldHaveSingleItem();
    }

    // The files and the log are complete; only the item memory could not be saved: that is a note, not an open export.
    [Fact]
    public async Task ALearningFailureIsANoteOnACompleteExport()
    {
        await using var failing = new ServiceCollection()
            .AddZollAusfuhr(Path.Combine(root, "config"))
            .AddSingleton<IItemMemoryRepository>(new UnwritableMemory(services.GetRequiredService<IItemMemoryRepository>()))
            .BuildServiceProvider();
        var exporter = new DocumentExporter(failing.GetRequiredService<DeclarationExportService>(), failing.GetRequiredService<MessageCatalog>());

        var result = await exporter.ExportAsync("MUSTER", Pdf("standard-single-invoice"), ManualInput.None, null, null, TestContext.Current.CancellationToken);

        result.Kind.ShouldBe(ExportResultKind.Created);
        result.Title.ShouldBe("Export erzeugt.");
        result.Details.ShouldHaveSingleItem().ShouldContain("„Artikelgedächtnis“ konnte nicht gespeichert werden");
        var open = await failing.GetRequiredService<OpenExportService>().ListAsync(TenantId.TryCreate("MUSTER").Value, TestContext.Current.CancellationToken);
        open.IsSuccess.ShouldBeTrue();
        File.ReadAllLines(Path.Combine(root, "config", "tenants", "MUSTER", "data", "export-log.jsonl"))[^1].ShouldContain("\"status\":\"published\"");
    }

    // The same with a failure nobody expected: files and log are complete, so the export must not look open.
    [Fact]
    public async Task AnUnexpectedFailureWhileLearningIsANoteToo()
    {
        await using var failing = new ServiceCollection()
            .AddZollAusfuhr(Path.Combine(root, "config"))
            .AddSingleton<IItemMemoryRepository>(new UnwritableMemory(services.GetRequiredService<IItemMemoryRepository>(), throws: true))
            .BuildServiceProvider();
        var exporter = new DocumentExporter(failing.GetRequiredService<DeclarationExportService>(), failing.GetRequiredService<MessageCatalog>());

        var result = await exporter.ExportAsync("MUSTER", Pdf("standard-single-invoice"), ManualInput.None, null, null, TestContext.Current.CancellationToken);

        result.Kind.ShouldBe(ExportResultKind.Created);
        result.Details.ShouldHaveSingleItem().ShouldContain("„Artikelgedächtnis“ konnte nicht gespeichert werden");
    }

    // Nothing was published, but the log still says "begun": the user learns that the next export will be stopped, and why.
    [Fact]
    public async Task ACleanRemovalThatCannotBeEnteredInTheLogIsShownAsOpen()
    {
        await using var failing = new ServiceCollection()
            .AddZollAusfuhr(Path.Combine(root, "config"))
            .AddSingleton<IExportLog>(new UnfinishableLog(services.GetRequiredService<IExportLog>(), ExportLogStatus.RolledBack))
            .BuildServiceProvider();
        Directory.CreateDirectory(InvoiceFolder);
        await File.WriteAllTextAsync(Path.Combine(InvoiceFolder, "900101-11012027_HR.xml"), "taken", TestContext.Current.CancellationToken);
        var exporter = new DocumentExporter(failing.GetRequiredService<DeclarationExportService>(), failing.GetRequiredService<MessageCatalog>());

        var result = await exporter.ExportAsync("MUSTER", Pdf("standard-single-invoice"), ManualInput.None, null, null, TestContext.Current.CancellationToken);

        result.Kind.ShouldBe(ExportResultKind.Open);
        var text = result.Details.ShouldHaveSingleItem();
        text.ShouldContain("Es wurde nichts bereitgestellt");
        text.ShouldContain("Offene Exporte klären");
        DeclarationFiles().ShouldBeEmpty();
    }

    // Both write the same files here, because the invoice prints no statement; the dialog showed the other preference.
    [Fact]
    public async Task AnotherPreferenceThanInTheReviewWritesNothing()
    {
        var tenantFile = Path.Combine(root, "config", "tenants", "MUSTER", "tenant.json");
        var original = File.ReadAllText(tenantFile);
        void Prefer(string mode) => File.WriteAllText(tenantFile, System.Text.RegularExpressions.Regex.Replace(original, "\"defaultMode\": \"\\w+\"", $"\"defaultMode\": \"{mode}\""));
        var manual = new ManualInput { Packages = 3, LoadCarriers = 1, ExitCustomsOffice = "DE004055" };
        Prefer("None");
        var review = await Exporter().ReviewAsync("MUSTER", Pdf("unknown-destination"), manual, null, TestContext.Current.CancellationToken);
        review.Stamp.ShouldNotBeEmpty();

        Prefer("MovementCertificate");
        var result = await Exporter().ExportAsync("MUSTER", Pdf("unknown-destination"), manual, null, review.Stamp, TestContext.Current.CancellationToken);

        result.Kind.ShouldBe(ExportResultKind.Changed);
        DeclarationFiles().ShouldBeEmpty();
    }

    // The files are there but the line "published" could not be written: the export stays open and must not be repeated.
    [Fact]
    public async Task ALogThatCannotBeFinishedLeavesTheExportOpen()
    {
        await using var failing = new ServiceCollection()
            .AddZollAusfuhr(Path.Combine(root, "config"))
            .AddSingleton<IExportLog>(new UnfinishableLog(services.GetRequiredService<IExportLog>()))
            .BuildServiceProvider();
        var exporter = new DocumentExporter(failing.GetRequiredService<DeclarationExportService>(), failing.GetRequiredService<MessageCatalog>());

        var result = await exporter.ExportAsync("MUSTER", Pdf("standard-single-invoice"), ManualInput.None, null, null, TestContext.Current.CancellationToken);

        result.Kind.ShouldBe(ExportResultKind.Open);
        result.Files.ShouldNotBeEmpty();
        result.Details[^1].ShouldContain("nicht wiederholen");
    }

    // Only a failure after the entry as begun leaves open whether files exist; before it nothing can have been written.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnUnexpectedFailureIsOnlyUnknownOnceTheExportHasBegun(bool begun)
    {
        await using var failing = new ServiceCollection()
            .AddZollAusfuhr(Path.Combine(root, "config"))
            .AddSingleton<IExportLog>(new ThrowingLog(services.GetRequiredService<IExportLog>(), begun))
            .BuildServiceProvider();
        var exporter = new DocumentExporter(failing.GetRequiredService<DeclarationExportService>(), failing.GetRequiredService<MessageCatalog>());
        var export = exporter.ExportAsync("MUSTER", Pdf("standard-single-invoice"), ManualInput.None, null, null, TestContext.Current.CancellationToken);

        if (begun)
        {
            (await Should.ThrowAsync<InvalidOperationException>(export)).Message.ShouldBe("unerwartet");
            return;
        }

        var result = await export;
        result.Kind.ShouldBe(ExportResultKind.NotCreated);
        result.Details.ShouldHaveSingleItem().ShouldContain("Es wurde nichts erzeugt");
        DeclarationFiles().ShouldBeEmpty();
    }

    private sealed class ThrowingLog(IExportLog inner, bool atTheEntry) : IExportLog
    {
        public Task<Result<ExportLogRead>> ReadAsync(TenantId tenant, CancellationToken cancellationToken) =>
            atTheEntry ? inner.ReadAsync(tenant, cancellationToken) : throw new InvalidOperationException("unerwartet");

        public Task<Result> AppendAsync(TenantId tenant, ExportLogEntry entry, CancellationToken cancellationToken) => throw new InvalidOperationException("unerwartet");

        public Task<Result<IAsyncDisposable>> ReserveAsync(TenantId tenant, CancellationToken cancellationToken) => inner.ReserveAsync(tenant, cancellationToken);
    }

    private sealed class UnfinishableLog(IExportLog inner, ExportLogStatus refused = ExportLogStatus.Published) : IExportLog
    {
        public Task<Result<ExportLogRead>> ReadAsync(TenantId tenant, CancellationToken cancellationToken) => inner.ReadAsync(tenant, cancellationToken);

        public Task<Result> AppendAsync(TenantId tenant, ExportLogEntry entry, CancellationToken cancellationToken) =>
            entry.Status == refused
                ? Task.FromResult(Result.Failure(OperationError.Create(ErrorKind.StorageFailure, StorageMessageKeys.Failure, "export log")))
                : inner.AppendAsync(tenant, entry, cancellationToken);

        public Task<Result<IAsyncDisposable>> ReserveAsync(TenantId tenant, CancellationToken cancellationToken) => inner.ReserveAsync(tenant, cancellationToken);
    }

    private sealed class UnwritableMemory(IItemMemoryRepository inner, bool throws = false) : IItemMemoryRepository
    {
        public Task<Result<StoredDocument<ItemMemory>>> LoadAsync(TenantId tenant, CancellationToken cancellationToken) => inner.LoadAsync(tenant, cancellationToken);

        public Task<Result<long>> SaveAsync(TenantId tenant, ItemMemory memory, long expectedRevision, CancellationToken cancellationToken)
        {
            if (throws)
            {
                throw new InvalidOperationException("unerwartet");
            }

            Result<long> failed = OperationError.Create(ErrorKind.StorageFailure, StorageMessageKeys.Failure, "item memory");
            return Task.FromResult(failed);
        }
    }

    private string LogFile => Path.Combine(root, "config", "tenants", "MUSTER", "data", "export-log.jsonl");

    // The invoice was exported before, so the dialog already shows EXP013. One more export on the same day by the same user is still news.
    [Fact]
    public async Task AnotherExportOnTheSameDayByTheSameUserAfterTheReviewWritesNothing()
    {
        (await Exporter().ExportAsync("MUSTER", Pdf("standard-single-invoice"), ManualInput.None, null, null, TestContext.Current.CancellationToken))
            .Kind.ShouldBe(ExportResultKind.Created);
        File.Delete(DeclarationFiles().Single());
        var dialog = Dialog();
        await dialog.LoadAsync(TestContext.Current.CancellationToken);
        dialog.SetAccepted(dialog.Warnings.ShouldHaveSingleItem().Id, true);
        await AppendSameExportOneMinuteLaterAsync();

        var result = await dialog.ReleaseAsync(TestContext.Current.CancellationToken);

        result.ShouldNotBeNull().Kind.ShouldBe(ExportResultKind.Changed);
        DeclarationFiles().ShouldBeEmpty();
    }

    private async Task AppendSameExportOneMinuteLaterAsync()
    {
        var log = services.GetRequiredService<ZollAusfuhr.Application.Ports.IExportLog>();
        var tenant = TenantId.TryCreate("MUSTER").Value;
        var last = (await log.ReadAsync(tenant, TestContext.Current.CancellationToken)).Value.Entries[^1];
        var again = last with { OperationId = "another", Timestamp = last.Timestamp.AddMinutes(1) };
        (await log.AppendAsync(tenant, again, TestContext.Current.CancellationToken)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task AnotherOutputFolderThanInTheReviewWritesNothing()
    {
        var dialog = Dialog();
        await dialog.LoadAsync(TestContext.Current.CancellationToken);
        var tenantFile = Path.Combine(root, "config", "tenants", "MUSTER", "tenant.json");
        var elsewhere = Directory.CreateDirectory(Path.Combine(root, "elsewhere")).FullName;
        File.WriteAllText(tenantFile, File.ReadAllText(tenantFile).Replace(OutputFolder.Replace("\\", "\\\\", StringComparison.Ordinal), elsewhere.Replace("\\", "\\\\", StringComparison.Ordinal), StringComparison.Ordinal));

        (await dialog.ReleaseAsync(TestContext.Current.CancellationToken)).ShouldNotBeNull().Kind.ShouldBe(ExportResultKind.Changed);

        Directory.EnumerateFileSystemEntries(elsewhere).ShouldBeEmpty();
        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();
    }

    // A shipment of two invoices of which one was exported before: the warning and its link to the history name that one, not the first.
    [Fact]
    public async Task OnlyTheInvoiceThatWasExportedBeforeIsNamed()
    {
        var manual = new ManualInput { Packages = 5, LoadCarriers = 2 };
        (await Exporter().ExportAsync("MUSTER", Pdf("consolidated-two-invoices"), manual, null, null, TestContext.Current.CancellationToken))
            .Kind.ShouldBe(ExportResultKind.Created);
        File.WriteAllLines(LogFile, File.ReadAllLines(LogFile).Select(line => line.Replace("[\"900201-12012027\",\"900202-12012027\"]", "[\"900202-12012027\"]", StringComparison.Ordinal)));

        var review = await Exporter().ReviewAsync("MUSTER", Pdf("consolidated-two-invoices"), manual, null, TestContext.Current.CancellationToken);

        var finding = review.Findings.Single(item => item.Code == "EXP013");
        finding.Subject.ShouldBe("900202-12012027");
        finding.Text.ShouldNotContain("900201");
        finding.Text.ShouldContain(" Uhr von ");
    }

    [Fact]
    public async Task AnotherPresentationDateThanInTheReviewWritesNothing()
    {
        var service = services.GetRequiredService<DeclarationExportService>();
        var tenant = TenantId.TryCreate("MUSTER").Value;
        var seen = ManualInput.None.ToExportInput() with { PresentationDate = new DateOnly(2027, 3, 10), CheckPresentationDate = false };
        var review = await service.ReviewAsync(tenant, Pdf("standard-single-invoice"), seen, TestContext.Current.CancellationToken);
        review.Value.Stamp.ShouldNotBeEmpty();

        var later = seen with { PresentationDate = new DateOnly(2027, 3, 11), AcceptWarnings = true, ReviewStamp = review.Value.Stamp };
        var changed = await service.ExportAsync(tenant, Pdf("standard-single-invoice"), later, TestContext.Current.CancellationToken);

        changed.Value.ReviewChanged.ShouldBeTrue();
        changed.Value.Exported.ShouldBeFalse();
        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();
        Directory.Exists(InvoiceFolder).ShouldBeFalse();

        var same = await service.ExportAsync(tenant, Pdf("standard-single-invoice"), seen with { AcceptWarnings = true, ReviewStamp = review.Value.Stamp }, TestContext.Current.CancellationToken);
        same.Value.ReviewChanged.ShouldBeFalse();
        same.Value.Exported.ShouldBeTrue();
    }

    [Fact]
    public async Task OtherEntriesOrAnotherPdfThanInTheReviewWriteNothing()
    {
        var path = Path.Combine(root, "in", "rechnung.pdf");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.Copy(Pdf("non-eu-origin"), path);
        var manual = new ManualInput { Packages = 3, LoadCarriers = 1 };
        var review = await Exporter().ReviewAsync("MUSTER", path, manual, null, TestContext.Current.CancellationToken);
        review.Stamp.ShouldNotBeEmpty();

        var otherEntries = await Exporter().ExportAsync("MUSTER", path, manual with { Packages = 4 }, null, review.Stamp, TestContext.Current.CancellationToken);
        File.Copy(Pdf("standard-single-invoice"), path, overwrite: true);
        var otherPdf = await Exporter().ExportAsync("MUSTER", path, manual, null, review.Stamp, TestContext.Current.CancellationToken);

        otherEntries.Kind.ShouldBe(ExportResultKind.Changed);
        otherPdf.Kind.ShouldBe(ExportResultKind.Changed);
        otherPdf.Details.ShouldHaveSingleItem().ShouldContain("geändert");
        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();
    }

    [Fact]
    public async Task TheSameReviewTwiceHasTheSameStamp()
    {
        var manual = new ManualInput { Packages = 5, LoadCarriers = 2 };

        var first = await Exporter().ReviewAsync("MUSTER", Pdf("consolidated-two-invoices"), manual, null, TestContext.Current.CancellationToken);
        var second = await Exporter().ReviewAsync("MUSTER", Pdf("consolidated-two-invoices"), manual, null, TestContext.Current.CancellationToken);

        first.Stamp.ShouldNotBeEmpty();
        second.Stamp.ShouldBe(first.Stamp);
    }

    private ExportDialogPresenter Dialog() => new(Exporter(), "MUSTER", Pdf("standard-single-invoice"), ManualInput.None, null);

    private List<string> DeclarationFiles() =>
        Directory.Exists(OutputFolder) ? [.. Directory.EnumerateFiles(OutputFolder, "*.xml")] : [];

    [Fact]
    public async Task ADocumentThatLacksDataIsBlockedWithItsFindings()
    {
        var review = await Exporter().ReviewAsync("MUSTER", Pdf("unknown-destination"), ManualInput.None, null, TestContext.Current.CancellationToken);

        review.IsBlocked.ShouldBeTrue();
        review.Declarations.ShouldBeEmpty();
        review.Findings.ShouldContain(finding => finding.Level == FindingLevel.Error);
        review.Findings.Select(finding => finding.Level).ShouldBe(review.Findings.Select(finding => finding.Level).OrderByDescending(level => level));
    }

    [Fact]
    public async Task ASecondExportOfTheSameInvoiceIsAWarningInTheReview()
    {
        var manual = ManualInput.None;
        (await Exporter().ExportAsync("MUSTER", Pdf("standard-single-invoice"), manual, null, null, TestContext.Current.CancellationToken))
            .Kind.ShouldBe(ExportResultKind.Created);

        var review = await Exporter().ReviewAsync("MUSTER", Pdf("standard-single-invoice"), manual, null, TestContext.Current.CancellationToken);

        review.Findings.ShouldContain(finding => finding.Code == "EXP013" && finding.Level == FindingLevel.Warning);
    }

    [Fact]
    public async Task ADocumentOfSeveralInvoicesShowsTheCorrectionAndOneBlockPerDeclaration()
    {
        var manual = new ManualInput { Packages = 5, LoadCarriers = 2 };

        var review = await Exporter().ReviewAsync("MUSTER", Pdf("consolidated-two-invoices"), manual, null, TestContext.Current.CancellationToken);

        review.Problem.ShouldBeNull();
        review.Corrections.ShouldNotBeEmpty();
        review.Declarations.ShouldAllBe(declaration => declaration.Lines.Count > 0);
    }

    [Fact]
    public async Task AFileThatIsNoPdfGivesAGermanProblemInTheReview()
    {
        var path = Path.Combine(root, "kaputt.pdf");
        Directory.CreateDirectory(root);
        await File.WriteAllTextAsync(path, "kein PDF", TestContext.Current.CancellationToken);

        var review = await Exporter().ReviewAsync("MUSTER", path, ManualInput.None, null, TestContext.Current.CancellationToken);

        review.Problem.ShouldNotBeNullOrWhiteSpace();
        review.IsBlocked.ShouldBeTrue();
    }

    [Fact]
    public async Task TheProposedDateHasAWindowAndADateInThePastIsRefused()
    {
        var dates = new PresentationDates(
            services.GetRequiredService<ITenantRepository>(), services.GetRequiredService<PresentationDateService>(), services.GetRequiredService<MessageCatalog>());

        var proposal = await dates.ProposeAsync("MUSTER", TestContext.Current.CancellationToken);
        var past = await dates.CheckAsync("MUSTER", new DateOnly(2020, 1, 7), TestContext.Current.CancellationToken);

        proposal.Problem.ShouldBeEmpty();
        proposal.Date.ShouldNotBeNull().ShouldBeGreaterThan(new DateOnly(2026, 12, 20));
        proposal.Window.ShouldContain("–");
        past.ShouldContain(finding => finding.IsError && finding.Text.Contains("PRES001", StringComparison.Ordinal));
        (await dates.CheckAsync("MUSTER", proposal.Date.Value, TestContext.Current.CancellationToken)).ShouldAllBe(finding => !finding.IsError);
    }
}
