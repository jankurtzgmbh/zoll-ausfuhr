using Shouldly;
using Xunit;
using ZollAusfuhr.Pdf.Text;
using ZollAusfuhr.Pdf.Writing;

namespace ZollAusfuhr.Pdf.Tests.Writing;

public sealed class PdfTextMeasurerTests
{
    private static string Sample => Path.Combine(AppContext.BaseDirectory, "samples", "invoices", "standard-single-invoice.pdf");

    [Fact]
    public async Task APrintedWordMeasuresAsWideAsItIsPrinted()
    {
        var text = await new PdfTextReader(new PdfReaderOptions(), TimeProvider.System).ReadAsync(Sample, TestContext.Current.CancellationToken);
        using var measurer = await Open();

        foreach (var word in text.Value.Pages[0].Lines.SelectMany(line => line.Words))
        {
            measurer.Width(1, word.Left, word.Top, word.Text, word.FontSize).ShouldBe(word.Right - word.Left, 0.01, word.Text);
        }
    }

    [Fact]
    public async Task ACharacterThePageDoesNotShowIsMeasuredInTheReplacementFont()
    {
        var text = await new PdfTextReader(new PdfReaderOptions(), TimeProvider.System).ReadAsync(Sample, TestContext.Current.CancellationToken);
        var word = text.Value.Pages[0].Lines[0].Words[0];
        using var measurer = await Open();

        // The page shows no Greek letter, so the whole text is measured in the replacement font.
        measurer.Width(1, word.Left, word.Top, "a\u03A9", 10).ShouldBe(10 * (ReplacementFont.Instance.Width('a') + ReplacementFont.Instance.Width('\u03A9')), 1e-9);
        ReplacementFont.Instance.Width('\u03A9').ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task WithoutTextAtThePlaceTheFontOfThePageIsUsedAndWithoutPageTheReplacementFont()
    {
        using var measurer = await Open();

        measurer.Width(1, -100, -100, "abc", 10).ShouldBeGreaterThan(0);
        measurer.Width(99, 0, 0, "abc", 10).ShouldBe(10 * "abc".Sum(ReplacementFont.Instance.Width), 1e-9);
    }

    [Fact]
    public void ADamagedFileCannotBeOpened()
    {
        PdfTextMeasurer.Open([1, 2, 3], "x.pdf").IsSuccess.ShouldBeFalse();
    }

    private static async Task<PdfTextMeasurer> Open() =>
        PdfTextMeasurer.Open(await File.ReadAllBytesAsync(Sample, TestContext.Current.CancellationToken), "sample.pdf").Value;
}
