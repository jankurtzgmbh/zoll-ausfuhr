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
        json = json.Replace("%DOCUMENTS%\\\\Zoll\\\\%TENANT%\\\\HR", InvoiceFolder.Replace("\\", "\\\\", StringComparison.Ordinal), StringComparison.Ordinal);
        json.ShouldContain(InvoiceFolder.Replace("\\", "\\\\", StringComparison.Ordinal));
        File.WriteAllText(tenantFile, json);
        Directory.CreateDirectory(OutputFolder);
    }

    private string OutputFolder => Path.Combine(_root, "xml");

    private string InvoiceFolder => Path.Combine(_root, "invoices");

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

        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();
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
        // The sample with a non-EU origin marked as preferential has the status "prüfen" (a warning) once packages and load carriers are given.
        string[] given = ["--date", "2026-03-10", "--packages", "3", "--load-carriers", "1"];
        (await Run(Pdf("non-eu-origin"), given)).ShouldBe(ExitCodes.ValidationErrors);

        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();
        _out.ToString().ShouldContain("[Warnung]");
        _error.ToString().ShouldContain("--accept-warnings");

        (await Run(Pdf("non-eu-origin"), [.. given, "--accept-warnings"])).ShouldBe(ExitCodes.Ok);

        Directory.GetFiles(OutputFolder).ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData("--exit-customs-office", "DE004055")]
    [InlineData("--packages", "3")]
    [InlineData("--load-carriers", "1")]
    public async Task OneManualEntryDoesNotCoverTheOthers(string option, string value)
    {
        (await Run(Pdf("unknown-destination"), "--date", "2026-03-10", option, value)).ShouldBe(ExitCodes.ValidationErrors);

        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();
        _error.ToString().ShouldContain("Nicht exportiert");
    }

    [Fact]
    public async Task MalformedManualExitCustomsOfficeIsReportedOnTheDeclaration()
    {
        (await Run(Pdf("unknown-destination"), "--date", "2026-03-10", "--exit-customs-office", "12", "--packages", "3", "--load-carriers", "1")).ShouldBe(ExitCodes.ValidationErrors);

        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();
        _out.ToString().ShouldContain("EXP003");
    }

    [Fact]
    public async Task ManualEntriesCoverWhatTheLastInvoiceOfAConsolidatedShipmentLacks()
    {
        (await Run(Pdf("consolidated-two-invoices"), "--date", "2026-03-10", "--packages", "5", "--load-carriers", "2")).ShouldBe(ExitCodes.Ok);

        Directory.GetFiles(OutputFolder).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task FreightGivenByHandThatAgreesWithThePrintedFreightIsAccepted()
    {
        // The sample prints a freight row of 85,00 that counts towards the invoice value.
        (await Run(Pdf("freight-item"), "--date", "2026-03-10", "--freight", "85")).ShouldBe(ExitCodes.Ok);

        Directory.GetFiles(OutputFolder).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task FreightGivenByHandThatDiffersFromThePrintedFreightStopsTheExport()
    {
        (await Run(Pdf("freight-item"), "--date", "2026-03-10", "--freight", "100")).ShouldBe(ExitCodes.ValidationErrors);

        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();
        _out.ToString().ShouldContain("INV046");
    }

    [Fact]
    public async Task FreightGivenByHandCountsTowardsTheInvoiceValueLikeAPrintedFreightRow()
    {
        // The sample without a freight row adds up to its printed total; a freight of 100 on top is a difference that is reported.
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10", "--freight", "100")).ShouldBe(ExitCodes.ValidationErrors);

        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();
        _out.ToString().ShouldContain("INV026");
    }

    [Fact]
    public async Task NetMassGivenByHandThatDiffersFromThePrintedNetMassStopsTheExport()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10", "--net-mass", "1=0.5")).ShouldBe(ExitCodes.ValidationErrors);

        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();
        _out.ToString().ShouldContain("INV047");
    }

    [Fact]
    public async Task NetMassGivenByHandForAPositionThatDoesNotExistStopsTheExport()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10", "--net-mass", "99=1")).ShouldBe(ExitCodes.ValidationErrors);

        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();
        _out.ToString().ShouldContain("INV048");
    }

    [Theory]
    [InlineData("5")]
    [InlineData("=3")]
    [InlineData("5=0")]
    [InlineData("5=abc")]
    [InlineData("/5=3")]
    public async Task MalformedNetMassIsAUsageError(string entry)
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10", "--net-mass", entry)).ShouldBe(ExitCodes.Usage);

        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();
        _error.ToString().ShouldContain("Eigenmasse");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task BlankPreferenceTextIsAUsageError(string text)
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10", "--preference-text", text)).ShouldBe(ExitCodes.Usage);

        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();
        _error.ToString().ShouldContain("Präferenzerklärung");
    }

    [Fact]
    public async Task PreferenceTextGivenByHandIsAccepted()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10", "--preference-text", "Der Ausführer der Waren erklärt, dass diese Waren präferenzbegünstigt sind.")).ShouldBe(ExitCodes.Ok);

        _error.ToString().ShouldBeEmpty();
        Directory.GetFiles(OutputFolder).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task FreightGivenByHandCannotBeAssignedToSeveralDeclarations()
    {
        var tenantFile = Path.Combine(_config, "tenants", "MUSTER", "tenant.json");
        var json = await File.ReadAllTextAsync(tenantFile, TestContext.Current.CancellationToken);
        json.ShouldContain("OneDeclaration\"");
        await File.WriteAllTextAsync(tenantFile, json.Replace("OneDeclaration\"", "OneDeclarationPerInvoice\"", StringComparison.Ordinal), TestContext.Current.CancellationToken);

        (await Run(Pdf("consolidated-two-invoices"), "--date", "2026-03-10", "--packages", "5", "--load-carriers", "2", "--freight", "10")).ShouldBe(ExitCodes.ValidationErrors);

        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();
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

        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();
        _out.ToString().ShouldContain("PRES001");
    }

    [Fact]
    public async Task DateWithoutWorkingDayIsAWarningThatNeedsToBeAccepted()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-14")).ShouldBe(ExitCodes.ValidationErrors);

        _out.ToString().ShouldContain("[Warnung] PRES002");
        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-14", "--accept-warnings")).ShouldBe(ExitCodes.Ok);

        Directory.GetFiles(OutputFolder).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task InvalidDateIsAUsageError()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "10.03.2026")).ShouldBe(ExitCodes.Usage);

        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();
        _error.ToString().ShouldContain("ungültig");
    }

    // A typing error in the settings or a share that is offline: a folder made here would never be read by the customs software.
    [Fact]
    public async Task AMissingImportFolderStopsTheExportAndIsNotCreated()
    {
        Directory.Delete(OutputFolder);

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10", "--accept-warnings")).ShouldBe(ExitCodes.ValidationErrors);

        _out.ToString().ShouldContain("[Fehler] EXP024");
        Directory.Exists(OutputFolder).ShouldBeFalse();
        Directory.Exists(InvoiceFolder).ShouldBeFalse();
        File.Exists(LogFile).ShouldBeFalse();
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

    private string LogFile => Path.Combine(_config, "tenants", "MUSTER", "data", "export-log.jsonl");

    [Fact]
    public async Task EveryExportIsEnteredInTheExportLogAndTheItemsAreRemembered()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);

        var lines = await File.ReadAllLinesAsync(LogFile, TestContext.Current.CancellationToken);
        lines.Length.ShouldBe(2);
        using var begun = System.Text.Json.JsonDocument.Parse(lines[0]);
        using var entry = System.Text.Json.JsonDocument.Parse(lines[1]);
        var root = entry.RootElement;

        // The export is entered as begun before the files are published, and as published afterwards, under one identifier.
        begun.RootElement.GetProperty("status").GetString().ShouldBe("started");
        root.GetProperty("status").GetString().ShouldBe("published");
        root.GetProperty("operationId").GetString().ShouldNotBeNullOrWhiteSpace();
        begun.RootElement.GetProperty("operationId").GetString().ShouldBe(root.GetProperty("operationId").GetString());
        begun.RootElement.GetProperty("fileName").GetString().ShouldBe(root.GetProperty("fileName").GetString());
        root.GetProperty("invoiceNumbers").GetArrayLength().ShouldBe(1);
        root.GetProperty("fileName").GetString().ShouldBe(Path.GetFileName(Directory.GetFiles(OutputFolder).ShouldHaveSingleItem()));
        DateTimeOffset.Parse(root.GetProperty("timestamp").GetString()!, System.Globalization.CultureInfo.InvariantCulture).ToUniversalTime().ShouldBe(_now);
        root.GetProperty("user").GetString().ShouldNotBeNullOrWhiteSpace();
        root.GetProperty("machine").GetString().ShouldNotBeNullOrWhiteSpace();
        root.GetProperty("acceptedWarnings").GetArrayLength().ShouldBe(0);
        File.Exists(Path.Combine(_config, "tenants", "MUSTER", "data", "item-customs-data.json")).ShouldBeTrue();
        _out.ToString().ShouldContain("Artikelgedächtnis");
    }

    [Fact]
    public async Task InvoiceThatWasExportedBeforeIsAWarningThatNeedsToBeAccepted()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);
        _now = _now.AddMinutes(5);

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.ValidationErrors);

        _out.ToString().ShouldContain("[Warnung] EXP013");
        _error.ToString().ShouldContain("--accept-warnings");
        Directory.GetFiles(OutputFolder).ShouldHaveSingleItem();
        File.ReadAllLines(LogFile).Length.ShouldBe(2);

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10", "--accept-warnings")).ShouldBe(ExitCodes.Ok);

        Directory.GetFiles(OutputFolder).Length.ShouldBe(2);
        var lines = PublishedLines();
        lines.Length.ShouldBe(2);
        lines[1].ShouldContain("\"acceptedWarnings\":[\"EXP013\"]");
        using var entry = System.Text.Json.JsonDocument.Parse(lines[1]);
        var warning = entry.RootElement.GetProperty("acceptedWarningDetails").EnumerateArray().ShouldHaveSingleItem();
        var number = entry.RootElement.GetProperty("invoiceNumbers")[0].GetString()!;
        warning.GetProperty("invoiceNumbers").EnumerateArray().Select(item => item.GetString()).ShouldBe([number]);
        warning.GetProperty("text").GetString()!.ShouldContain(number);
        lines[0].ShouldNotContain("acceptedWarningDetails");
    }

    [Fact]
    public async Task UnreadableExportLogStopsTheExport()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(LogFile)!);
        await File.WriteAllTextAsync(LogFile, "not json\nalso not json\n", TestContext.Current.CancellationToken);

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.ValidationErrors);

        _error.ToString().ShouldContain("Exportprotokoll");
        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();
    }

    [Fact]
    public async Task AnExportLogThatIsTooLargeStopsTheExportAndTheClearing()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(LogFile)!);
        await using (var archive = File.Create(Path.Combine(Path.GetDirectoryName(LogFile)!, "export-log.20260101000000.jsonl")))
        {
            archive.SetLength((32L * 1024 * 1024) + 1);
        }

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10", "--accept-warnings")).ShouldBe(ExitCodes.ValidationErrors);
        _error.ToString().ShouldContain("ist zu groß");
        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();

        _error.GetStringBuilder().Clear();
        (await Resolve("--invoice", "900101-11012027", "--not-imported")).ShouldBe(ExitCodes.ValidationErrors);
        _error.ToString().ShouldContain("ist zu groß");
    }

    [Fact]
    public async Task DamagedLastLineOfTheExportLogIsAWarningNotAStop()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);
        await File.AppendAllTextAsync(LogFile, "{\"timestamp\":\"20", TestContext.Current.CancellationToken);
        _now = _now.AddMinutes(5);
        _out.GetStringBuilder().Clear();
        _error.GetStringBuilder().Clear();

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.ValidationErrors);

        _out.ToString().ShouldContain("[Warnung] EXP018");
        _out.ToString().ShouldContain("EXP013");
        _error.ToString().ShouldContain("--accept-warnings");

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10", "--accept-warnings")).ShouldBe(ExitCodes.Ok);

        // The damaged line was saved aside and cut off: the new export follows the first one directly.
        File.ReadAllLines(LogFile).Length.ShouldBe(4);
        var lines = PublishedLines();
        lines.Length.ShouldBe(2);
        lines[1].ShouldContain("\"acceptedWarnings\":[\"EXP013\",\"EXP018\"]");
        Directory.GetFiles(Path.GetDirectoryName(LogFile)!, "export-log.damaged-*.txt").ShouldHaveSingleItem();

        // Export C: the log is valid again, so the third export is not blocked by it (only by the duplicate warning EXP013).
        _now = _now.AddMinutes(5);
        _out.GetStringBuilder().Clear();
        _error.GetStringBuilder().Clear();
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.ValidationErrors);
        _out.ToString().ShouldNotContain("EXP018");
        _out.ToString().ShouldContain("EXP013");
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10", "--accept-warnings")).ShouldBe(ExitCodes.Ok);
        PublishedLines().Length.ShouldBe(3);
    }

    [Fact]
    public async Task ARateDayThatIsNotADateIsAUsageError()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10", "--rate-day", "10.03.2026")).ShouldBe(ExitCodes.Usage);

        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();
    }

    [Fact]
    public async Task ExitCustomsOfficeTypedInForANewCountryIsRememberedForThatCountry()
    {
        (await Run(Pdf("unknown-destination"), "--date", "2026-03-10", "--exit-customs-office", "DE004055", "--packages", "3", "--load-carriers", "1")).ShouldBe(ExitCodes.Ok);

        _out.ToString().ShouldContain("Ausgangszollstelle für");
        var tenantFile = await File.ReadAllTextAsync(Path.Combine(_config, "tenants", "MUSTER", "tenant.json"), TestContext.Current.CancellationToken);
        tenantFile.ShouldContain("DE004055");

        // The next invoice for the same country needs no entry of the office any more (the other manual entries stay necessary).
        _now = _now.AddMinutes(5);
        (await Run(Pdf("unknown-destination"), "--date", "2026-03-10", "--packages", "3", "--load-carriers", "1", "--accept-warnings")).ShouldBe(ExitCodes.Ok);
    }

    [Fact]
    public async Task ExitCustomsOfficeOfACountryWithSettingsIsNotChangedByAOneTimeEntry()
    {
        var tenantPath = Path.Combine(_config, "tenants", "MUSTER", "tenant.json");
        var before = await File.ReadAllTextAsync(tenantPath, TestContext.Current.CancellationToken);

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10", "--exit-customs-office", "DE004055")).ShouldBe(ExitCodes.Ok);

        (await File.ReadAllTextAsync(tenantPath, TestContext.Current.CancellationToken)).ShouldBe(before);
        _out.ToString().ShouldNotContain("Ausgangszollstelle für");
    }

    [Fact]
    public async Task ExportWritesTheCorrectedInvoiceWithTheDeclarationAndNamesItInTheLog()
    {
        var sample = Pdf("unknown-destination");

        (await Run(sample, "--date", "2026-03-10", "--exit-customs-office", "DE004055", "--packages", "3", "--load-carriers", "1")).ShouldBe(ExitCodes.Ok);

        var corrected = Directory.GetFiles(InvoiceFolder, "*.pdf").ShouldHaveSingleItem();
        Path.GetFileName(corrected).ShouldBe("900601-18012027_HR.pdf");
        _out.ToString().ShouldContain(corrected);
        var original = await File.ReadAllBytesAsync(sample, TestContext.Current.CancellationToken);
        var written = await File.ReadAllBytesAsync(corrected, TestContext.Current.CancellationToken);

        // The correction is an incremental update: the original bytes stay in front of it.
        written.Length.ShouldBeGreaterThan(original.Length);
        written.AsSpan(0, original.Length).SequenceEqual(original).ShouldBeTrue();
        var published = PublishedLines().ShouldHaveSingleItem();
        published.ShouldContain("\"invoiceFileName\":\"900601-18012027_HR.pdf\"");
        published.ShouldContain("\"archiveFileName\":\"900601-18012027_HR.xml\"");
        Directory.GetFiles(OutputFolder).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task ABlockedExportWritesNeitherTheDeclarationNorTheInvoice()
    {
        (await Run(Pdf("eu-destination"), "--date", "2026-03-10")).ShouldBe(ExitCodes.ValidationErrors);

        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();
        Directory.Exists(InvoiceFolder).ShouldBeFalse();
    }

    [Fact]
    public async Task WithoutRoomForTheInvoiceNothingIsWrittenAtAll()
    {
        var tenantFile = Path.Combine(_config, "tenants", "MUSTER", "tenant.json");
        var json = await File.ReadAllTextAsync(tenantFile, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(tenantFile, json.Replace(InvoiceFolder.Replace("\\", "\\\\", StringComparison.Ordinal), "relative-folder", StringComparison.Ordinal), TestContext.Current.CancellationToken);

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.ValidationErrors);

        _error.ToString().ShouldContain("Ausgabeordner");
        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();

        // The export was entered as begun and, since nothing was published, as rolled back: it is not open and not exported.
        File.ReadAllLines(LogFile).Select(Status).ShouldBe(["started", "rolledBack"]);
    }

    [Fact]
    public async Task AnInvoiceThatIsExportedAgainKeepsTheEarlierCorrectedFile()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);
        _now = _now.AddMinutes(5);
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10", "--accept-warnings")).ShouldBe(ExitCodes.Ok);

        // The copy of the declaration file always carries the name of its invoice file, also the second time.
        Directory.GetFiles(InvoiceFolder).Select(Path.GetFileName).Order(StringComparer.Ordinal)
            .ShouldBe(["900101-11012027_HR.pdf", "900101-11012027_HR.xml", "900101-11012027_HR_2.pdf", "900101-11012027_HR_2.xml"]);
    }

    [Fact]
    public async Task TheDeclarationFileIsArchivedBesideTheInvoiceWithTheSameNameAndTheEndingXml()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);

        var archived = Path.Combine(InvoiceFolder, "900101-11012027_HR.xml");
        File.Exists(archived).ShouldBeTrue();
        var declaration = Directory.GetFiles(OutputFolder).ShouldHaveSingleItem();
        (await File.ReadAllBytesAsync(archived, TestContext.Current.CancellationToken))
            .ShouldBe(await File.ReadAllBytesAsync(declaration, TestContext.Current.CancellationToken));
        _out.ToString().ShouldContain(archived);
    }

    [Fact]
    public async Task TheLogNamesTheFoldersOfTheCorrectedInvoiceAndTheArchiveCopy()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);

        using var document = System.Text.Json.JsonDocument.Parse(File.ReadAllLines(LogFile)[0]);
        document.RootElement.GetProperty("invoiceFolder").GetString().ShouldBe(InvoiceFolder);
        // Without a folder of its own the archive copy goes to the invoice folder.
        document.RootElement.GetProperty("archiveFolder").GetString().ShouldBe(InvoiceFolder);
    }

    [Fact]
    public async Task TheLogNamesTheArchiveFolderOfTheTenantWhenThereIsOne()
    {
        var archive = Path.Combine(_root, "archive");
        var tenantFile = Path.Combine(_config, "tenants", "MUSTER", "tenant.json");
        var json = await File.ReadAllTextAsync(tenantFile, TestContext.Current.CancellationToken);
        const string Name = "\"invoiceFileName\": \"{InvoiceNo}_HR\"";
        await File.WriteAllTextAsync(tenantFile, json.Replace(Name, Name + ", \"xmlArchive\": \"" + archive.Replace("\\", "\\\\", StringComparison.Ordinal) + "\"", StringComparison.Ordinal), TestContext.Current.CancellationToken);

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);

        using var document = System.Text.Json.JsonDocument.Parse(File.ReadAllLines(LogFile)[0]);
        document.RootElement.GetProperty("invoiceFolder").GetString().ShouldBe(InvoiceFolder);
        document.RootElement.GetProperty("archiveFolder").GetString().ShouldBe(archive);
    }

    [Fact]
    public async Task AnArchiveFolderOfTheTenantTakesTheCopiesInsteadOfTheInvoiceFolder()
    {
        var archive = Path.Combine(_root, "archive");
        var tenantFile = Path.Combine(_config, "tenants", "MUSTER", "tenant.json");
        var json = await File.ReadAllTextAsync(tenantFile, TestContext.Current.CancellationToken);
        const string Name = "\"invoiceFileName\": \"{InvoiceNo}_HR\"";
        json.ShouldContain(Name);
        await File.WriteAllTextAsync(tenantFile, json.Replace(Name, Name + ", \"xmlArchive\": \"" + archive.Replace("\\", "\\\\", StringComparison.Ordinal) + "\"", StringComparison.Ordinal), TestContext.Current.CancellationToken);

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);

        Path.GetFileName(Directory.GetFiles(InvoiceFolder).ShouldHaveSingleItem()).ShouldBe("900101-11012027_HR.pdf");
        Path.GetFileName(Directory.GetFiles(archive).ShouldHaveSingleItem()).ShouldBe("900101-11012027_HR.xml");
    }

    [Fact]
    public async Task ArchiveCopiesInTheOutputFolderStopTheExport()
    {
        var tenantFile = Path.Combine(_config, "tenants", "MUSTER", "tenant.json");
        var json = await File.ReadAllTextAsync(tenantFile, TestContext.Current.CancellationToken);
        const string Name = "\"invoiceFileName\": \"{InvoiceNo}_HR\"";
        var same = OutputFolder + Path.DirectorySeparatorChar;
        await File.WriteAllTextAsync(tenantFile, json.Replace(Name, Name + ", \"xmlArchive\": \"" + same.Replace("\\", "\\\\", StringComparison.Ordinal) + "\"", StringComparison.Ordinal), TestContext.Current.CancellationToken);

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10", "--accept-warnings")).ShouldBe(ExitCodes.ValidationErrors);

        // Z-ATLAS would import the copy as a second declaration.
        _out.ToString().ShouldContain("[Fehler] EXP023");
        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();
        File.Exists(LogFile).ShouldBeFalse();
    }

    [Fact]
    public async Task ABlockedExportArchivesNothing()
    {
        (await Run(Pdf("eu-destination"), "--date", "2026-03-10")).ShouldBe(ExitCodes.ValidationErrors);

        Directory.Exists(InvoiceFolder).ShouldBeFalse();
    }

    [Fact]
    public async Task ADocumentWithoutAMarkerTextOfTheTenantIsOnlyExportedOnPurpose()
    {
        var tenantFile = Path.Combine(_config, "tenants", "MUSTER", "tenant.json");
        var settings = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(tenantFile))!;
        settings["markerTexts"] = new System.Text.Json.Nodes.JsonArray("Andere Möbel GmbH");
        File.WriteAllText(tenantFile, settings.ToJsonString());

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.ValidationErrors);

        _out.ToString().ShouldContain("[Warnung] INV049");
        Directory.GetFiles(OutputFolder).ShouldBeEmpty();

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10", "--accept-warnings")).ShouldBe(ExitCodes.Ok);
        File.ReadAllLines(LogFile)[^1].ShouldContain("\"acceptedWarnings\":[\"INV049\"]");
    }

    [Fact]
    public async Task AConsolidatedDocumentIsCorrectedOnceAndNamedAfterItsFirstInvoice()
    {
        (await Run(Pdf("consolidated-two-invoices"), "--date", "2026-03-10", "--packages", "5", "--load-carriers", "2")).ShouldBe(ExitCodes.Ok);

        Path.GetFileName(Directory.GetFiles(InvoiceFolder, "*.pdf").ShouldHaveSingleItem()).ShouldBe("900201-12012027_HR.pdf");
    }

    [Fact]
    public async Task AnExportThatBeganAndNeverEndedStopsTheNextExportOfTheInvoiceEvenWithAcceptedWarnings()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);
        SimulateCrashAfterPublishing();
        _now = _now.AddMinutes(5);

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10", "--accept-warnings")).ShouldBe(ExitCodes.ValidationErrors);

        // The declaration file still waits in the output folder: it is published.
        _out.ToString().ShouldContain("[Fehler] EXP021");
        _out.ToString().ShouldContain("liegt noch im Importordner");
        _out.ToString().ShouldNotContain("EXP013");
        Directory.GetFiles(OutputFolder).ShouldHaveSingleItem();
        File.ReadAllLines(LogFile).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task AnOpenExportWhoseFileWasPickedUpAsksToLookInTheCustomsSoftware()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);
        SimulateCrashAfterPublishing();
        File.Delete(Directory.GetFiles(OutputFolder).ShouldHaveSingleItem());
        _now = _now.AddMinutes(5);

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10", "--accept-warnings")).ShouldBe(ExitCodes.ValidationErrors);

        _out.ToString().ShouldContain("[Fehler] EXP020");
        _out.ToString().ShouldContain("nicht mehr im Importordner");
        Directory.GetFiles(OutputFolder).ShouldBeEmpty();
    }

    [Fact]
    public async Task ResolveListsTheOpenExportsAndClearedAsNotImportedTheInvoiceIsExportedAgainWithAWarning()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);
        SimulateCrashAfterPublishing();
        _now = _now.AddMinutes(5);

        (await Resolve()).ShouldBe(ExitCodes.Ok);
        _out.ToString().ShouldContain("Offen: Rechnung 900101-11012027");
        _out.ToString().ShouldContain("liegt noch im Importordner");

        // The file is taken out of the output folder on purpose (it must not reach the customs software); only then not imported.
        File.Delete(Directory.GetFiles(OutputFolder).ShouldHaveSingleItem());
        (await Resolve("--invoice", "900101-11012027", "--not-imported")).ShouldBe(ExitCodes.Ok);
        File.ReadAllLines(LogFile).Select(Status).ShouldBe(["started", "resolvedNotImported"]);
        _out.GetStringBuilder().Clear();

        (await Resolve()).ShouldBe(ExitCodes.Ok);
        _out.ToString().ShouldContain("Keine offenen Exporte");

        // Not imported: the entry may be a mistake, so the export is warned and only goes on on purpose.
        _now = _now.AddMinutes(5);
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.ValidationErrors);
        _out.ToString().ShouldContain("[Warnung] EXP025");
        _out.ToString().ShouldContain("„Nicht in Z-ATLAS“ eingetragen");
        _out.ToString().ShouldNotContain("EXP013");
        Directory.GetFiles(OutputFolder).ShouldBeEmpty();
        _out.GetStringBuilder().Clear();

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10", "--accept-warnings")).ShouldBe(ExitCodes.Ok);
        File.ReadAllLines(LogFile)[^1].ShouldContain("\"acceptedWarnings\":[\"EXP025\"]");
        _out.GetStringBuilder().Clear();

        // The new export counts: from now on it is the one that is named, not the cleared one.
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.ValidationErrors);
        _out.ToString().ShouldContain("[Warnung] EXP013");
        _out.ToString().ShouldNotContain("EXP025");
    }

    [Fact]
    public async Task NotImportedIsRefusedWhileTheDeclarationFileStillWaitsInTheOutputFolder()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);
        SimulateCrashAfterPublishing();
        _now = _now.AddMinutes(5);

        // Z-ATLAS has not picked the file up yet: "not imported" would allow a second export next to it.
        (await Resolve("--invoice", "900101-11012027", "--not-imported")).ShouldBe(ExitCodes.ValidationErrors);

        _error.ToString().ShouldContain("liegt noch im Importordner");
        File.ReadAllLines(LogFile).Select(Status).ShouldBe(["started"]);
        Directory.GetFiles(OutputFolder).ShouldHaveSingleItem();
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10", "--accept-warnings")).ShouldBe(ExitCodes.ValidationErrors);
        _out.ToString().ShouldContain("[Fehler] EXP021");
        Directory.GetFiles(OutputFolder).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task TheLogNamesTheFolderTheFileWasWrittenTo()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);

        File.ReadAllLines(LogFile).ShouldAllBe(line => line.Contains("\"declarationFolder\"", StringComparison.Ordinal));
        using var document = System.Text.Json.JsonDocument.Parse(File.ReadAllLines(LogFile)[0]);
        document.RootElement.GetProperty("declarationFolder").GetString().ShouldBe(OutputFolder);
    }

    [Fact]
    public async Task NotImportedIsRefusedWhileTheOutputFolderCannotBeReached()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);
        SimulateCrashAfterPublishing();
        _now = _now.AddMinutes(5);
        var away = OutputFolder + "_offline";
        Directory.Move(OutputFolder, away);

        // The share is offline: the file may well be waiting there, so nothing is entered.
        (await Resolve("--invoice", "900101-11012027", "--not-imported")).ShouldBe(ExitCodes.ValidationErrors);

        _error.ToString().ShouldContain("nicht erreichbar");
        File.ReadAllLines(LogFile).Select(Status).ShouldBe(["started"]);
        _out.GetStringBuilder().Clear();
        (await Resolve()).ShouldBe(ExitCodes.Ok);
        _out.ToString().ShouldContain("unbekannt");
        _out.GetStringBuilder().Clear();
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10", "--accept-warnings")).ShouldBe(ExitCodes.ValidationErrors);
        _out.ToString().ShouldContain("[Fehler] EXP022");

        // Reachable again, the file is still there: still refused for the right reason.
        Directory.Move(away, OutputFolder);
        (await Resolve("--invoice", "900101-11012027", "--not-imported")).ShouldBe(ExitCodes.ValidationErrors);
        _error.ToString().ShouldContain("liegt noch im Importordner");
    }

    [Fact]
    public async Task NotImportedLooksInTheFolderOfTheExportNotInTheFolderConfiguredToday()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);
        SimulateCrashAfterPublishing();
        _now = _now.AddMinutes(5);

        // The output folder of the tenant is changed afterwards: the file waits in the old one.
        var tenantFile = Path.Combine(_config, "tenants", "MUSTER", "tenant.json");
        var elsewhere = Path.Combine(_root, "elsewhere");
        Directory.CreateDirectory(elsewhere);
        File.WriteAllText(tenantFile, File.ReadAllText(tenantFile).Replace(OutputFolder.Replace("\\", "\\\\", StringComparison.Ordinal), elsewhere.Replace("\\", "\\\\", StringComparison.Ordinal), StringComparison.Ordinal));

        (await Resolve("--invoice", "900101-11012027", "--not-imported")).ShouldBe(ExitCodes.ValidationErrors);

        _error.ToString().ShouldContain("liegt noch im Importordner");
    }

    [Fact]
    public async Task NotImportedIsRefusedForALocalFolderOfAnotherComputer()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);
        SimulateCrashAfterPublishing();
        _now = _now.AddMinutes(5);
        Directory.GetFiles(OutputFolder).ToList().ForEach(File.Delete);
        var lines = File.ReadAllLines(LogFile);
        File.WriteAllLines(LogFile, lines.Select(line => System.Text.RegularExpressions.Regex.Replace(line, "\"machine\":\"[^\"]*\"", "\"machine\":\"PC-ANDERS\"")));

        // The same path on another computer is another folder: the file may wait there.
        (await Resolve("--invoice", "900101-11012027", "--not-imported")).ShouldBe(ExitCodes.ValidationErrors);
        _error.ToString().ShouldContain("anderen Arbeitsplatzes");

        File.WriteAllLines(LogFile, lines);
        (await Resolve("--invoice", "900101-11012027", "--not-imported")).ShouldBe(ExitCodes.Ok);
    }

    [Fact]
    public async Task ALogLineWithoutAFolderChecksTheFolderConfiguredToday()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);
        SimulateCrashAfterPublishing();
        _now = _now.AddMinutes(5);
        var lines = File.ReadAllLines(LogFile);
        File.WriteAllLines(LogFile, lines.Select(line => System.Text.RegularExpressions.Regex.Replace(line, "\"declarationFolder\":\"(?:[^\"\\\\]|\\\\.)*\",?", string.Empty)));

        (await Resolve("--invoice", "900101-11012027", "--not-imported")).ShouldBe(ExitCodes.ValidationErrors);

        _error.ToString().ShouldContain("liegt noch im Importordner");
    }

    [Fact]
    public async Task ImportedCanBeEnteredWhileTheFileStillWaits()
    {
        // The customs software will pick the file up; entering it as imported allows no second export (EXP013 warns).
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);
        SimulateCrashAfterPublishing();

        (await Resolve("--invoice", "900101-11012027", "--imported")).ShouldBe(ExitCodes.Ok);

        File.ReadAllLines(LogFile).Select(Status).ShouldBe(["started", "resolvedImported"]);
    }

    [Fact]
    public async Task ClearedAsImportedTheInvoiceCountsAsExported()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);
        SimulateCrashAfterPublishing();
        _now = _now.AddMinutes(5);

        (await Resolve("--invoice", "900101-11012027", "--imported")).ShouldBe(ExitCodes.Ok);

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.ValidationErrors);
        _out.ToString().ShouldContain("[Warnung] EXP013");
        _out.ToString().ShouldNotContain("EXP020");
    }

    [Fact]
    public async Task ResolveWithoutAnOpenExportOrWithoutAClearAnswerIsRefused()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);

        (await Resolve("--invoice", "900101-11012027", "--imported")).ShouldBe(ExitCodes.ValidationErrors);
        _error.ToString().ShouldContain("keinen offenen Export");
        (await Resolve("--invoice", "900101-11012027")).ShouldBe(ExitCodes.Usage);
        (await Resolve("--invoice", "900101-11012027", "--imported", "--not-imported")).ShouldBe(ExitCodes.Usage);
        (await Resolve("--imported")).ShouldBe(ExitCodes.Usage);
        PublishedLines().ShouldHaveSingleItem();
    }

    [Fact]
    public async Task ALearningFailureIsANoteAndTheExportIsComplete()
    {
        // The item memory cannot be written (a folder stands where its file belongs): the export is complete all the same, nothing is left open.
        Directory.CreateDirectory(Path.Combine(_config, "tenants", "MUSTER", "data", "item-customs-data.json"));

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);

        Directory.GetFiles(OutputFolder).ShouldHaveSingleItem();
        _error.ToString().ShouldContain("„Artikelgedächtnis“ konnte nicht gespeichert werden");
        _error.ToString().ShouldNotContain("NICHT wiederholen");
        PublishedLines().ShouldHaveSingleItem();
    }

    // What a crash, a power failure or a log that cannot be written after publishing leaves: the line "started" without its end.
    private void SimulateCrashAfterPublishing()
    {
        var lines = File.ReadAllLines(LogFile);
        Status(lines[^1]).ShouldBe("published");
        File.WriteAllLines(LogFile, lines[..^1]);
        _out.GetStringBuilder().Clear();
        _error.GetStringBuilder().Clear();
    }

    private string[] PublishedLines() => [.. File.ReadAllLines(LogFile).Where(line => Status(line) == "published")];

    private static string? Status(string line)
    {
        using var document = System.Text.Json.JsonDocument.Parse(line);
        return document.RootElement.GetProperty("status").GetString();
    }

    private Task<int> Resolve(params string[] options) =>
        CliApplication.RunAsync(
            ["declaration", "resolve", "--tenant", "MUSTER", .. options, "--config", _config],
            new CliConsole(_out, _error, _ => null, new FixedTimeProvider(_now)),
            CancellationToken.None);

    private static string Pdf(string sample) => Path.Combine(AppContext.BaseDirectory, "samples", "invoices", sample + ".pdf");

    private Task<int> Run(string pdf, params string[] options) =>
        CliApplication.RunAsync(
            ["declaration", "export", pdf, "--tenant", "MUSTER", .. options, "--config", _config],
            new CliConsole(_out, _error, _ => null, new FixedTimeProvider(_now)),
            CancellationToken.None);
}
