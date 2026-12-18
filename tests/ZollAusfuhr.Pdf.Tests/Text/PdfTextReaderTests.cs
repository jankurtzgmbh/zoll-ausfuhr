using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Pdf.Text;

namespace ZollAusfuhr.Pdf.Tests.Text;

public sealed class PdfTextReaderTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("zollausfuhr-pdf-").FullName;

    public static TheoryData<string> Samples =>
        [.. Directory.GetFiles(SampleFolder, "*.pdf").Select(file => Path.GetFileName(file)!).Order(StringComparer.Ordinal)];

    private static string SampleFolder => Path.Combine(AppContext.BaseDirectory, "samples", "invoices");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void AllSampleInvoicesAreAvailable()
    {
        Samples.Count.ShouldBe(8);
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public async Task EverySampleInvoiceIsReadWithTitleOnTheFirstPage(string file)
    {
        var text = await ReadSample(file);

        text.Pages.ShouldNotBeEmpty();
        text.Pages.Select(page => page.Number).ShouldBe(Enumerable.Range(1, text.Pages.Count));
        text.Pages[0].Lines.ShouldContain(line => line.Text.StartsWith("Handelsrechnung 900", StringComparison.Ordinal));
    }

    [Fact]
    public async Task PageSizeAndLinePositionsAreMeasuredFromTheUpperLeftCorner()
    {
        var page = (await ReadSample("standard-single-invoice.pdf")).Pages[0];

        page.Width.ShouldBe(595);
        page.Height.ShouldBe(842);
        var title = page.Lines.Single(line => line.Text == "Handelsrechnung 900101-11012027 (nur für Zollzwecke)");
        title.Top.ShouldBe(70, 0.01);
        title.Words[0].Left.ShouldBe(40, 0.01);
        title.Words[0].FontSize.ShouldBe(13, 0.01);
        page.Lines.Select(line => line.Top).ShouldBeInOrder();
    }

    [Fact]
    public async Task ItemRowIsOneLineWithColumnsFromLeftToRight()
    {
        var page = (await ReadSample("standard-single-invoice.pdf")).Pages[0];

        var row = page.Lines.Single(line => line.Text.StartsWith("1 100101 ", StringComparison.Ordinal));

        row.Text.ShouldBe("1 100101 Wandregal MUSTER, 60 x 9 x 16 cm 32,00 EUR Pro 1 12 Stk 384,00 EUR 94036090");
        row.Words[0].Left.ShouldBe(40, 0.01);
        row.Words[1].Left.ShouldBe(70, 0.01);
        row.Words[^1].Right.ShouldBe(560, 0.01);
    }

    [Fact]
    public async Task TotalsAndStatementShareLinesButKeepTheirColumns()
    {
        var page = (await ReadSample("standard-single-invoice.pdf")).Pages[0];

        var line = page.Lines.Single(l => l.Text.StartsWith("Sendungsgewicht brutto:", StringComparison.Ordinal));

        line.Text.ShouldStartWith("Sendungsgewicht brutto: 83,40 kg The exporter of the products");
        line.Words.Single(word => word.Text == "The").Left.ShouldBe(300, 0.01);
    }

    [Fact]
    public async Task LongItemNumberAndDescriptionStayIntact()
    {
        var page = (await ReadSample("long-item-number.pdf")).Pages[0];

        var row = page.Lines.Single(line => line.Text.StartsWith("1 100101-000123-XL ", StringComparison.Ordinal));

        row.Text.ShouldStartWith("1 100101-000123-XL Wandregal MUSTER, 60 x 9 x 16 cm 32,00 EUR");
        var number = row.Words[1];
        var description = row.Words[2];
        number.Right.ShouldBeGreaterThan(description.Left);
    }

    [Fact]
    public async Task ConsolidatedShipmentHasOneTitlePerInvoice()
    {
        var text = await ReadSample("consolidated-two-invoices.pdf");

        text.Pages.SelectMany(page => page.Lines)
            .Where(line => line.Text.StartsWith("Handelsrechnung ", StringComparison.Ordinal))
            .Select(line => line.Words[1].Text)
            .ShouldBe(["900201-12012027", "900202-12012027"]);
    }

    [Fact]
    public async Task MissingFileIsReported()
    {
        var error = await ReadError(Path.Combine(_folder, "fehlt.pdf"));

        error.Kind.ShouldBe(ErrorKind.NotFound);
        error.MessageKey.ShouldBe(DocumentMessageKeys.NotFound);
        error.Arguments.ShouldBe(["fehlt.pdf"]);
    }

    [Fact]
    public async Task FileAboveTheSizeLimitIsNotRead()
    {
        var error = await ReadError(Sample("many-items.pdf"), new PdfReaderOptions { MaxFileBytes = 1000 });

        error.Kind.ShouldBe(ErrorKind.TooLarge);
        error.MessageKey.ShouldBe(DocumentMessageKeys.TooLarge);
        error.Arguments.ShouldBe(["many-items.pdf", 1L]);
    }

    [Fact]
    public async Task DocumentAboveThePageLimitIsNotRead()
    {
        var error = await ReadError(Sample("consolidated-two-invoices.pdf"), new PdfReaderOptions { MaxPages = 1 });

        error.Kind.ShouldBe(ErrorKind.TooLarge);
        error.MessageKey.ShouldBe(DocumentMessageKeys.TooManyPages);
        error.Arguments.ShouldBe(["consolidated-two-invoices.pdf", 2, 1]);
    }

    [Fact]
    public async Task PasswordProtectedDocumentIsReported()
    {
        var error = await ReadError(Path.Combine(AppContext.BaseDirectory, "TestData", "password-protected.pdf"));

        error.Kind.ShouldBe(ErrorKind.Unsupported);
        error.MessageKey.ShouldBe(DocumentMessageKeys.Protected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Dies ist keine PDF-Datei.")]
    [InlineData("%PDF-1.7\n1 0 obj\n<< /Type /Catalog >>\nendobj\ntrailer\n<< /Root 1 0 R >>\n%%EOF")]
    public async Task FileThatIsNotAPdfDocumentIsReportedAsDamaged(string content)
    {
        var path = Path.Combine(_folder, "kaputt.pdf");
        await File.WriteAllTextAsync(path, content, TestContext.Current.CancellationToken);

        var error = await ReadError(path);

        error.Kind.ShouldBe(ErrorKind.Invalid);
        error.MessageKey.ShouldBe(DocumentMessageKeys.Damaged);
        error.Arguments.ShouldBe(["kaputt.pdf"]);
        error.Detail.ShouldNotBeNullOrEmpty();
    }

    [Theory]
    [InlineData(0.1)]
    [InlineData(0.35)]
    [InlineData(0.5)]
    [InlineData(0.8)]
    [InlineData(0.97)]
    public async Task TruncatedDocumentNeverThrows(double share)
    {
        var original = await File.ReadAllBytesAsync(Sample("many-items.pdf"), TestContext.Current.CancellationToken);
        var path = Path.Combine(_folder, "abgeschnitten.pdf");
        await File.WriteAllBytesAsync(path, original[..(int)(original.Length * share)], TestContext.Current.CancellationToken);

        var result = await Reader().ReadAsync(path, TestContext.Current.CancellationToken);

        if (!result.IsSuccess)
        {
            result.Error!.MessageKey.ShouldBe(DocumentMessageKeys.Damaged);
        }
    }

    [Theory]
    [InlineData(3)]
    [InlineData(17)]
    [InlineData(101)]
    public async Task DocumentWithOverwrittenBytesNeverThrows(int step)
    {
        var bytes = await File.ReadAllBytesAsync(Sample("standard-single-invoice.pdf"), TestContext.Current.CancellationToken);
        for (var i = 20; i < bytes.Length; i += step)
        {
            bytes[i] = (byte)(i % 251);
        }

        var path = Path.Combine(_folder, "ueberschrieben.pdf");
        await File.WriteAllBytesAsync(path, bytes, TestContext.Current.CancellationToken);

        var result = await Reader().ReadAsync(path, TestContext.Current.CancellationToken);

        if (!result.IsSuccess)
        {
            result.Error!.MessageKey.ShouldBe(DocumentMessageKeys.Damaged);
        }
    }

    [Fact]
    public async Task ReadingThatExceedsTheTimeLimitIsReported()
    {
        var error = await ReadError(Sample("many-items.pdf"), new PdfReaderOptions { Timeout = TimeSpan.Zero });

        error.MessageKey.ShouldBe(DocumentMessageKeys.Timeout);
        error.Arguments.ShouldBe(["many-items.pdf", 0L]);
    }

    [Fact]
    public async Task CancelledReadThrowsInsteadOfReturningAnError()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => Reader().ReadAsync(Sample("many-items.pdf"), cancelled.Token));
    }

    private static PdfTextReader Reader(PdfReaderOptions? options = null) =>
        new(options ?? new PdfReaderOptions(), TimeProvider.System);

    private static string Sample(string file) => Path.Combine(SampleFolder, file);

    private static async Task<DocumentText> ReadSample(string file)
    {
        var result = await Reader().ReadAsync(Sample(file), TestContext.Current.CancellationToken);
        result.Error.ShouldBeNull();
        return result.Value;
    }

    private static async Task<OperationError> ReadError(string path, PdfReaderOptions? options = null)
    {
        var result = await Reader(options).ReadAsync(path, TestContext.Current.CancellationToken);
        result.IsSuccess.ShouldBeFalse();
        return result.Error!;
    }
}
