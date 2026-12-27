using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Composition;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.Export;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Currency;
using ZollAusfuhr.Domain.Declarations;
using ZollAusfuhr.Domain.ValueObjects;
using ZollAusfuhr.Tools.SampleInvoiceGenerator;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

/// <summary>
/// The batch export with the real services on many made-up documents: items and exit customs offices that come back, a cut-off time and a
/// change of month in the middle of the batch, and files that are damaged, too large or incomplete.
/// </summary>
public sealed class SampleBatchExportTests : IDisposable
{
    private const string Tenant = "MUSTER";

    private readonly string root = Path.Combine(Path.GetTempPath(), "zollausfuhr-tests", Guid.NewGuid().ToString("N"));
    private readonly MovableClock clock = new(new DateTime(2027, 3, 10, 9, 0, 0));
    private readonly MonthlyRates rates = new();
    private readonly ServiceProvider services;

    public SampleBatchExportTests()
    {
        var config = Path.Combine(root, "config");
        var source = Path.Combine(AppContext.BaseDirectory, "samples", "config");
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(config, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);

            // The sample layout reads euros only; the tests of the exchange rate need francs as well.
            File.WriteAllText(target, File.ReadAllText(file)
                .Replace("EUR|€", "EUR|CHF|€", StringComparison.Ordinal)
                .Replace("%DOCUMENTS%\\\\Zoll\\\\%TENANT%\\\\XML", Json(OutputFolder), StringComparison.Ordinal)
                .Replace("%DOCUMENTS%\\\\Zoll\\\\%TENANT%\\\\HR", Json(Path.Combine(root, "invoices")), StringComparison.Ordinal));
        }
        // The folder Z-ATLAS reads has to exist; the export never creates it.
        Directory.CreateDirectory(OutputFolder);

