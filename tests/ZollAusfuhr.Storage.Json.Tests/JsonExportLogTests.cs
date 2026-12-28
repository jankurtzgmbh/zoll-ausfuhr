using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Declarations;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Storage.Json.Tests;

public sealed class JsonExportLogTests : IDisposable
{
    private static readonly TenantId Muster = TenantId.TryCreate("MUSTER").Value;
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private string LogPath => System.IO.Path.Combine(_folder.Path, "tenants", "MUSTER", "data", "export-log.jsonl");

    [Fact]
    public async Task MissingLogIsEmpty()
    {
        Directory.CreateDirectory(System.IO.Path.Combine(_folder.Path, "tenants", "MUSTER"));

        var entries = await Log().ReadAsync(Muster, CancellationToken.None);

        entries.IsSuccess.ShouldBeTrue();
        entries.Value.Entries.ShouldBeEmpty();
    }

    // A share that is offline must not look like a tenant without exports: an invoice declared before would pass.
    [Fact]
    public async Task ALogWhoseFolderCannotBeReachedIsAnErrorNotAnEmptyLog()
    {
        var log = Log();
        (await log.AppendAsync(Muster, Entry("R-1", "Müller"), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        var tenants = System.IO.Path.Combine(_folder.Path, "tenants");
        Directory.Move(tenants, tenants + "_offline");

        (await log.ReadAsync(Muster, CancellationToken.None)).Error!.MessageKey.ShouldBe(StorageMessageKeys.Failure);

        Directory.Move(tenants + "_offline", tenants);
        (await log.ReadAsync(Muster, CancellationToken.None)).Value.Entries.Count.ShouldBe(1);
    }

    [Fact]
    public async Task EntriesAreAppendedOnePerLineAndReadBackInOrder()
    {
        var log = Log();
        var first = Entry("R-1", "Müller");
        var second = Entry("R-2", "Schmidt") with { AcceptedWarnings = ["EXP013"], AcceptedWarningDetails = [new ExportLogWarning("EXP013", ["R-2"], "Rechnung R-2 wurde schon exportiert.")] };

        (await log.AppendAsync(Muster, first, CancellationToken.None)).IsSuccess.ShouldBeTrue();
        (await log.AppendAsync(Muster, second, CancellationToken.None)).IsSuccess.ShouldBeTrue();

        var lines = await File.ReadAllLinesAsync(LogPath, TestContext.Current.CancellationToken);
        lines.Length.ShouldBe(2);
        lines[0].ShouldContain("Müller");
        var read = (await log.ReadAsync(Muster, CancellationToken.None)).Value.Entries;
        read.Select(entry => entry.InvoiceNumbers.Single()).ShouldBe(["R-1", "R-2"]);
        read[1].AcceptedWarnings.ShouldBe(["EXP013"]);
        read[0].AcceptedWarningDetails.ShouldBeEmpty();
        var warning = read[1].AcceptedWarningDetails.ShouldHaveSingleItem();
        (warning.Code, warning.InvoiceNumbers.Single(), warning.Text).ShouldBe(("EXP013", "R-2", "Rechnung R-2 wurde schon exportiert."));
        read[0].Timestamp.ShouldBe(first.Timestamp);
        read[0].Value.ShouldBe(first.Value);
    }

    [Fact]
    public async Task StateAndExportIdentifierAreKeptAndLinesWithoutThemArePublished()
    {
        var log = Log();
        await log.AppendAsync(Muster, Entry("R-1", "Müller") with { Status = ExportLogStatus.Started, OperationId = "op1" }, CancellationToken.None);
        await log.AppendAsync(Muster, Entry("R-1", "Müller") with { Status = ExportLogStatus.ResolvedNotImported, OperationId = "op1" }, CancellationToken.None);
        await File.AppendAllTextAsync(LogPath, File.ReadAllLines(LogPath)[0].Replace(",\"status\":\"started\",\"operationId\":\"op1\"", string.Empty, StringComparison.Ordinal) + "\n", TestContext.Current.CancellationToken);

        var lines = await File.ReadAllLinesAsync(LogPath, TestContext.Current.CancellationToken);
        lines[0].ShouldContain("\"status\":\"started\"");
        lines[1].ShouldContain("\"status\":\"resolvedNotImported\"");
        lines[2].ShouldNotContain("status");
        var read = (await log.ReadAsync(Muster, CancellationToken.None)).Value.Entries;
        read.Select(entry => entry.Status).ShouldBe([ExportLogStatus.Started, ExportLogStatus.ResolvedNotImported, ExportLogStatus.Published]);
        read.Select(entry => entry.OperationId).ShouldBe(["op1", "op1", ""]);
    }

    [Fact]
    public async Task AnUnknownStateIsDamage()
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(LogPath)!);
        var log = Log();
        await log.AppendAsync(Muster, Entry("R-1", "Müller"), CancellationToken.None);
        var line = File.ReadAllLines(LogPath)[0].Replace("\"status\":\"published\"", "\"status\":\"maybe\"", StringComparison.Ordinal);
        await File.WriteAllTextAsync(LogPath, line + "\n" + line + "\n", TestContext.Current.CancellationToken);

        (await log.ReadAsync(Muster, CancellationToken.None)).IsSuccess.ShouldBeFalse();
    }

