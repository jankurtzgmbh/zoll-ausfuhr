using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Composition;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.Export;
using ZollAusfuhr.Desktop.Presentation.OpenExports;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

/// <summary>Clearing open exports in the window: the same log, the same rules as <c>declaration resolve</c>, on a real export of a sample invoice.</summary>
public sealed class SampleOpenExportsTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "zollausfuhr-tests", Guid.NewGuid().ToString("N"));
    private readonly ServiceProvider services;

    public SampleOpenExportsTests()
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

    private OpenExportsAdapter Adapter() => new(services.GetRequiredService<OpenExportService>(), services.GetRequiredService<MessageCatalog>());

    private DocumentExporter Exporter() => new(services.GetRequiredService<DeclarationExportService>(), services.GetRequiredService<MessageCatalog>());

    // What a crash, a power failure or a log that cannot be written after publishing leaves: the line "started" without its end.
    private async Task ExportAndCrashAsync(string sample = "standard-single-invoice", ManualInput? manual = null)
    {
        var result = await Exporter().ExportAsync("MUSTER", Pdf(sample), manual ?? ManualInput.None, null, reviewStamp: null, TestContext.Current.CancellationToken);
        result.Kind.ShouldBe(ExportResultKind.Created, string.Join(" ", result.Details));
        var lines = File.ReadAllLines(LogFile);
        File.WriteAllLines(LogFile, lines[..^1]);
    }

    private static string[] Statuses(string[] lines) =>
        [.. lines.Select(line => System.Text.Json.JsonDocument.Parse(line).RootElement.GetProperty("status").GetString()!)];

    [Fact]
    public async Task AnExportThatNeverEndedIsListedWithItsFileStillWaiting()
    {
        await ExportAndCrashAsync();

        var view = await Adapter().ListAsync("MUSTER", TestContext.Current.CancellationToken);

        view.Problem.ShouldBeNull();
        var row = view.Rows.ShouldHaveSingleItem();
        row.Invoices.ShouldBe("900101-11012027");
        row.File.ShouldBe(OpenExportFile.Waiting);
        row.FileText.ShouldContain("liegt noch im Importordner");
    }

    // F5 twice, or a reading that is slower than the answer: the older list must not replace the newer one.
    [Fact]
    public async Task OfTwoReadingsOnlyTheLastOneCounts()
    {
        await ExportAndCrashAsync();
        var slow = new SlowFirstReading(Adapter());
        var presenter = new OpenExportsPresenter(slow, "MUSTER");
        var first = presenter.LoadAsync(TestContext.Current.CancellationToken);

        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.Rows.ShouldHaveSingleItem();
        slow.First.SetResult(new OpenExportsView());
        await first;

        presenter.Rows.ShouldHaveSingleItem();
        presenter.Phase.ShouldBe(OpenExportsPhase.Ready);
    }

    private sealed class SlowFirstReading(IOpenExports inner) : IOpenExports
    {
        private int readings;

        public TaskCompletionSource<OpenExportsView> First { get; } = new();

        public Task<OpenExportsView> ListAsync(string tenantId, CancellationToken cancellationToken) =>
            readings++ == 0 ? First.Task : inner.ListAsync(tenantId, cancellationToken);

        public Task<OpenExportClearing> ClearAsync(string tenantId, OpenExportRow row, bool imported, CancellationToken cancellationToken) =>
            inner.ClearAsync(tenantId, row, imported, cancellationToken);
    }

    [Fact]
    public async Task ADamagedLastLineOfTheLogIsNamedAboveTheList()
    {
        await ExportAndCrashAsync();
        await File.AppendAllTextAsync(LogFile, "{\"timestamp\":\"20", TestContext.Current.CancellationToken);
        var presenter = new OpenExportsPresenter(Adapter(), "MUSTER");

        await presenter.LoadAsync(TestContext.Current.CancellationToken);

        presenter.Rows.ShouldHaveSingleItem();
        presenter.Summary.ShouldContain("Der letzte Eintrag des Exportprotokolls ist beschädigt");
        presenter.Summary.ShouldContain("Zeile 2");
    }

    [Fact]
    public async Task AnExportWithoutAFinishedLogLineNoLongerOffersExportingTheInvoiceAgainAndTheWindowSaysHowToClearIt()
    {
        await ExportAndCrashAsync();

        var result = await Exporter().ReviewAsync("MUSTER", Pdf("standard-single-invoice"), ManualInput.None, null, TestContext.Current.CancellationToken);

        var finding = result.Findings.Single(item => item.Code == "EXP021");
        finding.Text.ShouldContain("Offene Exporte klären");
        finding.Text.ShouldNotContain("--imported");
    }

    [Fact]
    public async Task NotImportedIsRefusedWhileTheFileWaitsAndAllowedOnceItIsGone()
    {
        await ExportAndCrashAsync();
        var presenter = new OpenExportsPresenter(Adapter(), "MUSTER");
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.Select(0);

        presenter.CanClearImported.ShouldBeTrue();
        presenter.CanClearNotImported.ShouldBeFalse();
        presenter.Hint.ShouldContain("wartet auf Z-ATLAS");
        presenter.Confirmation(imported: false).ShouldBeNull();
        (await presenter.ClearAsync(imported: false, TestContext.Current.CancellationToken)).ShouldBeFalse();
        Statuses(File.ReadAllLines(LogFile)).ShouldBe(["started"]);

        // The customs software picked the file up (or it was removed on purpose): now the answer is possible.
        File.Delete(Directory.GetFiles(OutputFolder, "*.xml").ShouldHaveSingleItem());
        await presenter.LoadAsync(TestContext.Current.CancellationToken);

        presenter.Selected.ShouldNotBeNull();
        presenter.CanClearNotImported.ShouldBeTrue();
        presenter.Confirmation(imported: false).ShouldNotBeNull().Heading.ShouldContain("900101-11012027");
        (await presenter.ClearAsync(imported: false, TestContext.Current.CancellationToken)).ShouldBeTrue();

        Statuses(File.ReadAllLines(LogFile)).ShouldBe(["started", "resolvedNotImported"]);
        presenter.Rows.ShouldBeEmpty();
        presenter.ClearedCount.ShouldBe(1);
        presenter.Cleared.ShouldHaveSingleItem().Imported.ShouldBeFalse();
        presenter.StillOpen.ShouldBeEmpty();
        presenter.Notice.ShouldContain("nicht in Z-ATLAS");
        presenter.Summary.ShouldBe("Es gibt keine offenen Exporte.");
    }

    // The answer is entered, then the share goes away: the other export is still open, whatever the empty list says.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AListThatCannotBeReadAgainDoesNotMakeTheOtherExportsLookCleared(bool throws)
    {
        await ExportAndCrashAsync();
        await ExportAndCrashAsync("consolidated-two-invoices", new ManualInput { Packages = 5, LoadCarriers = 2 });
        var presenter = new OpenExportsPresenter(new UnreadableAfterClearing(Adapter(), throws), "MUSTER");
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.Rows.Count.ShouldBe(2);
        presenter.Select(0);

        (await presenter.ClearAsync(imported: true, TestContext.Current.CancellationToken)).ShouldBeTrue();

        presenter.Problem.ShouldNotBeNull();
        presenter.Rows.ShouldBeEmpty();
        presenter.StillOpen.ShouldBe(["900201-12012027", "900202-12012027"]);
    }

    private sealed class UnreadableAfterClearing(IOpenExports inner, bool throws) : IOpenExports
    {
        private bool cleared;

        public Task<OpenExportsView> ListAsync(string tenantId, CancellationToken cancellationToken) => !cleared
            ? inner.ListAsync(tenantId, cancellationToken)
            : throws ? throw new IOException("offline") : Task.FromResult(new OpenExportsView { Problem = "offline" });

        public Task<OpenExportClearing> ClearAsync(string tenantId, OpenExportRow row, bool imported, CancellationToken cancellationToken)
        {
            cleared = true;
            return inner.ClearAsync(tenantId, row, imported, cancellationToken);
        }
    }

    [Fact]
    public async Task ImportedCanBeEnteredWhileTheFileWaitsAndTheInvoiceCountsAsExportedAfterwards()
    {
        await ExportAndCrashAsync();
        var presenter = new OpenExportsPresenter(Adapter(), "MUSTER");
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.Select(0);

        (await presenter.ClearAsync(imported: true, TestContext.Current.CancellationToken)).ShouldBeTrue();

        Statuses(File.ReadAllLines(LogFile)).ShouldBe(["started", "resolvedImported"]);
        presenter.Notice.ShouldContain("in Z-ATLAS vorhanden");
        var review = await Exporter().ReviewAsync("MUSTER", Pdf("standard-single-invoice"), ManualInput.None, null, TestContext.Current.CancellationToken);
        review.Findings.ShouldContain(finding => finding.Code == "EXP013");
        review.Findings.ShouldNotContain(finding => finding.Code == "EXP020" || finding.Code == "EXP021");
    }

    [Fact]
    public async Task NotImportedIsRefusedWhileTheOutputFolderCannotBeReached()
    {
        await ExportAndCrashAsync();
        var away = OutputFolder + "_offline";
        Directory.Move(OutputFolder, away);
        var presenter = new OpenExportsPresenter(Adapter(), "MUSTER");
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.Select(0);

        presenter.Selected.ShouldNotBeNull().File.ShouldBe(OpenExportFile.Unknown);
        presenter.CanClearNotImported.ShouldBeFalse();
        presenter.Hint.ShouldContain("nicht erreichbar");
        presenter.CanClearImported.ShouldBeTrue();
        Directory.Move(away, OutputFolder);
    }

    // The reason is the server, not the network: checking the connection would not help.
    [Fact]
    public async Task AFolderOnAServerThatTheSettingsDoNotNameIsNamedAsTheReason()
    {
        await ExportAndCrashAsync();
        File.WriteAllLines(LogFile, File.ReadAllLines(LogFile).Select(line => System.Text.RegularExpressions.Regex.Replace(
            line, "\"declarationFolder\":\"(?:[^\"\\\\]|\\\\.)*\"", "\"declarationFolder\":\"//fremd/ablage\"")));
        var presenter = new OpenExportsPresenter(Adapter(), "MUSTER");
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.Select(0);

        presenter.Selected.ShouldNotBeNull().File.ShouldBe(OpenExportFile.ForeignServer);
        presenter.CanClearNotImported.ShouldBeFalse();
        presenter.CanClearImported.ShouldBeTrue();
        presenter.Hint.ShouldContain("Server");
        var refused = await services.GetRequiredService<OpenExportService>().ResolveAsync(
            TenantId.TryCreate("MUSTER").Value, presenter.Selected!.Source, imported: false, TestContext.Current.CancellationToken);
        refused.Error!.MessageKey.ShouldBe(ExportMessageKeys.ResolveServerForeign);
        services.GetRequiredService<MessageCatalog>().Format(refused.Error).ShouldContain("„fremd“");
    }

    [Fact]
    public async Task ClearingTwiceInARowEntersOneLineOnly()
    {
        await ExportAndCrashAsync();
        var presenter = new OpenExportsPresenter(Adapter(), "MUSTER");
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.Select(0);

        var first = presenter.ClearAsync(imported: true, TestContext.Current.CancellationToken);
        var second = presenter.ClearAsync(imported: true, TestContext.Current.CancellationToken);

        (await first).ShouldBeTrue();
        (await second).ShouldBeFalse();
        Statuses(File.ReadAllLines(LogFile)).ShouldBe(["started", "resolvedImported"]);
    }

    [Fact]
    public async Task AnExportAnotherUserClearedInTheMeantimeIsReportedAndNothingIsEnteredTwice()
    {
        await ExportAndCrashAsync();
        var presenter = new OpenExportsPresenter(Adapter(), "MUSTER");
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        presenter.Select(0);

        // Somebody else clears it first (another window, the command line).
        var tenant = ZollAusfuhr.Domain.ValueObjects.TenantId.TryCreate("MUSTER").Value;
        (await services.GetRequiredService<OpenExportService>().ResolveAsync(tenant, "900101-11012027", imported: true, TestContext.Current.CancellationToken)).IsSuccess.ShouldBeTrue();

        (await presenter.ClearAsync(imported: true, TestContext.Current.CancellationToken)).ShouldBeFalse();

        presenter.Notice.ShouldContain("keinen offenen Export");
        presenter.Rows.ShouldBeEmpty();
        Statuses(File.ReadAllLines(LogFile)).ShouldBe(["started", "resolvedImported"]);
    }

    [Fact]
    public void TheBannerNamesTheNumberOfOpenExports()
    {
        OpenExportsPresenter.BannerText(0).ShouldBeEmpty();
        OpenExportsPresenter.BannerText(1).ShouldStartWith("Ein Export ist offen");
        OpenExportsPresenter.BannerText(3).ShouldStartWith("3 Exporte sind offen");
    }
}
