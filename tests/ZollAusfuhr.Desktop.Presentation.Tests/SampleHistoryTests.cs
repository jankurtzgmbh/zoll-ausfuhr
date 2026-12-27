using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Composition;
using ZollAusfuhr.Desktop.Presentation.Details;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.Export;
using ZollAusfuhr.Desktop.Presentation.History;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

/// <summary>The history of the window on real exports of sample invoices: the export log as the application writes it, read by the code the window uses.</summary>
public sealed class SampleHistoryTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "zollausfuhr-tests", Guid.NewGuid().ToString("N"));
    private readonly ServiceProvider services;

    public SampleHistoryTests()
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
            .Replace("%DOCUMENTS%\\\\Zoll\\\\%TENANT%\\\\HR", Path.Combine(root, "invoices").Replace("\\", "\\\\", StringComparison.Ordinal), StringComparison.Ordinal);
        File.WriteAllText(tenantFile, json);
        services = new ServiceCollection().AddZollAusfuhr(config).BuildServiceProvider();
        Directory.CreateDirectory(OutputFolder);
    }

    private string OutputFolder => Path.Combine(root, "xml");

    private string LogFile => Path.Combine(root, "config", "tenants", "MUSTER", "data", "export-log.jsonl");

    public void Dispose()
    {
        services.Dispose();
        Directory.Delete(root, recursive: true);
    }

    private static string Pdf(string sample) => Path.Combine(AppContext.BaseDirectory, "samples", "invoices", sample + ".pdf");

    private ExportHistoryAdapter Adapter() => new(
        services.GetRequiredService<ExportHistoryService>(), services.GetRequiredService<OpenExportService>(), services.GetRequiredService<MessageCatalog>());

    private DocumentExporter Exporter() => new(services.GetRequiredService<DeclarationExportService>(), services.GetRequiredService<MessageCatalog>());

    private async Task ExportAsync(string sample, ManualInput? manual = null)
    {
        var result = await Exporter().ExportAsync("MUSTER", Pdf(sample), manual ?? ManualInput.None, null, reviewStamp: null, TestContext.Current.CancellationToken);
        result.Kind.ShouldBe(ExportResultKind.Created, string.Join(" ", result.Details));
    }

    [Fact]
    public async Task ThreeExportsAndADamagedLastLineAreShownRightAndTheDamageIsNamed()
    {
        await ExportAsync("standard-single-invoice");
        await ExportAsync("consolidated-two-invoices", new ManualInput { Packages = 5, LoadCarriers = 2 });
        await ExportAsync("long-item-number", new ManualInput { Packages = 3, LoadCarriers = 1 });
        // What a crash while the log is written leaves: a half line at the end.
        await File.AppendAllTextAsync(LogFile, "{\"timestamp\":\"2026-12-21T10:00:00+01:00\",\"user\":\"a.muster", TestContext.Current.CancellationToken);

        var view = await Adapter().ListAsync("MUSTER", TestContext.Current.CancellationToken);

        view.Problem.ShouldBeNull();
        view.Rows.Count.ShouldBe(3);
        view.Rows.ShouldAllBe(row => row.State == HistoryState.Created && row.StateText == "erzeugt");
        view.Rows.Select(row => row.Invoices).ShouldContain("900101-11012027");
        view.Rows.Select(row => row.Invoices).ShouldAllBe(text => text.Length > 0);
        view.Problems.ShouldHaveSingleItem();
        var presenter = new HistoryPresenter(Adapter(), "MUSTER");
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.Overview.ShouldBe("3 Anmeldungen im Protokoll: 3 erzeugt");
        presenter.LogNotice.ShouldStartWith("Nicht gelesen und im Verlauf ausgelassen:");
    }

    [Fact]
    public async Task TheFilesOfAnExportAreFoundAndOneThatWasPickedUpIsSaidToBeGone()
    {
        await ExportAsync("standard-single-invoice");
        var presenter = new HistoryPresenter(Adapter(), "MUSTER");
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.Select(0);
        await presenter.LookUpFilesAsync(TestContext.Current.CancellationToken);

        presenter.Files.Select(file => file.Label).ShouldBe(["Anmeldung", "Korrigierte Rechnung", "Archivkopie"]);
        presenter.Files.ShouldAllBe(file => file.Presence == HistoryFilePresence.Present);
        presenter.FolderFile.ShouldNotBeNull().Folder.ShouldBe(OutputFolder);
        var invoice = presenter.InvoiceFile.ShouldNotBeNull();
        File.Exists(System.IO.Path.Combine(invoice.Folder!, invoice.Name)).ShouldBeTrue();

        // The customs software takes the declaration file away.
        File.Delete(Directory.GetFiles(OutputFolder, "*.xml").ShouldHaveSingleItem());
        await presenter.LookUpFilesAsync(TestContext.Current.CancellationToken);

        var declaration = presenter.Files.Single(file => file.Label == "Anmeldung");
        declaration.Presence.ShouldBe(HistoryFilePresence.Absent);
        declaration.PresenceText.ShouldContain("nicht mehr im Importordner");
        presenter.Files.Where(file => file.Label != "Anmeldung").ShouldAllBe(file => file.Presence == HistoryFilePresence.Present);
    }

    [Fact]
    public async Task TheFilesAreFoundInTheFoldersTheLogNamesEvenAfterTheTenantMovedThem()
    {
        await ExportAsync("standard-single-invoice");
        var moved = Path.Combine(root, "invoices-new");
        var tenantFile = Path.Combine(root, "config", "tenants", "MUSTER", "tenant.json");
        File.WriteAllText(
            tenantFile,
            File.ReadAllText(tenantFile).Replace(Path.Combine(root, "invoices").Replace("\\", "\\\\", StringComparison.Ordinal), moved.Replace("\\", "\\\\", StringComparison.Ordinal), StringComparison.Ordinal));
        var presenter = new HistoryPresenter(Adapter(), "MUSTER");
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.Select(0);
        await presenter.LookUpFilesAsync(TestContext.Current.CancellationToken);

        presenter.Files.ShouldAllBe(file => file.Presence == HistoryFilePresence.Present);
        presenter.Files.Single(file => file.Label == "Korrigierte Rechnung").Folder.ShouldBe(Path.Combine(root, "invoices"));
    }

    // Everybody who exports can write the log: a line that names a foreign server must not make this computer sign in there.
    [Fact]
    public async Task AFolderOnAServerThatTheSettingsDoNotNameIsNotLookedAt()
    {
        await ExportAsync("standard-single-invoice");
        var lines = File.ReadAllLines(LogFile);
        File.WriteAllLines(LogFile, lines.Select(line => System.Text.RegularExpressions.Regex.Replace(line, "\"(declaration|invoice|archive)Folder\":\"(?:[^\"\\\\]|\\\\.)*\"", "\"$1Folder\":\"//fremd/ablage\"")));
        var presenter = new HistoryPresenter(Adapter(), "MUSTER");
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.Select(0);

        await presenter.LookUpFilesAsync(TestContext.Current.CancellationToken);

        presenter.Files.Count.ShouldBe(3);
        presenter.Files.ShouldAllBe(file => file.Presence == HistoryFilePresence.Unknown && file.Folder == null);
        presenter.Files.ShouldAllBe(file => file.PresenceText.Contains("steht nicht in den Einstellungen", StringComparison.Ordinal));
        presenter.InvoiceFile.ShouldBeNull();
        presenter.FolderFile.ShouldBeNull();
    }

    [Fact]
    public async Task ALogLineFromBeforeTheFoldersWereLoggedLooksInTheFoldersConfiguredToday()
    {
        await ExportAsync("standard-single-invoice");
        File.WriteAllLines(LogFile, File.ReadAllLines(LogFile).Select(line =>
            System.Text.RegularExpressions.Regex.Replace(line, "\"(?:invoiceFolder|archiveFolder)\":\"(?:[^\"\\\\]|\\\\.)*\",?", string.Empty)));
        File.ReadAllText(LogFile).ShouldNotContain("invoiceFolder");
        var presenter = new HistoryPresenter(Adapter(), "MUSTER");
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.Select(0);
        await presenter.LookUpFilesAsync(TestContext.Current.CancellationToken);

        presenter.Rows.ShouldHaveSingleItem();
        presenter.Files.Select(file => file.Label).ShouldBe(["Anmeldung", "Korrigierte Rechnung", "Archivkopie"]);
        presenter.Files.ShouldAllBe(file => file.Presence == HistoryFilePresence.Present);
    }

    [Fact]
    public async Task AnExportThatNeverEndedIsShownAsOpenAndClearingItMakesItCompleted()
    {
        await ExportAsync("standard-single-invoice");
        var lines = File.ReadAllLines(LogFile);
        // Somebody else began the export on another day: clearing it now must not hide that.
        File.WriteAllLines(LogFile, lines[..^1].Select(line => System.Text.RegularExpressions.Regex.Replace(
            System.Text.RegularExpressions.Regex.Replace(line, "\"user\":\"[^\"]*\"", "\"user\":\"kollege\""),
            "\"timestamp\":\"[^\"]*\"", "\"timestamp\":\"2026-03-09T10:15:00.0000000+01:00\"")));
        var presenter = new HistoryPresenter(Adapter(), "MUSTER");
        await presenter.LoadAsync(TestContext.Current.CancellationToken);

        presenter.Rows.ShouldHaveSingleItem().StateText.ShouldBe("Export offen");
        presenter.Select(0);
        presenter.CanClearOpen.ShouldBeTrue();

        var tenant = ZollAusfuhr.Domain.ValueObjects.TenantId.TryCreate("MUSTER").Value;
        (await services.GetRequiredService<OpenExportService>().ResolveAsync(tenant, "900101-11012027", imported: true, TestContext.Current.CancellationToken)).IsSuccess.ShouldBeTrue();
        await presenter.LoadAsync(TestContext.Current.CancellationToken);

        var cleared = presenter.Selected.ShouldNotBeNull();
        cleared.StateText.ShouldBe("abgeschlossen");
        cleared.User.ShouldBe("kollege");
        cleared.WhenText.ShouldBe("09.03.2026 10:15");
        presenter.Details.Single(line => line.Label == "Exportiert von").Value.ShouldStartWith("kollege am 09.03.2026 10:15 auf ");
        presenter.Details.Single(line => line.Label == "Geklärt von").Value.ShouldStartWith(Environment.UserName + " am ");
        presenter.CanClearOpen.ShouldBeFalse();
        presenter.SetPeriod(new DateOnly(2026, 3, 9), new DateOnly(2026, 3, 9));
        presenter.Rows.ShouldHaveSingleItem();

        // The warning names the export, not the clearing.
        var review = await Exporter().ReviewAsync("MUSTER", Pdf("standard-single-invoice"), ManualInput.None, null, TestContext.Current.CancellationToken);
        review.Findings.Single(finding => finding.Code == "EXP013").Text.ShouldContain("am 09.03.2026 um 10:15 Uhr von kollege");
    }

    [Fact]
    public async Task AnInvoiceExportedBeforeGivesTheReviewTheNumberForTheLinkToTheHistory()
    {
        await ExportAsync("standard-single-invoice");

        var review = await Exporter().ReviewAsync("MUSTER", Pdf("standard-single-invoice"), ManualInput.None, null, TestContext.Current.CancellationToken);

        review.Findings.Single(finding => finding.Code == "EXP013").Subject.ShouldBe("900101-11012027");
        var dialog = new ExportDialogPresenter(Exporter(), "MUSTER", Pdf("standard-single-invoice"), ManualInput.None, null);
        await dialog.LoadAsync(TestContext.Current.CancellationToken);
        dialog.EarlierExportInvoice.ShouldBe("900101-11012027");

        // The link finds the export in the history.
        var history = new HistoryPresenter(Adapter(), "MUSTER", dialog.EarlierExportInvoice);
        await history.LoadAsync(TestContext.Current.CancellationToken);
        history.Rows.ShouldHaveSingleItem().Invoices.ShouldBe("900101-11012027");
    }

    // Z-ATLAS takes a file it refuses out of the folder, too: the export is „erzeugt“, the file is gone, and Z-ATLAS has nothing.
    [Fact]
    public async Task ADeclarationThatZAtlasRefusedIsEnteredAndTheInvoiceIsExportedAgainWithAWarningThatNamesTheEntry()
    {
        await ExportAsync("standard-single-invoice");
        var adapter = Adapter();
        var row = (await adapter.ListAsync("MUSTER", TestContext.Current.CancellationToken)).Rows.ShouldHaveSingleItem();

        // While the file waits, Z-ATLAS can still take it: nothing is entered.
        var waiting = await adapter.MarkNotImportedAsync("MUSTER", row, TestContext.Current.CancellationToken);
        waiting.Marked.ShouldBeFalse();
        waiting.Message.ShouldContain("liegt noch im Importordner");

        File.Delete(Directory.GetFiles(OutputFolder, "*.xml").ShouldHaveSingleItem());
        var presenter = new HistoryPresenter(adapter, "MUSTER");
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.Select(0);
        await presenter.LookUpFilesAsync(TestContext.Current.CancellationToken);
        (await presenter.MarkNotImportedAsync(TestContext.Current.CancellationToken)).ShouldBeTrue(presenter.Notice);
        await presenter.LoadAsync(TestContext.Current.CancellationToken);

        presenter.Selected.ShouldNotBeNull().StateText.ShouldBe("nicht in Z-ATLAS");
        presenter.Details.ShouldContain(line => line.Label == "Geklärt von");
        presenter.NotImported.ShouldBe(["900101-11012027"]);

        // A window that still shows the old state enters nothing a second time.
        var late = await adapter.MarkNotImportedAsync("MUSTER", row, TestContext.Current.CancellationToken);
        late.Marked.ShouldBeFalse();
        late.Message.ShouldContain("nicht mehr den Status „erzeugt“");

        var review = await Exporter().ReviewAsync("MUSTER", Pdf("standard-single-invoice"), ManualInput.None, null, TestContext.Current.CancellationToken);
        var warning = review.Findings.Where(finding => finding.Code.StartsWith("EXP0", StringComparison.Ordinal)).ShouldHaveSingleItem();
        (warning.Code, warning.Level, warning.Subject).ShouldBe(("EXP025", FindingLevel.Warning, "900101-11012027"));
        warning.Text.ShouldContain($"von {Environment.UserName} als „Nicht in Z-ATLAS“ eingetragen");
    }

    [Fact]
    public async Task AFreshTenantHasAnEmptyHistory()
    {
        var presenter = new HistoryPresenter(Adapter(), "MUSTER");

        await presenter.LoadAsync(TestContext.Current.CancellationToken);

        presenter.Problem.ShouldBeNull();
        presenter.Overview.ShouldBe("Für diesen Mandanten wurde noch nichts exportiert.");
    }
}