    [Fact]
    public async Task TheInvoiceFileNameIsKeptAndEntriesWithoutOneStillRead()
    {
        var log = Log();
        await log.AppendAsync(Muster, Entry("R-1", "Müller"), CancellationToken.None);
        await log.AppendAsync(Muster, Entry("R-2", "Schmidt") with { InvoiceFileName = "R-2_HR.pdf" }, CancellationToken.None);

        var lines = await File.ReadAllLinesAsync(LogPath, TestContext.Current.CancellationToken);
        lines[0].ShouldNotContain("invoiceFileName");
        lines[1].ShouldContain("\"invoiceFileName\":\"R-2_HR.pdf\"");
        var read = (await log.ReadAsync(Muster, CancellationToken.None)).Value.Entries;
        read.Select(entry => entry.InvoiceFileName).ShouldBe(["", "R-2_HR.pdf"]);
    }

    [Fact]
    public async Task TheEmbeddedFontsAreKeptAndEntriesWithoutThemStillRead()
    {
        var log = Log();
        await log.AppendAsync(Muster, Entry("R-1", "Müller"), CancellationToken.None);
        await log.AppendAsync(Muster, Entry("R-2", "Schmidt") with { EmbeddedFonts = ["Arial-BoldMT (installed)", "NotoSans-Regular (bundled)"] }, CancellationToken.None);

        var lines = await File.ReadAllLinesAsync(LogPath, TestContext.Current.CancellationToken);
        lines[0].ShouldNotContain("embeddedFonts");
        lines[1].ShouldContain("\"embeddedFonts\":[\"Arial-BoldMT (installed)\",\"NotoSans-Regular (bundled)\"]");
        var read = (await log.ReadAsync(Muster, CancellationToken.None)).Value.Entries;
        read[0].EmbeddedFonts.ShouldBeEmpty();
        read[1].EmbeddedFonts.ShouldBe(["Arial-BoldMT (installed)", "NotoSans-Regular (bundled)"]);
    }

    [Fact]
    public async Task DamagedLineIsReportedWithItsNumberAndNothingIsGuessed()
    {
        var log = Log();
        await log.AppendAsync(Muster, Entry("R-1", "Müller"), CancellationToken.None);
        await File.AppendAllTextAsync(LogPath, "{\"timestamp\":\n", TestContext.Current.CancellationToken);

        // A damaged line followed by a valid one (from an older version or edited by hand) is not repaired: it is reported.
        await File.AppendAllTextAsync(LogPath, (await File.ReadAllLinesAsync(LogPath, TestContext.Current.CancellationToken))[0] + "\n", TestContext.Current.CancellationToken);

        var read = await log.ReadAsync(Muster, CancellationToken.None);

        read.IsSuccess.ShouldBeFalse();
        read.Error!.Arguments.ShouldContain(2);
    }

