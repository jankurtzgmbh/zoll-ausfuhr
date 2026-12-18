using Shouldly;
using Xunit;
using ZollAusfuhr.Export.ZAtlas.ExpDat;

namespace ZollAusfuhr.Cli.Tests;

/// <summary>Runs <c>declaration export</c> on the synthetic sample invoices against a copy of the sample configuration.</summary>
public sealed class DeclarationExportTests : IDisposable
{
    private readonly StringWriter _out = new();
    private readonly StringWriter _error = new();
    private readonly string _root;
    private readonly string _config;

    // Monday 2026-03-09, 10:00 in Germany: before the sample tenant's cut-off time (11:30).
    private DateTimeOffset _now = new(2026, 3, 9, 9, 0, 0, TimeSpan.Zero);

    public DeclarationExportTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "zollausfuhr-tests", Guid.NewGuid().ToString("N"));
        _config = Path.Combine(_root, "config");
        var source = Path.Combine(AppContext.BaseDirectory, "samples", "config");
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(_config, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }

        // The sample tenant writes below the documents folder of the user; the tests use a folder of their own.
        var tenantFile = Path.Combine(_config, "tenants", "MUSTER", "tenant.json");
        var json = File.ReadAllText(tenantFile).Replace("%DOCUMENTS%\\\\Zoll\\\\%TENANT%\\\\XML", OutputFolder.Replace("\\", "\\\\", StringComparison.Ordinal), StringComparison.Ordinal);
        json.ShouldContain(OutputFolder.Replace("\\", "\\\\", StringComparison.Ordinal));
        File.WriteAllText(tenantFile, json);
    }

    private string OutputFolder => Path.Combine(_root, "xml");

    public void Dispose()
    {
        _out.Dispose();
        _error.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task ReadyInvoiceIsExportedAsAFileThatConformsToTheSchema()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);

        var files = Directory.GetFiles(OutputFolder);
        files.Length.ShouldBe(1);
        Path.GetFileName(files[0]).ShouldStartWith("E_EXP_DAT_");
        Path.GetExtension(files[0]).ShouldBe(".xml");
        ExpDatSchema.Validate(await File.ReadAllBytesAsync(files[0], TestContext.Current.CancellationToken)).ShouldBeEmpty();
        _out.ToString().ShouldContain(files[0]);
        _error.ToString().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("unknown-destination")]
    [InlineData("eu-destination")]
    [InlineData("non-eu-origin")]
    [InlineData("consolidated-two-invoices")]
    public async Task InvoiceWithMissingDataIsNotExported(string sample)
    {
        (await Run(Pdf(sample), "--date", "2026-03-10")).ShouldBe(ExitCodes.ValidationErrors);

        Directory.Exists(OutputFolder).ShouldBeFalse();
        _error.ToString().ShouldContain("Nicht exportiert");
        _out.ToString().ShouldContain("INV");
    }

    [Fact]
    public async Task ManualEntriesCoverWhatAnInvoiceLacks()
    {
        // The sample invoice for an unknown destination lacks the exit customs office, the packages and the load carriers.
        var exitCode = await Run(Pdf("unknown-destination"), "--date", "2026-03-10", "--exit-customs-office", "DE004055", "--packages", "3", "--load-carriers", "1");

        _error.ToString().ShouldBeEmpty();
        exitCode.ShouldBe(ExitCodes.Ok);
        var file = Directory.GetFiles(OutputFolder).ShouldHaveSingleItem();
        var xml = await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken);
        xml.ShouldContain("DE004055");
        ExpDatSchema.Validate(await File.ReadAllBytesAsync(file, TestContext.Current.CancellationToken)).ShouldBeEmpty();
    }

    [Fact]
    public async Task InvoiceWithWarningsIsExportedOnlyAfterTheUserAcceptsThemOnPurpose()
    {
        // The sample with many items has the status "prüfen" (a warning), but nothing is missing.
        (await Run(Pdf("many-items"), "--date", "2026-03-10")).ShouldBe(ExitCodes.ValidationErrors);

        Directory.Exists(OutputFolder).ShouldBeFalse();
        _out.ToString().ShouldContain("[Warnung]");
        _error.ToString().ShouldContain("--accept-warnings");

        (await Run(Pdf("many-items"), "--date", "2026-03-10", "--accept-warnings")).ShouldBe(ExitCodes.Ok);

        Directory.GetFiles(OutputFolder).ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData("--exit-customs-office", "DE004055")]
    [InlineData("--packages", "3")]
    [InlineData("--load-carriers", "1")]
    public async Task OneManualEntryDoesNotCoverTheOthers(string option, string value)
    {
        (await Run(Pdf("unknown-destination"), "--date", "2026-03-10", option, value)).ShouldBe(ExitCodes.ValidationErrors);

        Directory.Exists(OutputFolder).ShouldBeFalse();
        _error.ToString().ShouldContain("Nicht exportiert");
    }

    [Fact]
    public async Task MalformedManualExitCustomsOfficeIsReportedOnTheDeclaration()
    {
        (await Run(Pdf("unknown-destination"), "--date", "2026-03-10", "--exit-customs-office", "12", "--packages", "3", "--load-carriers", "1")).ShouldBe(ExitCodes.ValidationErrors);

        Directory.Exists(OutputFolder).ShouldBeFalse();
        _out.ToString().ShouldContain("EXP003");
    }

    [Fact]
    public async Task ManualEntriesCoverWhatTheLastInvoiceOfAConsolidatedShipmentLacks()
    {
        (await Run(Pdf("consolidated-two-invoices"), "--date", "2026-03-10", "--packages", "5", "--load-carriers", "2")).ShouldBe(ExitCodes.Ok);

        Directory.GetFiles(OutputFolder).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task WithoutADateTheNextWorkingDayAfterTheCutOffIsProposed()
    {
        // Friday 2026-03-13, 15:00 in Germany: after the cut-off time, so two working days ahead: Tuesday 2026-03-17.
        _now = new DateTimeOffset(2026, 3, 13, 14, 0, 0, TimeSpan.Zero);

        (await Run(Pdf("standard-single-invoice"))).ShouldBe(ExitCodes.Ok);

        var xml = await File.ReadAllTextAsync(Directory.GetFiles(OutputFolder).ShouldHaveSingleItem(), TestContext.Current.CancellationToken);
        xml.ShouldContain("<ja10GestAnfang>20260317080000</ja10GestAnfang>");
        xml.ShouldContain("<ja10GestEnde>20260317100000</ja10GestEnde>");
    }

    [Fact]
    public async Task WithoutADateTheNextWorkingDayBeforeTheCutOffIsProposed()
    {
        (await Run(Pdf("standard-single-invoice"))).ShouldBe(ExitCodes.Ok);

        var xml = await File.ReadAllTextAsync(Directory.GetFiles(OutputFolder).ShouldHaveSingleItem(), TestContext.Current.CancellationToken);
        xml.ShouldContain("<ja10GestAnfang>20260310080000</ja10GestAnfang>");
    }

    [Fact]
    public async Task DateInThePastIsNotExported()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-06")).ShouldBe(ExitCodes.ValidationErrors);

        Directory.Exists(OutputFolder).ShouldBeFalse();
        _out.ToString().ShouldContain("PRES001");
    }

    [Fact]
    public async Task DateWithoutWorkingDayIsAWarningThatNeedsToBeAccepted()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-14")).ShouldBe(ExitCodes.ValidationErrors);

        _out.ToString().ShouldContain("[Warnung] PRES002");
        Directory.Exists(OutputFolder).ShouldBeFalse();

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-14", "--accept-warnings")).ShouldBe(ExitCodes.Ok);

        Directory.GetFiles(OutputFolder).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task InvalidDateIsAUsageError()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "10.03.2026")).ShouldBe(ExitCodes.Usage);

        Directory.Exists(OutputFolder).ShouldBeFalse();
        _error.ToString().ShouldContain("ungültig");
    }

    [Fact]
    public async Task RelativeOutputFolderIsRefused()
    {
        var tenantFile = Path.Combine(_config, "tenants", "MUSTER", "tenant.json");
        File.WriteAllText(tenantFile, File.ReadAllText(tenantFile).Replace(OutputFolder.Replace("\\", "\\\\", StringComparison.Ordinal), "relative", StringComparison.Ordinal));

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.ValidationErrors);

        _error.ToString().ShouldContain("Ausgabeordner");
        Directory.Exists("relative").ShouldBeFalse();
    }

    private static string Pdf(string sample) => Path.Combine(AppContext.BaseDirectory, "samples", "invoices", sample + ".pdf");

    private Task<int> Run(string pdf, params string[] options) =>
        CliApplication.RunAsync(
            ["declaration", "export", pdf, "--tenant", "MUSTER", .. options, "--config", _config],
            new CliConsole(_out, _error, _ => null, new FixedTimeProvider(_now)),
            CancellationToken.None);
}
