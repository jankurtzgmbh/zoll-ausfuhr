using System.Text;
using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Pdf.Text;
using ZollAusfuhr.Pdf.Writing;

namespace ZollAusfuhr.Pdf.Tests.Writing;

public sealed class PdfTextWriterRemovalTests
{
    public static TheoryData<string> Samples =>
        [.. Directory.GetFiles(SampleFolder, "*.pdf").Select(file => Path.GetFileName(file)!).Order(StringComparer.Ordinal)];

    private static string SampleFolder => Path.Combine(AppContext.BaseDirectory, "samples", "invoices");

    private static string TestData => Path.Combine(AppContext.BaseDirectory, "TestData");

    [Theory]
    [MemberData(nameof(Samples))]
    public async Task EveryWordOfTheFirstPageCanBeRemovedAlone(string file)
    {
        var path = Path.Combine(SampleFolder, file);
        var bytes = await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken);
        var page = (await Read(path)).Pages[0];

        foreach (var word in page.Lines.SelectMany(line => line.Words))
        {
            var result = Remove(bytes, Removal(page.Number, word));

            result.IsSuccess.ShouldBeTrue($"{word.Text}: {result.Error?.MessageKey} {result.Error?.Detail}");
        }
    }

    [Fact]
    public async Task RemovedWordsAreGoneAndAllOtherWordsStayInPlace()
    {
        var path = Path.Combine(SampleFolder, "consolidated-two-invoices.pdf");
        var before = await Read(path);
        var removed = before.Pages.SelectMany(page => page.Lines
                .Where(line => line.Text.Contains("kg", StringComparison.Ordinal))
                .SelectMany(line => line.Words.Where(word => word.Text.Any(char.IsAsciiDigit)))
                .Select(word => Removal(page.Number, word)))
            .ToList();
        removed.Select(removal => removal.Page).Distinct().Count().ShouldBe(2);

        var after = await Read(await Corrected(path, removed));

        Words(after).ShouldBe(Words(before, removed));
    }

    [Fact]
    public async Task TheOriginalFileStaysUnchangedInFrontOfTheUpdate()
    {
        var path = Path.Combine(SampleFolder, "standard-single-invoice.pdf");
        var bytes = await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken);
        var word = (await Read(path)).Pages[0].Lines[0].Words[0];

        var corrected = Remove(bytes, Removal(1, word)).Value;

        corrected.AsSpan(0, bytes.Length).SequenceEqual(bytes).ShouldBeTrue();
        var update = Encoding.Latin1.GetString(corrected, bytes.Length, corrected.Length - bytes.Length);
        update.ShouldContain("xref");
        update.ShouldContain("/Prev");
        update.TrimEnd().ShouldEndWith("%%EOF");
    }

    [Fact]
    public async Task FilesWithCrossReferenceStreamsGetACrossReferenceStream()
    {
        var path = Path.Combine(TestData, "object-streams.pdf");
        var before = await Read(path);
        var word = before.Pages[0].Lines[0].Words[0];

        var corrected = await Corrected(path, [Removal(1, word)]);

        var update = Encoding.Latin1.GetString(await File.ReadAllBytesAsync(corrected, TestContext.Current.CancellationToken));
        update[update.LastIndexOf("startxref", StringComparison.Ordinal)..].ShouldNotContain("trailer");
        update.ShouldContain("/XRef");
        Words(await Read(corrected)).Count.ShouldBe(Words(before).Count - 1);
    }

    [Fact]
    public async Task SeveralUpdatesCanFollowOneAnother()
    {
        var path = Path.Combine(SampleFolder, "standard-single-invoice.pdf");
        var words = (await Read(path)).Pages[0].Lines[0].Words;
        var bytes = await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken);

        var once = Remove(bytes, Removal(1, words[0])).Value;
        var twice = Remove(once, Removal(1, words[1]));

        twice.IsSuccess.ShouldBeTrue(twice.Error?.Detail);
    }

    [Theory]
    [InlineData(1, 0, "anders")]
    [InlineData(1, 30, null)]
    [InlineData(9, 0, null)]
    public async Task TextThatDoesNotStandThereIsReportedAndNothingIsWritten(int page, double shift, string? text)
    {
        var path = Path.Combine(SampleFolder, "standard-single-invoice.pdf");
        var word = (await Read(path)).Pages[0].Lines[0].Words[0];
        var removal = new TextRemoval(page, word.Left + shift, word.Right + shift, word.Top, text ?? word.Text);

        var result = Remove(await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken), removal);

        result.Error!.MessageKey.ShouldBe(DocumentMessageKeys.TextNotFound);
    }

    [Fact]
    public async Task AProtectedFileIsReported()
    {
        var bytes = await File.ReadAllBytesAsync(Path.Combine(TestData, "password-protected.pdf"), TestContext.Current.CancellationToken);

        var result = Remove(bytes, new TextRemoval(1, 0, 10, 10, "x"));

        result.Error!.MessageKey.ShouldBe(DocumentMessageKeys.Protected);
    }

    [Fact]
    public void ADamagedFileIsReported()
    {
        var result = Remove(Encoding.ASCII.GetBytes("%PDF-1.7\nnothing"), new TextRemoval(1, 0, 10, 10, "x"));

        result.Error!.MessageKey.ShouldBe(DocumentMessageKeys.NotCorrectable);
    }

    [Fact]
    public void WithoutRemovalsTheFileIsReturnedAsItIs()
    {
        var bytes = Encoding.ASCII.GetBytes("not even a PDF");

        Remove(bytes, []).Value.ShouldBeSameAs(bytes);
    }

    private static TextRemoval Removal(int page, TextWord word) => new(page, word.Left, word.Right, word.Top, word.Text);

    private static bool Is(TextWord word, TextRemoval removal) =>
        word.Text == removal.Text && Math.Abs(word.Left - removal.Left) < 0.01 && Math.Abs(word.Top - removal.Baseline) < 0.01;

    private static List<string> Words(DocumentText text, IReadOnlyList<TextRemoval>? except = null) =>
        [.. text.Pages.SelectMany(page => page.Lines.SelectMany(line => line.Words
            .Where(word => except is null || !except.Any(removal => removal.Page == page.Number && Is(word, removal)))
            .Select(word => $"{page.Number}:{word.Text}@{word.Left:F2}/{word.Top:F2}")))];

    private static ZollAusfuhr.Domain.Common.Result<byte[]> Remove(byte[] bytes, params TextRemoval[] removals) =>
        PdfTextWriter.Write(bytes, removals, [], "test.pdf", new PdfReaderOptions());

    private static async Task<string> Corrected(string path, IReadOnlyList<TextRemoval> removals)
    {
        var result = PdfTextWriter.Write(
            await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken), removals, [], "test.pdf", new PdfReaderOptions());
        result.IsSuccess.ShouldBeTrue(result.Error?.Detail);
        var target = Path.Combine(Directory.CreateTempSubdirectory("zollausfuhr-pdf-").FullName, "corrected.pdf");
        await File.WriteAllBytesAsync(target, result.Value, TestContext.Current.CancellationToken);
        return target;
    }

    private static async Task<DocumentText> Read(string path)
    {
        var text = await new PdfTextReader(new PdfReaderOptions(), TimeProvider.System).ReadAsync(path, TestContext.Current.CancellationToken);
        text.IsSuccess.ShouldBeTrue();
        return text.Value;
    }
}