    [Fact]
    public async Task AFieldOfANewerVersionIsLeftOutAndTheLineStays()
    {
        var log = Log();
        await log.AppendAsync(Muster, Entry("R-1", "Müller"), CancellationToken.None);
        var line = File.ReadAllLines(LogPath)[0].Replace("{\"timestamp\"", "{\"surprise\":1,\"timestamp\"", StringComparison.Ordinal);
        await File.WriteAllTextAsync(LogPath, line + "\n", TestContext.Current.CancellationToken);

        await log.AppendAsync(Muster, Entry("R-2", "Schmidt"), CancellationToken.None);

        var read = (await log.ReadAsync(Muster, CancellationToken.None)).Value;
        read.Problems.ShouldBeEmpty();
        read.Entries.Select(entry => entry.InvoiceNumbers.Single()).ShouldBe(["R-1", "R-2"]);
        File.ReadAllLines(LogPath)[0].ShouldBe(line);
    }

    // The last line may be one of a newer version with a state this version does not know: it is no interrupted write.
    [Fact]
    public async Task ACompleteLineThatIsNotUnderstoodIsAnErrorAndNeverCutOff()
    {
        var log = Log();
        await log.AppendAsync(Muster, Entry("R-1", "Müller"), CancellationToken.None);
        var line = File.ReadAllLines(LogPath)[0].Replace("\"status\":\"published\"", "\"status\":\"maybe\"", StringComparison.Ordinal);
        await File.WriteAllTextAsync(LogPath, line + "\n", TestContext.Current.CancellationToken);

        var read = await log.ReadAsync(Muster, CancellationToken.None);
        read.Error!.MessageKey.ShouldBe(StorageMessageKeys.LineNotUnderstood);
        read.Error.Arguments.ShouldContain(1);

        await log.AppendAsync(Muster, Entry("R-2", "Schmidt"), CancellationToken.None);
        File.ReadAllLines(LogPath)[0].ShouldBe(line);
        Directory.GetFiles(System.IO.Path.GetDirectoryName(LogPath)!, "export-log.damaged-*").ShouldBeEmpty();
    }

    [Fact]
    public async Task DamagedLastLineIsLeftOutAndNamedNotAnError()
    {
        var log = Log();
        await log.AppendAsync(Muster, Entry("R-1", "Müller"), CancellationToken.None);
        await File.AppendAllTextAsync(LogPath, "{\"timestamp\":\"2026", TestContext.Current.CancellationToken);

        var read = (await log.ReadAsync(Muster, CancellationToken.None)).Value;

        read.Entries.Select(entry => entry.InvoiceNumbers.Single()).ShouldBe(["R-1"]);
        read.Problems.Count.ShouldBe(1);
        read.Problems[0].ShouldContain("Zeile 2");
    }

    [Fact]
    public async Task ADamagedLastLineIsSavedAsideAndCutOffBeforeTheNextEntry()
    {
        var log = Log();
        await log.AppendAsync(Muster, Entry("R-1", "Müller"), CancellationToken.None);
        await File.AppendAllTextAsync(LogPath, "{\"timestamp\":\"2026", TestContext.Current.CancellationToken);

        await log.AppendAsync(Muster, Entry("R-2", "Schmidt"), CancellationToken.None);

        var lines = await File.ReadAllLinesAsync(LogPath, TestContext.Current.CancellationToken);
        lines.Length.ShouldBe(2);
        lines[1].ShouldContain("R-2");
        var aside = Directory.GetFiles(System.IO.Path.GetDirectoryName(LogPath)!, "export-log.damaged-*.txt").ShouldHaveSingleItem();
        (await File.ReadAllTextAsync(aside, TestContext.Current.CancellationToken)).ShouldBe("{\"timestamp\":\"2026");
    }

