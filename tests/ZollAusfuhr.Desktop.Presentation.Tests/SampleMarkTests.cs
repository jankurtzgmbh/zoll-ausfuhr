using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using UglyToad.PdfPig;
using Xunit;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Composition;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Entries;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

/// <summary>
/// The marks of the PDF view lie on the value (acceptance of plan D4): for every value read from the eight sample invoices, the rectangle holds
/// the letters of the printed text (and no others, unless the invoice prints two values over each other), and every one of those letters lies inside it. The letters come straight from PdfPig, independent of
/// the reading of the invoice.
/// </summary>
public sealed class SampleMarkTests : IDisposable
{
    // The glyph box of a letter may reach a little beyond the rectangle (rounding of the font metrics); less than a third of a millimetre.
    private const double Tolerance = 0.8;

    private readonly string config = Path.Combine(Path.GetTempPath(), "zollausfuhr-tests", Guid.NewGuid().ToString("N"));
    private readonly ServiceProvider services;

    public SampleMarkTests()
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
        foreach (var file in Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "samples", "invoices"), "*.pdf").Order(StringComparer.Ordinal))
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
    public void ThereAreEightSamples() => Samples().Count.ShouldBe(8);

    [Theory]
    [MemberData(nameof(Samples))]
    public async Task EveryMarkHoldsTheLettersOfItsValue(string sample)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "samples", "invoices", sample + ".pdf");
        var check = await Check(path);

        check.Marks.ShouldNotBeEmpty();
        using var pdf = PdfDocument.Open(path);
        check.Pages.Count.ShouldBe(pdf.NumberOfPages);
        var problems = new List<string>();
        foreach (var mark in check.Marks)
        {
            var page = pdf.GetPage(mark.Page);
            check.Pages[mark.Page - 1].ShouldBe(new PageSize(page.Width, page.Height));

            // Letters whose baseline lies in the rectangle and whose middle lies between its edges belong to the mark.
            var inside = page.Letters
                .Where(letter => !string.IsNullOrWhiteSpace(letter.Value))
                .Select(letter => (letter.Value, Box: Box(letter, page.Height), Baseline: page.Height - letter.StartBaseLine.Y))
                .Where(letter => letter.Baseline >= mark.Top && letter.Baseline <= mark.Bottom)
                .Where(letter => (letter.Box.Left + letter.Box.Right) / 2 is var middle && middle >= mark.Left && middle <= mark.Right)
                .OrderBy(letter => letter.Box.Left)
                .ToList();
            // Where the invoice prints two values over each other (long-item-number), the letters of the other value are inside too.
            var text = string.Concat(inside.Select(letter => letter.Value));
            if (!(text == Compact(mark.Text) || (Overlaps(check.Marks, mark) && IsSubsequence(Compact(mark.Text), text))))
            {
                problems.Add($"{mark.Field} on page {mark.Page}: holds „{text}“, read „{mark.Text}“");
            }

            foreach (var (value, box, _) in inside)
            {
                if (box.Left < mark.Left - Tolerance || box.Right > mark.Right + Tolerance || box.Top < mark.Top - Tolerance || box.Bottom > mark.Bottom + Tolerance)
                {
                    problems.Add($"{mark.Field} on page {mark.Page}: letter „{value}“ {box} reaches beyond {mark}");
                }
            }
        }

        problems.ShouldBeEmpty();
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public async Task EveryMarkHasAGermanName(string sample)
    {
        var check = await Check(Path.Combine(AppContext.BaseDirectory, "samples", "invoices", sample + ".pdf"));

        check.Marks.ShouldAllBe(mark => mark.Label.Length > 0 && !mark.Label.Contains('[', StringComparison.Ordinal) && char.IsUpper(mark.Label[0]));
    }

    private async Task<DocumentCheck> Check(string path)
    {
        var checker = new InvoiceDocumentChecker(services.GetRequiredService<InvoiceCheckService>(), services.GetRequiredService<MessageCatalog>());
        var check = await checker.CheckAsync("MUSTER", path, ManualInput.None, TestContext.Current.CancellationToken);
        check.ReadProblem.ShouldBeNull();
        return check;
    }

    private static bool Overlaps(IReadOnlyList<SourceMark> marks, SourceMark mark) =>
        marks.Any(other => other != mark && other.Page == mark.Page && other.Left < mark.Right && other.Right > mark.Left && other.Top < mark.Bottom && other.Bottom > mark.Top);

    private static bool IsSubsequence(string wanted, string text)
    {
        var position = 0;
        foreach (var character in text)
        {
            if (position < wanted.Length && wanted[position] == character)
            {
                position++;
            }
        }

        return position == wanted.Length;
    }

    private static string Compact(string text) => string.Concat(text.Where(character => !char.IsWhiteSpace(character)));

    // The glyph box of a letter, measured from the upper page edge like the marks.
    private static (double Left, double Right, double Top, double Bottom) Box(UglyToad.PdfPig.Content.Letter letter, double pageHeight) =>
        (letter.BoundingBox.Left, letter.BoundingBox.Right, pageHeight - letter.BoundingBox.Top, pageHeight - letter.BoundingBox.Bottom);
}
