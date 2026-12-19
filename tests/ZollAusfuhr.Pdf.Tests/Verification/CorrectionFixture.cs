using Shouldly;
using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Pdf.Text;
using ZollAusfuhr.Pdf.Writing;

namespace ZollAusfuhr.Pdf.Tests.Verification;

/// <summary>Builds corrections on the sample invoices for the verifier and fuzz tests.</summary>
internal static class CorrectionFixture
{
    public static string SampleFolder => Path.Combine(AppContext.BaseDirectory, "samples", "invoices");

    public static string[] Samples => [.. Directory.GetFiles(SampleFolder, "*.pdf").Select(file => Path.GetFileName(file)!).Order(StringComparer.Ordinal)];

    public static PdfReaderOptions Options { get; } = new();

    public static byte[] Standard() => File.ReadAllBytes(Path.Combine(SampleFolder, "standard-single-invoice.pdf"));

    public static byte[] ObjectStreams() => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestData", "object-streams.pdf"));

    public static DocumentText Read(byte[] bytes)
    {
        var text = new PdfTextReader(Options, TimeProvider.System).Read(bytes, "test.pdf", CancellationToken.None);
        text.IsSuccess.ShouldBeTrue($"{text.Error?.MessageKey} {text.Error?.Detail}");
        return text.Value;
    }

    /// <summary>A plan that replaces the first printed amount by another one and writes a line with a character the page does not show.</summary>
    public static CorrectionPlan Plan(byte[] bytes)
    {
        var page = Read(bytes).Pages[0];
        var amount = page.Lines.SelectMany(line => line.Words).FirstOrDefault(word => word.Text.Any(char.IsAsciiDigit) && word.Text.Contains(',', StringComparison.Ordinal))
            ?? page.Lines.SelectMany(line => line.Words).First();
        var style = page.Lines.First(line => line.Words.Count > 0).Words[0];
        var removal = new TextRemoval(1, amount.Left, amount.Right, amount.Top, amount.Text);
        var replacement = new TextInsertion(1, amount.Left, amount.Top, "9.876,54", amount.FontSize, amount.Left, amount.Top);
        var below = new TextInsertion(1, 40, page.Height - 60, "Ω neu 1,5 kg", style.FontSize, style.Left, style.Top);
        return new CorrectionPlan(
            [
                new CorrectionStep(CorrectionKind.TotalGrossMass, [removal], [replacement]),
                new CorrectionStep(CorrectionKind.Packages, [], [below]),
            ],
            []);
    }

    public static byte[] Correct(byte[] bytes, CorrectionPlan plan)
    {
        var result = PdfCorrectionWriter.Apply(bytes, plan, "test.pdf", Options);
        result.IsSuccess.ShouldBeTrue($"{result.Error?.MessageKey} {result.Error?.Detail}");
        return result.Value;
    }
}