    // The line break is the last byte that is written: with it the line was complete once and may have been a published export.
    [Theory]
    [InlineData("kaputt\n")]
    [InlineData("kaputt\n\n")]
    [InlineData("kaputt\r\n")]
    [InlineData("kaputt\r")]
    public async Task ADamagedLastLineWithItsLineBreakIsRealDamageAndNeverRemoved(string damaged)
    {
        var log = Log();
        await log.AppendAsync(Muster, Entry("R-1", "Müller"), CancellationToken.None);
        await File.AppendAllTextAsync(LogPath, damaged, TestContext.Current.CancellationToken);

        var read = await log.ReadAsync(Muster, CancellationToken.None);
        read.Error!.MessageKey.ShouldBe(StorageMessageKeys.InvalidContentAtLine);
        read.Error.Arguments.ShouldContain(2);

        await log.AppendAsync(Muster, Entry("R-2", "Schmidt"), CancellationToken.None);

        (await File.ReadAllTextAsync(LogPath, TestContext.Current.CancellationToken)).ShouldContain("kaputt");
        (await log.ReadAsync(Muster, CancellationToken.None)).IsSuccess.ShouldBeFalse();
        Directory.GetFiles(System.IO.Path.GetDirectoryName(LogPath)!, "export-log.damaged-*").ShouldBeEmpty();
    }

    // An editor that writes lone carriage returns: only the interrupted line is cut off, not the valid ones before it.
    [Fact]
    public async Task ACarriageReturnEndsALineForTheRepairAsWell()
    {
        var log = Log();
        await log.AppendAsync(Muster, Entry("R-1", "Müller"), CancellationToken.None);
        await log.AppendAsync(Muster, Entry("R-2", "Müller"), CancellationToken.None);
        var text = (await File.ReadAllTextAsync(LogPath, TestContext.Current.CancellationToken)).Replace('\n', '\r');
        await File.WriteAllTextAsync(LogPath, text + "{\"timestamp\":\"2026", TestContext.Current.CancellationToken);

        (await log.AppendAsync(Muster, Entry("R-3", "Schmidt"), CancellationToken.None)).IsSuccess.ShouldBeTrue();

        var read = (await log.ReadAsync(Muster, CancellationToken.None)).Value;
        read.Problems.ShouldBeEmpty();
        read.Entries.Select(entry => entry.InvoiceNumbers.Single()).ShouldBe(["R-1", "R-2", "R-3"]);
    }

    // Read as it is, the first two would never be found for an invoice, and the third would turn an open export into a published one.
    [Theory]
    [InlineData("\"invoiceNumbers\":[\"R-1\"]", "\"invoiceNumbers\":[]")]
    [InlineData("\"invoiceNumbers\":[\"R-1\"]", "\"invoiceNumbers\":[\" \"]")]
    [InlineData("\"status\":\"started\",", "")]
    public async Task AnEntryWithoutInvoiceOrWithoutTheStateOfItsExportIsAnError(string text, string changed)
    {
        var log = Log();
        await log.AppendAsync(Muster, Entry("R-1", "Müller") with { Status = ExportLogStatus.Started, OperationId = "op1" }, CancellationToken.None);
        var line = await File.ReadAllTextAsync(LogPath, TestContext.Current.CancellationToken);
        line.ShouldContain(text);
        await File.WriteAllTextAsync(LogPath, line.Replace(text, changed, StringComparison.Ordinal), TestContext.Current.CancellationToken);

        (await log.ReadAsync(Muster, CancellationToken.None)).Error!.MessageKey.ShouldBe(StorageMessageKeys.LineNotUnderstood);
    }

