using Shouldly;
using Xunit;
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
        var entries = await Log().ReadAsync(Muster, CancellationToken.None);

        entries.IsSuccess.ShouldBeTrue();
        entries.Value.ShouldBeEmpty();
    }

    [Fact]
    public async Task EntriesAreAppendedOnePerLineAndReadBackInOrder()
    {
        var log = Log();
        var first = Entry("R-1", "Müller");
        var second = Entry("R-2", "Schmidt") with { AcceptedWarnings = ["EXP013"] };

        (await log.AppendAsync(Muster, first, CancellationToken.None)).IsSuccess.ShouldBeTrue();
        (await log.AppendAsync(Muster, second, CancellationToken.None)).IsSuccess.ShouldBeTrue();

        var lines = await File.ReadAllLinesAsync(LogPath, TestContext.Current.CancellationToken);
        lines.Length.ShouldBe(2);
        lines[0].ShouldContain("Müller");
        var read = (await log.ReadAsync(Muster, CancellationToken.None)).Value;
        read.Select(entry => entry.InvoiceNumbers.Single()).ShouldBe(["R-1", "R-2"]);
        read[1].AcceptedWarnings.ShouldBe(["EXP013"]);
        read[0].Timestamp.ShouldBe(first.Timestamp);
        read[0].Value.ShouldBe(first.Value);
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
        var read = (await log.ReadAsync(Muster, CancellationToken.None)).Value;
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
        var read = (await log.ReadAsync(Muster, CancellationToken.None)).Value;
        read[0].EmbeddedFonts.ShouldBeEmpty();
        read[1].EmbeddedFonts.ShouldBe(["Arial-BoldMT (installed)", "NotoSans-Regular (bundled)"]);
    }

    [Fact]
    public async Task DamagedLineIsReportedWithItsNumberAndNothingIsGuessed()
    {
        var log = Log();
        await log.AppendAsync(Muster, Entry("R-1", "Müller"), CancellationToken.None);
        await File.AppendAllTextAsync(LogPath, "{\"timestamp\":\n", TestContext.Current.CancellationToken);

        var read = await log.ReadAsync(Muster, CancellationToken.None);

        read.IsSuccess.ShouldBeFalse();
        read.Error!.Arguments.ShouldContain(2);
    }

    [Fact]
    public async Task LineWithAnUnknownPropertyIsRefused()
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(LogPath)!);
        await File.WriteAllTextAsync(LogPath, "{\"surprise\":1}\n", TestContext.Current.CancellationToken);

        (await Log().ReadAsync(Muster, CancellationToken.None)).IsSuccess.ShouldBeFalse();
    }

    [Fact]
    public async Task LogAboveTheSizeLimitIsRefused()
    {
        var log = new JsonExportLog(Stores.Options(_folder) with { MaxFileBytes = 1 });
        await log.AppendAsync(Muster, Entry("R-1", "Müller"), CancellationToken.None);

        (await log.ReadAsync(Muster, CancellationToken.None)).IsSuccess.ShouldBeFalse();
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
