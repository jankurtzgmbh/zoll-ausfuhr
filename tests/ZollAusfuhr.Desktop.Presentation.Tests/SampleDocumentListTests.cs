using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Composition;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Entries;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

/// <summary>The list shows the same statuses as <c>invoice check</c> for the eight sample invoices (the command line tests keep its results).</summary>
public sealed class SampleDocumentListTests : IDisposable
{
    private readonly string config = Path.Combine(Path.GetTempPath(), "zollausfuhr-tests", Guid.NewGuid().ToString("N"));
    private readonly ServiceProvider services;

    public SampleDocumentListTests()
    {
        var source = Path.Combine(AppContext.BaseDirectory, "samples", "config");
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(config, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }

        services = new ServiceCollection().AddZollAusfuhr(config).BuildServiceProvider();
    }

    public static TheoryData<string> Samples()
    {
        var data = new TheoryData<string>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "ExpectedCheck"), "*.json").Order(StringComparer.Ordinal))
        {
            data.Add(Path.GetFileNameWithoutExtension(file));
        }

        return data;
    }

    public void Dispose()
    {
        services.Dispose();
        Directory.Delete(config, recursive: true);
    }

    [Fact]
    public void ThereAreEightSampleInvoices() => Samples().Count.ShouldBe(8);

    [Theory]
    [MemberData(nameof(Samples))]
    public async Task TheListShowsTheStatusOfInvoiceCheck(string sample)
    {
        var expected = JsonDocument.Parse(await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "ExpectedCheck", sample + ".json"), TestContext.Current.CancellationToken)).RootElement;
        var list = new DocumentList(
            new InvoiceDocumentChecker(services.GetRequiredService<InvoiceCheckService>(), services.GetRequiredService<MessageCatalog>()), "MUSTER");
        list.Add([Path.Combine(AppContext.BaseDirectory, "samples", "invoices", sample + ".pdf")]);

        await list.CheckPendingAsync(TestContext.Current.CancellationToken);

        var invoices = expected.GetProperty("invoices").EnumerateArray().ToList();
        var issues = expected.GetProperty("issues").EnumerateArray().Select(issue => issue.GetProperty("severity").GetString()).ToList();
        var check = list.Entries.Single().Check!;
        check.ReadProblem.ShouldBeNull();
        check.Invoices.Select(invoice => (invoice.Number, invoice.FirstPage, invoice.Status)).ShouldBe(
            invoices.Select(invoice => (
                invoice.GetProperty("number").GetString()!,
                invoice.GetProperty("firstPage").GetInt32(),
                Map(invoice.GetProperty("status").GetString()!))));
        check.Errors.ShouldBe(issues.Count(severity => severity == "Error"));
        check.Warnings.ShouldBe(issues.Count(severity => severity == "Warning"));
        var worst = check.Invoices.Max(invoice => invoice.Status);
        list.Entries.Single().Status.ShouldBe(check.Errors > 0 ? DocumentStatus.DataMissing : worst, sample);
    }

    [Fact]
    public async Task EntriesByHandMakeUpForWhatTheInvoiceLacksAndTheDocumentIsCheckedAgain()
    {
        // The sample for an unknown destination lacks the exit customs office, the packages and the load carriers (CLI test ManualEntriesCoverWhatAnInvoiceLacks).
        var list = new DocumentList(
            new InvoiceDocumentChecker(services.GetRequiredService<InvoiceCheckService>(), services.GetRequiredService<MessageCatalog>()), "MUSTER");
        list.Add([Path.Combine(AppContext.BaseDirectory, "samples", "invoices", "unknown-destination.pdf")]);
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);
        var before = list.Entries.Single();
        before.Status.ShouldBe(DocumentStatus.DataMissing);
        var hints = before.Check!.Hints.ShouldNotBeNull();
        (hints.PackagesMissing, hints.LoadCarriersMissing, hints.ExitCustomsOfficeMissing).ShouldBe((true, true, true));
        hints.GoodsLocations.ShouldNotBeEmpty();

        list.SetManual(0, new ManualInput { Packages = 3, LoadCarriers = 1, ExitCustomsOffice = "DE004055" });
        before.Status.ShouldBe(DocumentStatus.Queued);
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);

        before.Status.ShouldNotBe(DocumentStatus.DataMissing);
        before.Check!.Errors.ShouldBe(0);
        before.Check.Hints!.PackagesMissing.ShouldBeFalse();
    }

    [Fact]
    public async Task ALoadedFileThatWasReplacedUnderTheSamePathIsCheckedAgainWhenItIsLoadedAgain()
    {
        var path = Path.Combine(config, "rechnung.pdf");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "samples", "invoices", "standard-single-invoice.pdf"), path);
        var list = new DocumentList(
            new InvoiceDocumentChecker(services.GetRequiredService<InvoiceCheckService>(), services.GetRequiredService<MessageCatalog>()), "MUSTER", new TestStamps());
        list.Add([path]);
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);
        var entry = list.Entries.Single();
        entry.Check!.Invoices.Count.ShouldBe(1);

        list.Add([path]).AlreadyListed.ShouldBe(1, "the same file is not checked again");
        entry.Status.ShouldNotBe(DocumentStatus.Queued);

        File.Copy(Path.Combine(AppContext.BaseDirectory, "samples", "invoices", "consolidated-two-invoices.pdf"), path, overwrite: true);
        list.Add([path]).Added.ShouldBe(1);
        entry.Status.ShouldBe(DocumentStatus.Queued);
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);

        list.Entries.Count.ShouldBe(1);
        entry.Check!.Invoices.Count.ShouldBe(2);
    }

    private sealed class TestStamps : IFileStampSource
    {
        public string? StampOf(string path) => File.Exists(path) ? $"{new FileInfo(path).Length}:{File.GetLastWriteTimeUtc(path).Ticks}" : null;
    }

    [Fact]
    public async Task RecheckQueuesTheDocumentAgainAndKeepsWhatWasGivenByHand()
    {
        var list = new DocumentList(
            new InvoiceDocumentChecker(services.GetRequiredService<InvoiceCheckService>(), services.GetRequiredService<MessageCatalog>()), "MUSTER");
        list.Add([Path.Combine(AppContext.BaseDirectory, "samples", "invoices", "unknown-destination.pdf")]);
        list.SetManual(0, new ManualInput { Packages = 3, LoadCarriers = 1, ExitCustomsOffice = "DE004055" });
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);
        var entry = list.Entries.Single();
        entry.Status.ShouldNotBe(DocumentStatus.DataMissing);

        list.Recheck(entry.Id);

        entry.Status.ShouldBe(DocumentStatus.Queued);
        entry.Manual.Packages.ShouldBe(3);
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);
        entry.Check!.Errors.ShouldBe(0);
        list.Recheck(12345);
    }

    [Fact]
    public async Task AllEightSamplesLoadedTogetherAreCheckedAndSummarised()
    {
        var list = new DocumentList(
            new InvoiceDocumentChecker(services.GetRequiredService<InvoiceCheckService>(), services.GetRequiredService<MessageCatalog>()), "MUSTER");
        list.Add(Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "samples", "invoices"), "*.pdf").Order(StringComparer.Ordinal));

        await list.CheckPendingAsync(TestContext.Current.CancellationToken);

        list.State.DocumentCount.ShouldBe(8);
        list.State.Rows.Count(row => row.IsInvoice).ShouldBe(2, "only the consolidated sample has several invoices");
        list.Entries.ShouldAllBe(entry => entry.Check!.ReadProblem == null);
        list.State.Summary.ShouldStartWith("8 Dokumente");
    }

    [Fact]
    public async Task AFileThatIsNoPdfIsReportedAsNotReadableWithAGermanReason()
    {
        var path = Path.Combine(config, "kaputt.pdf");
        await File.WriteAllTextAsync(path, "kein pdf", TestContext.Current.CancellationToken);
        var list = new DocumentList(
            new InvoiceDocumentChecker(services.GetRequiredService<InvoiceCheckService>(), services.GetRequiredService<MessageCatalog>()), "MUSTER");
        list.Add([path]);

        await list.CheckPendingAsync(TestContext.Current.CancellationToken);

        list.State.Rows.Single().StatusText.ShouldBe("✖ nicht lesbar");
        list.Entries.Single().Check!.ReadProblem.ShouldNotBeNullOrWhiteSpace();
    }

    private static DocumentStatus Map(string status) => status switch
    {
        "Ready" => DocumentStatus.Ready,
        "Review" => DocumentStatus.Review,
        _ => DocumentStatus.DataMissing,
    };
}