    // The history reads without the reservation while another workplace exports and the log is moved to an archive.
    [Fact]
    public async Task ALogMovedToAnArchiveWhileItIsReadIsReadAgain()
    {
        await Log().AppendAsync(Muster, Entry("R-1", "Müller"), CancellationToken.None);
        var listings = 0;
        var log = new JsonExportLog(Stores.Options(_folder))
        {
            AfterListing = () =>
            {
                if (listings++ == 0)
                {
                    File.Move(LogPath, System.IO.Path.Combine(System.IO.Path.GetDirectoryName(LogPath)!, "export-log.20260101000000.jsonl"));
                    Log().AppendAsync(Muster, Entry("R-2", "Schmidt"), CancellationToken.None).GetAwaiter().GetResult();
                }
            },
        };

        var read = (await log.ReadAsync(Muster, CancellationToken.None)).Value;

        read.Entries.Select(entry => entry.InvoiceNumbers.Single()).ShouldBe(["R-1", "R-2"]);
        listings.ShouldBe(2);
    }

    [Fact]
    public async Task ALastLineThatIsValidButLacksItsLineBreakIsKept()
    {
        var log = Log();
        await log.AppendAsync(Muster, Entry("R-1", "Müller"), CancellationToken.None);
        var text = (await File.ReadAllTextAsync(LogPath, TestContext.Current.CancellationToken)).TrimEnd('\n');
        await File.WriteAllTextAsync(LogPath, text, TestContext.Current.CancellationToken);

        await log.AppendAsync(Muster, Entry("R-2", "Schmidt"), CancellationToken.None);

        var read = (await log.ReadAsync(Muster, CancellationToken.None)).Value;
        read.Entries.Select(entry => entry.InvoiceNumbers.Single()).ShouldBe(["R-1", "R-2"]);
        Directory.GetFiles(System.IO.Path.GetDirectoryName(LogPath)!, "export-log.damaged-*").ShouldBeEmpty();
    }

    // The case from the review: export A, a crash while writing, export B (with the warning), then export C must still be able to read the log.
    [Fact]
    public async Task ThreeExportsAfterACrashLeaveALogThatCanStillBeRead()
    {
        var log = Log();
        await log.AppendAsync(Muster, Entry("R-A", "Müller"), CancellationToken.None);
        await File.AppendAllTextAsync(LogPath, "{\"timestamp\":\"2026", TestContext.Current.CancellationToken);
        var beforeB = (await log.ReadAsync(Muster, CancellationToken.None)).Value;
        beforeB.Problems.Count.ShouldBe(1);

        await log.AppendAsync(Muster, Entry("R-B", "Schmidt"), CancellationToken.None);

        var beforeC = await log.ReadAsync(Muster, CancellationToken.None);
        beforeC.IsSuccess.ShouldBeTrue();
        beforeC.Value.Problems.ShouldBeEmpty();
        beforeC.Value.Entries.Select(entry => entry.InvoiceNumbers.Single()).ShouldBe(["R-A", "R-B"]);
        await log.AppendAsync(Muster, Entry("R-C", "Müller"), CancellationToken.None);
        (await log.ReadAsync(Muster, CancellationToken.None)).Value.Entries.Count.ShouldBe(3);
    }