        services = new ServiceCollection()
            .AddZollAusfuhr(config)
            .AddSingleton<TimeProvider>(clock)
            .AddSingleton<IExchangeRateProvider>(rates)
            .BuildServiceProvider();
    }

    private string OutputFolder => Path.Combine(root, "xml");

    public void Dispose()
    {
        services.Dispose();
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public async Task TwentyDocumentsWithTheSameItemsAndOfficesAreAllExportedAsReviewed()
    {
        var documents = Enumerable.Range(1, 20).Select(number => Document(number, Invoice(number))).ToList();
        var batch = await LoadedAsync(documents);
        batch.Items.ShouldAllBe(item => item.Decision == BatchDecision.Export);

        await ReleaseAsync(batch);

        batch.Items.ShouldAllBe(item => item.End == BatchEnd.Created);
        DeclarationFiles().Count.ShouldBe(20);
    }

    // The item memory knows a commodity code, and a document further up in the batch prints another one for the same item. The memory only
    // ever proposes: a document that prints none stays blocked, and nothing learned during the batch is written into a document unseen.
    [Fact]
    public async Task AnItemLearnedInTheMiddleOfTheBatchIsProposedAndNeverFilledIn()
    {
        await ExportAloneAsync(Document(0, Invoice(0)));
        var documents = Enumerable.Range(1, 20).Select(number => Document(
            number,
            number == 5 ? Invoice(number, line => line.ItemNumber == "100101" ? line with { HsCode = "94036010" } : line)
            : number % 5 == 0 ? Invoice(number, line => line.ItemNumber == "100101" ? line with { HsCode = string.Empty, Origin = string.Empty } : line)
            : Invoice(number))).ToList();
        var batch = await LoadedAsync(documents);
        foreach (var item in batch.Items)
        {
            batch.SetWarningsSeen(item.Document.EntryId, true);
        }

        await ReleaseAsync(batch);

        int[] withoutCode = [10, 15, 20];
        batch.Items.Where(item => withoutCode.Contains(item.Document.EntryId)).ShouldAllBe(item => item.End == BatchEnd.Skipped);
        batch.Items.Where(item => !withoutCode.Contains(item.Document.EntryId)).ShouldAllBe(item => item.End == BatchEnd.Created);
        DeclarationFiles().Count.ShouldBe(1 + 17);
        var again = await Exporter().ReviewAsync(Tenant, documents[9].Path, ManualInput.None, null, TestContext.Current.CancellationToken);
        again.IsBlocked.ShouldBeTrue();
        again.Findings.ShouldContain(finding => finding.Code == "INV017");
    }

    // A country without an office: the first document with an office typed in teaches it to the settings; the later documents keep their own.
    [Fact]
    public async Task ExitOfficesTypedInForSeveralDocumentsStayWithTheirDocument()
    {
        var offices = new[] { "DE004055", "SE060340" };
        var documents = Enumerable.Range(1, 6).Select(number => Document(
            number,
            Invoice(number) with { Importer = ["Sakura Living K.K.", "1-2-3 Mihon", "JP-100-0001 Tokyo"] },
            manual: new ManualInput { ExitCustomsOffice = offices[number % 2] })).ToList();
        var batch = await LoadedAsync(documents);
        foreach (var item in batch.Items)
        {
            batch.SetWarningsSeen(item.Document.EntryId, true);
        }

        await ReleaseAsync(batch);

        foreach (var item in batch.Items)
        {
            item.End.ShouldBe(BatchEnd.Created, $"{item.Document.FileName}: {batch.Rows[item.Document.EntryId - 1].Reason}");
            var xml = await File.ReadAllTextAsync(item.Result!.Files[^1].Path, TestContext.Current.CancellationToken);
            xml.ShouldContain(offices[item.Document.EntryId % 2]);
        }
    }

    // Loaded at 11:20, released at 11:40: the date fixed for the batch stays, although a new proposal would be a day later.
    [Fact]
    public async Task ACutOffTimeInTheMiddleOfTheBatchKeepsOneDateForAll()
    {
        clock.Set(new DateTime(2027, 3, 10, 11, 20, 0));
        var date = await ProposedDateAsync();
        var batch = await LoadedAsync([.. Enumerable.Range(1, 3).Select(number => Document(number, Invoice(number)))], date);

        clock.Set(new DateTime(2027, 3, 10, 11, 40, 0));
        (await ProposedDateAsync()).ShouldBeGreaterThan(date);
        await ReleaseAsync(batch);

        batch.Items.ShouldAllBe(item => item.End == BatchEnd.Created);
        batch.Items.ShouldAllBe(item => item.Review!.PresentationDate == date);
        (await LoggedDaysAsync()).ShouldBe([date]);
    }

    // Goods presented in April, batch started in March and finished in April: every value is converted with the April rate.
    [Fact]
    public async Task AChangeOfMonthInTheMiddleOfTheBatchKeepsTheRateOfTheMonthOfPresentation()
    {
        clock.Set(new DateTime(2027, 3, 31, 11, 40, 0));
        var date = await ProposedDateAsync();
        date.Month.ShouldBe(4);
        var batch = await LoadedAsync([.. Enumerable.Range(1, 3).Select(number => Document(number, Invoice(number), "CHF"))], date);
        foreach (var item in batch.Items)
        {
            batch.SetWarningsSeen(item.Document.EntryId, true);
        }

        clock.Set(new DateTime(2027, 4, 1, 0, 5, 0));
        await ReleaseAsync(batch);

        batch.Items.ShouldAllBe(item => item.End == BatchEnd.Created);
        rates.AskedFor.ShouldNotBeEmpty();
        rates.AskedFor.ShouldAllBe(day => day.Month == 4);
        var log = await LogAsync();
        log.ShouldAllBe(entry => entry.RateDay == date);
        log.SelectMany(entry => entry.Rates).ShouldAllBe(rate => rate.ValidFrom == new DateOnly(2027, 4, 1) && rate.UnitsPerEuro == 0.94m);
    }

    // The dialog stayed open until the day of the presentation was over: nothing is written with a date in the past.
    [Fact]
    public async Task ABatchReleasedAfterThePresentationDayWritesNothing()
    {
        var date = await ProposedDateAsync();
        var batch = await LoadedAsync([.. Enumerable.Range(1, 3).Select(number => Document(number, Invoice(number)))], date);

        clock.Set(date.AddDays(1).ToDateTime(new TimeOnly(8, 0)));
        await ReleaseAsync(batch);

        batch.Items.ShouldAllBe(item => item.End != BatchEnd.Created);
        DeclarationFiles().ShouldBeEmpty();
    }

    [Fact]
    public async Task DamagedOversizedAndIncompleteFilesSayWhyAndTheOthersAreExported()
    {
        var documents = Enumerable.Range(1, 8).Select(number => Document(number, Invoice(number))).ToList();
        var whole = await File.ReadAllBytesAsync(documents[1].Path, TestContext.Current.CancellationToken);
        await File.WriteAllBytesAsync(documents[1].Path, whole[..(whole.Length / 2)], TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(documents[3].Path, "kein PDF", TestContext.Current.CancellationToken);
        await File.WriteAllBytesAsync(documents[5].Path, [], TestContext.Current.CancellationToken);
        await using (var large = File.OpenWrite(documents[6].Path))
        {
            large.SetLength((20 * 1024 * 1024) + 1);
        }

        var damaged = new[] { 2, 4, 6, 7 };

        // As the list checks them: unreadable with a reason.
        var list = new DocumentList(new InvoiceDocumentChecker(services.GetRequiredService<InvoiceCheckService>(), services.GetRequiredService<MessageCatalog>()), Tenant);
        list.Add(documents.Select(document => document.Path));
        await list.CheckPendingAsync(TestContext.Current.CancellationToken);
        foreach (var entry in list.Entries)
        {
            var broken = damaged.Contains(entry.Id + 1);
            (entry.Status == DocumentStatus.Unreadable).ShouldBe(broken, entry.FileName);
            if (broken)
            {
                entry.Check!.ReadProblem.ShouldNotBeNullOrWhiteSpace(entry.FileName);
            }
        }

        // And when a file got damaged after it was listed as ready.
        var batch = await LoadedAsync(documents);
        await ReleaseAsync(batch);

        batch.Items.Where(item => damaged.Contains(item.Document.EntryId)).ShouldAllBe(item => item.End == BatchEnd.Skipped);
        batch.Items.Where(item => !damaged.Contains(item.Document.EntryId)).ShouldAllBe(item => item.End == BatchEnd.Created);
        damaged.ShouldAllBe(id => batch.Rows[id - 1].Reason.Length > 0);
        DeclarationFiles().Count.ShouldBe(4);
    }

    [Fact]
    public async Task AFileDamagedBetweenReviewAndReleaseIsNotExportedAndTheOthersAre()
    {
        var documents = Enumerable.Range(1, 3).Select(number => Document(number, Invoice(number))).ToList();
        var batch = await LoadedAsync(documents);

        await File.WriteAllTextAsync(documents[1].Path, "kein PDF", TestContext.Current.CancellationToken);
        await ReleaseAsync(batch);

        batch.Items.Select(item => item.End).ShouldBe([BatchEnd.Created, BatchEnd.NotCreated, BatchEnd.Created]);
        batch.Rows[1].Reason.ShouldNotBeNullOrWhiteSpace();
    }

    private static string Json(string path) => path.Replace("\\", "\\\\", StringComparison.Ordinal);

    // The one-invoice sample with its own numbers, so that the documents of a batch are different invoices.
    private static SampleInvoice Invoice(int number, Func<SampleLine, SampleLine>? change = null)
    {
        var sample = SampleCatalog.Documents.Single(document => document.Name == "standard-single-invoice").Invoices[0];
        return sample with
        {
            Number = $"9009{number:00}-11012027",
            DeliveryNote = $"LIA9009{number:00}",
            Lines = change is null ? sample.Lines : [.. sample.Lines.Select(change)],
        };
    }

    private BatchDocument Document(int id, SampleInvoice invoice, string currency = "EUR", ManualInput? manual = null)
    {
        var sample = SampleCatalog.Documents.Single(document => document.Name == "standard-single-invoice");
        var path = Path.Combine(root, "in", $"dokument-{id:00}.pdf");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, InvoiceRenderer.Render(sample with { Invoices = [invoice], Currency = currency }));
        return new BatchDocument(id, Path.GetFileName(path), path, manual ?? ManualInput.None, DocumentStatus.Ready);
    }

    private DocumentExporter Exporter() => new(services.GetRequiredService<DeclarationExportService>(), services.GetRequiredService<MessageCatalog>());

    private async Task<BatchExportPresenter> LoadedAsync(IReadOnlyList<BatchDocument> documents, DateOnly? date = null)
    {
        var batch = new BatchExportPresenter(Exporter(), Tenant, documents, date ?? await ProposedDateAsync());
        await batch.LoadAsync(null, TestContext.Current.CancellationToken);
        return batch;
    }

    // One second per document: the time of the export is part of the file name.
    private Task ReleaseAsync(BatchExportPresenter batch) => batch.ReleaseAsync(_ => clock.Advance(TimeSpan.FromSeconds(1)), TestContext.Current.CancellationToken);

    private async Task ExportAloneAsync(BatchDocument document)
    {
        var result = await Exporter().ExportAsync(Tenant, document.Path, document.Manual, null, null, TestContext.Current.CancellationToken);
        result.Kind.ShouldBe(ExportResultKind.Created, string.Join(" ", result.Details));
        clock.Advance(TimeSpan.FromSeconds(1));
    }

    private async Task<DateOnly> ProposedDateAsync()
    {
        var dates = new PresentationDates(
            services.GetRequiredService<ITenantRepository>(), services.GetRequiredService<Application.Presentation.PresentationDateService>(), services.GetRequiredService<MessageCatalog>());
        return (await dates.ProposeAsync(Tenant, TestContext.Current.CancellationToken)).Date.ShouldNotBeNull();
    }

    private async Task<IReadOnlyList<ExportLogEntry>> LogAsync() =>
        (await services.GetRequiredService<IExportLog>().ReadAsync(TenantId.TryCreate(Tenant).Value, TestContext.Current.CancellationToken)).Value.Entries;

    private async Task<IReadOnlyList<DateOnly>> LoggedDaysAsync()
    {
        var days = new HashSet<DateOnly>();
        foreach (var file in DeclarationFiles())
        {
            var text = Encoding.UTF8.GetString(await File.ReadAllBytesAsync(file, TestContext.Current.CancellationToken));
            var match = System.Text.RegularExpressions.Regex.Match(text, "<ja10GestAnfang>(\\d{8})\\d{6}</ja10GestAnfang>");
            match.Success.ShouldBeTrue(text);
            days.Add(DateOnly.ParseExact(match.Groups[1].Value, "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture));
        }

        return [.. days];
    }

    private List<string> DeclarationFiles() =>
        Directory.Exists(OutputFolder) ? [.. Directory.EnumerateFiles(OutputFolder, "*.xml")] : [];

    private sealed class MovableClock(DateTime berlin) : TimeProvider
    {
        private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
        private DateTimeOffset now = At(berlin);

        public override TimeZoneInfo LocalTimeZone => Berlin;

        public override DateTimeOffset GetUtcNow() => now;

        public void Set(DateTime local) => now = At(local);

        public void Advance(TimeSpan by) => now += by;

        private static DateTimeOffset At(DateTime local) => new DateTimeOffset(local, Berlin.GetUtcOffset(local)).ToUniversalTime();
    }

    // One rate per month, so that the month that was used shows in the value.
    private sealed class MonthlyRates : IExchangeRateProvider
    {
        public List<DateOnly> AskedFor { get; } = [];

        public Task<Result<IReadOnlyList<ExchangeRate>>> GetRatesAsync(DateOnly day, CancellationToken cancellationToken)
        {
            lock (AskedFor)
            {
                AskedFor.Add(day);
            }

            var from = new DateOnly(day.Year, day.Month, 1);
            IReadOnlyList<ExchangeRate> found = [new("CHF", 0.90m + (day.Month / 100m), from, from.AddMonths(1).AddDays(-1))];
            return Task.FromResult(Result.Ok(found));
        }
    }
}