    [Fact]
    public async Task LogAboveTheSizeLimitIsAnErrorNotAShorterLog()
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(LogPath)!);
        await File.WriteAllTextAsync(LogPath, new string('x', 200) + "\n", TestContext.Current.CancellationToken);
        var log = new JsonExportLog(Stores.Options(_folder) with { MaxFileBytes = 1 });

        (await log.ReadAsync(Muster, CancellationToken.None)).Error!.MessageKey.ShouldBe(StorageMessageKeys.TooLarge);
    }

    // Nothing is written to an archive any more: a damaged last line in it would be reported with every export from then on.
    [Fact]
    public async Task ADamagedLastLineIsRepairedBeforeTheLogIsMovedAside()
    {
        var log = new JsonExportLog(Stores.Options(_folder) with { MaxFileBytes = 40 });
        await log.AppendAsync(Muster, Entry("R-1", "Müller"), CancellationToken.None);
        await log.AppendAsync(Muster, Entry("R-2", "Müller"), CancellationToken.None);
        await File.AppendAllTextAsync(LogPath, "{\"timestamp\":\"2026", TestContext.Current.CancellationToken);

        (await log.AppendAsync(Muster, Entry("R-3", "Schmidt"), CancellationToken.None)).IsSuccess.ShouldBeTrue();

        var folder = System.IO.Path.GetDirectoryName(LogPath)!;
        Directory.GetFiles(folder, "export-log.*.jsonl").ShouldNotBeEmpty();
        Directory.GetFiles(folder, "export-log.damaged-*.txt").ShouldHaveSingleItem();
        var read = (await log.ReadAsync(Muster, CancellationToken.None)).Value;
        read.Problems.ShouldBeEmpty();
        read.Entries.Select(entry => entry.InvoiceNumbers.Single()).ShouldBe(["R-1", "R-2", "R-3"]);
    }

    [Fact]
    public async Task ALogThatReachedHalfTheLimitIsMovedAsideAndStillRead()
    {
        var log = new JsonExportLog(Stores.Options(_folder) with { MaxFileBytes = 40 });
        for (var number = 1; number <= 6; number++)
        {
            (await log.AppendAsync(Muster, Entry($"R-{number}", "Müller"), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        }

        var folder = System.IO.Path.GetDirectoryName(LogPath)!;
        Directory.GetFiles(folder, "export-log.*.jsonl").Length.ShouldBeGreaterThan(0);
        var read = (await log.ReadAsync(Muster, CancellationToken.None)).Value;
        read.Problems.ShouldBeEmpty();
        read.Entries.Select(entry => entry.InvoiceNumbers.Single()).ShouldBe(["R-1", "R-2", "R-3", "R-4", "R-5", "R-6"]);
    }

    [Fact]
    public async Task RateAndItsValidityAreKept()
    {
        var log = Log();
        var rate = new ExportLogRate("USD", 1.1234m, new DateOnly(2026, 4, 1), new DateOnly(2026, 4, 30));
        await log.AppendAsync(Muster, Entry("R-1", "Müller") with { RateDay = new DateOnly(2026, 4, 2), Rates = [rate] }, CancellationToken.None);
        await log.AppendAsync(Muster, Entry("R-2", "Müller"), CancellationToken.None);

        var lines = await File.ReadAllLinesAsync(LogPath, TestContext.Current.CancellationToken);
        lines[1].ShouldNotContain("rateDay");
        var read = (await log.ReadAsync(Muster, CancellationToken.None)).Value.Entries;
        read[0].RateDay.ShouldBe(new DateOnly(2026, 4, 2));
        read[0].Rates.ShouldBe([rate]);
        read[1].Rates.ShouldBeEmpty();
    }

    [Fact]
    public async Task OnlyOneExportPerTenantRunsAtATime()
    {
        var log = new JsonExportLog(Stores.Options(_folder) with { LockRetryDelay = TimeSpan.FromMilliseconds(1) });
        var first = await log.ReserveAsync(Muster, CancellationToken.None);
        first.IsSuccess.ShouldBeTrue();

        var second = await log.ReserveAsync(Muster, CancellationToken.None);
        second.IsSuccess.ShouldBeFalse();
        second.Error!.MessageKey.ShouldBe("Export_TenantBusy");

        await first.Value.DisposeAsync();
        var third = await log.ReserveAsync(Muster, CancellationToken.None);
        third.IsSuccess.ShouldBeTrue();
        await third.Value.DisposeAsync();
    }

    private static ExportLogEntry Entry(string invoice, string user) => new()
    {
        Timestamp = new DateTimeOffset(2026, 3, 9, 10, 0, 0, TimeSpan.FromHours(1)),
        User = user,
        Machine = "PC-01",
        ApplicationVersion = "0.1.0",
        InvoiceNumbers = [invoice],
        Destination = "CH",
        Value = 1234.5m,
        Currency = "EUR",
        GrossMassKilograms = 12.3m,
        PreferenceMode = "Eur1",
        FileName = "E_EXP_DAT_x.xml",
    };

    private JsonExportLog Log() => new(Stores.Options(_folder));
}
