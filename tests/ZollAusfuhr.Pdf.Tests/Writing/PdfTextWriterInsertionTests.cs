using System.Globalization;
using System.Text;
using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Pdf.Tests.Extraction;
using ZollAusfuhr.Pdf.Text;
using ZollAusfuhr.Pdf.Writing;

namespace ZollAusfuhr.Pdf.Tests.Writing;

public sealed class PdfTextWriterInsertionTests
{
    private const double SameLine = 1;

    private static string SampleFolder => Path.Combine(AppContext.BaseDirectory, "samples", "invoices");

    private static string Standard => Path.Combine(SampleFolder, "standard-single-invoice.pdf");

    public static TheoryData<string> Samples =>
        [.. Directory.GetFiles(SampleFolder, "*.pdf").Select(file => Path.GetFileName(file)!).Order(StringComparer.Ordinal)];

    [Fact]
    public async Task TextThePageAlreadyShowsIsWrittenInTheFontOfThePage()
    {
        var bytes = await Bytes(Standard);
        var style = await StyleWord(Standard);
        var text = Digits(await Read(bytes)) + " " + style.Text;
        var insertion = Below(style, text);

        var corrected = Write(bytes, [], [insertion]);

        var update = Update(bytes, corrected);
        update.ShouldNotContain("/ZaFont");
        update.ShouldNotContain("/FontFile2");
        Inserted(await Read(corrected), insertion).ShouldBe(text);
    }

    [Fact]
    public async Task TextWithACharacterThePageDoesNotShowIsWrittenWhollyInTheReplacementFont()
    {
        var bytes = await Bytes(Standard);
        var style = await StyleWord(Standard);
        var insertion = Below(style, "Rohmasse inkl. Ladungsträger: 1.234,50 kg Ω");

        var corrected = Write(bytes, [], [insertion]);

        var update = Update(bytes, corrected);
        update.ShouldContain("/ZaFont0");
        update.ShouldContain("/Identity-H");
        update.ShouldContain("/CIDFontType2");
        update.ShouldContain($"+{ReplacementFont.FontName}");
        update.ShouldContain("/ToUnicode");
        Inserted(await Read(corrected), insertion).ShouldBe(insertion.Text);
    }

    [Fact]
    public async Task TextTheInvoiceFontCannotShowIsSetInTheInstalledFontOfTheSameName()
    {
        var bytes = await Bytes(Standard);
        var style = await StyleWord(Standard);
        var insertion = Below(style, "Rohmasse Ω");
        var used = new List<string>();

        var result = PdfTextWriter.Write(bytes, [], [insertion], "test.pdf", new PdfReaderOptions(), new TestFonts.Source(TestFonts.Noto()), used);

        result.IsSuccess.ShouldBeTrue($"{result.Error?.MessageKey} {result.Error?.Detail}");
        used.Count.ShouldBe(1);
        used[0].ShouldEndWith(" (installed)");
        Update(bytes, result.Value).ShouldContain("/CIDFontType2");
        Inserted(await Read(result.Value), insertion).ShouldBe(insertion.Text);
    }

    [Theory]
    [InlineData(0x0002)]
    [InlineData(0x0100)]
    [InlineData(0x0200)]
    public async Task AnInstalledFontThatMayNotBeEmbeddedIsNotUsed(int fsType)
    {
        var bytes = await Bytes(Standard);
        var insertion = Below(await StyleWord(Standard), "Rohmasse Ω");
        var used = new List<string>();

        var result = PdfTextWriter.Write(
            bytes, [], [insertion], "test.pdf", new PdfReaderOptions(), new TestFonts.Source(TestFonts.NotoWithFsType((ushort)fsType)), used);

        result.IsSuccess.ShouldBeTrue($"{result.Error?.MessageKey} {result.Error?.Detail}");
        used.ShouldBe([$"{ReplacementFont.FontName} (bundled)"]);
    }

    [Fact]
    public async Task AnInstalledFileThatIsNoFontIsNotUsed()
    {
        var bytes = await Bytes(Standard);
        var insertion = Below(await StyleWord(Standard), "Rohmasse Ω");
        var used = new List<string>();

        var result = PdfTextWriter.Write(bytes, [], [insertion], "test.pdf", new PdfReaderOptions(), new TestFonts.Source([1, 2, 3, 4]), used);

        result.IsSuccess.ShouldBeTrue($"{result.Error?.MessageKey} {result.Error?.Detail}");
        used.ShouldBe([$"{ReplacementFont.FontName} (bundled)"]);
    }

    [Fact]
    public async Task TheLogLineNamesTheFontOfTheInvoiceWhenItIsUsedAndNoneWhenNothingIsInserted()
    {
        var bytes = await Bytes(Standard);
        var style = await StyleWord(Standard);
        var used = new List<string>();

        PdfTextWriter.Write(bytes, [], [Below(style, Digits(await Read(bytes)))], "test.pdf", new PdfReaderOptions(), new TestFonts.Source(TestFonts.Noto()), used)
            .IsSuccess.ShouldBeTrue();
        used.Count.ShouldBe(1);
        used[0].ShouldEndWith(" (invoice)");

        used.Clear();
        PdfTextWriter.Write(bytes, [], [], "test.pdf", new PdfReaderOptions(), null, used).IsSuccess.ShouldBeTrue();
        used.ShouldBeEmpty();
    }

    [Fact]
    public async Task TheMeasurerAndTheWriterAgreeOnAnInstalledFont()
    {
        var bytes = await Bytes(Standard);
        var style = await StyleWord(Standard);
        var insertion = Below(style, "Rohmasse Ω");
        var source = new TestFonts.Source(TestFonts.Noto());
        using var measurer = PdfTextMeasurer.Open(bytes, "test.pdf", source).Value;
        var width = measurer.Width(1, style.Left, style.Top, insertion.Text, insertion.FontSize);

        var result = PdfTextWriter.Write(bytes, [], [insertion], "test.pdf", new PdfReaderOptions(), source);

        var words = Words(await Read(result.Value), insertion);
        (words[^1].Right - words[0].Left).ShouldBe(width, 0.01);
    }

    [Theory]
    [InlineData("1.234,50 kg")]
    [InlineData("Rohmasse inkl. Ladungsträger: Ω")]
    public async Task TheWrittenTextIsAsWideAsTheMeasurerSaid(string text)
    {
        var bytes = await Bytes(Standard);
        var style = await StyleWord(Standard);
        var insertion = Below(style, text.Replace("1.234,50", Digits(await Read(bytes)), StringComparison.Ordinal));
        using var measurer = PdfTextMeasurer.Open(bytes, "test.pdf").Value;
        var width = measurer.Width(1, style.Left, style.Top, insertion.Text, insertion.FontSize);

        var words = Words(await Read(Write(bytes, [], [insertion])), insertion);

        (words[^1].Right - words[0].Left).ShouldBe(width, 0.01);
    }

    [Fact]
    public async Task APrintedValueCanBeReplacedInOneUpdate()
    {
        var bytes = await Bytes(Standard);
        var page = (await Read(bytes)).Pages[0];
        var word = page.Lines.SelectMany(line => line.Words).First(word => word.Text.Any(char.IsAsciiDigit) && word.Text.Contains(',', StringComparison.Ordinal));
        var removal = new TextRemoval(1, word.Left, word.Right, word.Top, word.Text);
        var insertion = new TextInsertion(1, word.Left, word.Top, "9.876,54", word.FontSize, word.Left, word.Top);

        var after = await Read(Write(bytes, [removal], [insertion]));

        var line = after.Pages[0].Lines.Single(line => Math.Abs(line.Top - word.Top) < 0.01);
        line.Words.ShouldNotContain(other => other.Text == word.Text && Math.Abs(other.Left - word.Left) < 0.01);
        line.Words.ShouldContain(other => other.Text == "9.876,54" && Math.Abs(other.Left - word.Left) < 0.01);
    }

    [Fact]
    public async Task OneReplacementFontServesAllPages()
    {
        var path = Path.Combine(SampleFolder, "consolidated-two-invoices.pdf");
        var bytes = await Bytes(path);
        var text = await Read(bytes);
        text.Pages.Count.ShouldBeGreaterThan(1);
        var insertions = text.Pages
            .Select(page => page.Lines[^1].Words[0])
            .Select((word, i) => new TextInsertion(i + 1, word.Left, word.Top + 30, $"Ω Seite {i + 1}", word.FontSize, word.Left, word.Top))
            .ToList();

        var corrected = Write(bytes, [], insertions);

        var update = Update(bytes, corrected);
        (update.Split("/CIDFontType2").Length - 1).ShouldBe(1);
        var after = await Read(corrected);
        foreach (var insertion in insertions)
        {
            Inserted(after, insertion).ShouldBe(insertion.Text);
        }
    }

    [Fact]
    public async Task FilesWithCrossReferenceStreamsTakeNewText()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "TestData", "object-streams.pdf");
        var bytes = await Bytes(path);
        var word = (await Read(bytes)).Pages[0].Lines[0].Words[0];
        var insertion = Below(word, "Ω neu");

        var corrected = Write(bytes, [], [insertion]);

        Inserted(await Read(corrected), insertion).ShouldBe(insertion.Text);
    }

    [Theory]
    [InlineData("Q BT /F1 12 Tf 50 700 Td (Hallo Welt) Tj ET 2 0 0 2 0 0 cm")]
    [InlineData("q 2 0 0 2 0 0 cm BT /F1 6 Tf 25 350 Td (Hallo Welt) Tj ET q 0.5 0 0 0.5 0 0 cm")]
    public async Task NewTextStartsInTheInitialStateWhateverTheContentLeavesOpen(string content)
    {
        var bytes = MinimalPdf(content);
        var word = (await Read(bytes)).Pages[0].Lines[0].Words[0];
        var insertion = new TextInsertion(1, 50, 300, "Welt Hallo", 12, word.Left, word.Top);

        var corrected = Write(bytes, [], [insertion]);

        Update(bytes, corrected).ShouldNotContain("/ZaFont");
        Inserted(await Read(corrected), insertion).ShouldBe("Welt Hallo");
    }

    [Fact]
    public async Task AFontDictionaryStoredAsItsOwnObjectKeepsItsFonts()
    {
        var bytes = MinimalPdf("BT /F1 12 Tf 50 700 Td (Hallo) Tj ET", indirectFonts: true);
        var word = (await Read(bytes)).Pages[0].Lines[0].Words[0];
        var insertion = new TextInsertion(1, 50, 300, "Ω", 12, word.Left, word.Top);

        var corrected = Write(bytes, [], [insertion]);

        var after = await Read(corrected);
        after.Pages[0].Lines.SelectMany(line => line.Words).Select(word => word.Text).ShouldBe(["Hallo", "Ω"]);
    }

    [Fact]
    public async Task ACharacterNoFontCanShowIsReported()
    {
        var bytes = await Bytes(Standard);
        var insertion = Below(await StyleWord(Standard), "\u4E2D");

        var result = PdfTextWriter.Write(bytes, [], [insertion], "test.pdf", new PdfReaderOptions());

        result.Error!.MessageKey.ShouldBe(DocumentMessageKeys.TextNotWritable);
    }

    [Fact]
    public async Task APageThatDoesNotExistIsReported()
    {
        var result = PdfTextWriter.Write(
            await Bytes(Standard), [], [new TextInsertion(9, 50, 50, "x", 10, 50, 50)], "test.pdf", new PdfReaderOptions());

        result.Error!.MessageKey.ShouldBe(DocumentMessageKeys.TextNotWritable);
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public async Task EverySampleCanBeCorrectedAsPlanned(string file)
    {
        var path = Path.Combine(SampleFolder, file);
        var bytes = await Bytes(path);
        var text = await Read(bytes);
        var extracted = await SampleDocuments.Extract(file);
        var tenant = await SampleDocuments.Tenant();
        var layout = await SampleDocuments.Profile();
        using var measurer = PdfTextMeasurer.Open(bytes, file).Value;
        var planner = new CorrectionPlanner(measurer);
        var input = new CorrectionInput { LoadCarriers = 2, Packages = 3 };
        var steps = extracted.Invoices
            .SelectMany((invoice, i) => planner.Plan(invoice, extracted.Invoices, Pages(text, extracted, i), tenant, layout, input).Steps)
            .ToList();
        var result = PdfCorrectionWriter.Apply(bytes, new CorrectionPlan(steps, []), file, new PdfReaderOptions());

        result.IsSuccess.ShouldBeTrue($"{result.Error?.MessageKey} {result.Error?.Detail}");
        var after = await Read(result.Value);
        foreach (var insertion in steps.SelectMany(step => step.Insertions))
        {
            Inserted(after, insertion).ShouldBe(insertion.Text);
        }
    }

    private static List<TextPage> Pages(DocumentText text, Application.Extraction.ExtractedDocument document, int index)
    {
        var first = document.Invoices[index].FirstPage;
        var next = index + 1 < document.Invoices.Count ? document.Invoices[index + 1].FirstPage : int.MaxValue;
        return [.. text.Pages.Where(page => page.Number >= first && page.Number < next)];
    }

    /// <summary>New text in an empty band of the sample invoices, between the place and date and the footer.</summary>
    private static TextInsertion Below(TextWord style, string text) =>
        new(1, 40, 700, text, style.FontSize, style.Left, style.Top);

    /// <summary>The first word of the first line with several words.</summary>
    private static async Task<TextWord> StyleWord(string path) =>
        (await Read(await Bytes(path))).Pages[0].Lines.First(line => line.Words.Count > 1).Words[0];

    private static string Digits(DocumentText text) =>
        string.Concat(text.Pages[0].Lines.SelectMany(line => line.Words).SelectMany(word => word.Text).Where(c => c is (>= '0' and <= '9') or ',' or '.').Distinct());

    /// <summary>
    /// The words that start at the place of the insertion, as many as its text has characters (other text may follow on the
    /// line). The reader may put a new line together with text of another column a quarter point away.
    /// </summary>
    private static List<TextWord> Words(DocumentText text, TextInsertion insertion)
    {
        var length = insertion.Text.Count(character => !char.IsWhiteSpace(character));
        var words = new List<TextWord>();
        foreach (var word in text.Pages[insertion.Page - 1].Lines
            .Where(line => Math.Abs(line.Top - insertion.Baseline) < SameLine)
            .SelectMany(line => line.Words)
            .Where(word => word.Left >= insertion.Left - 0.01 && Math.Abs(word.Top - insertion.Baseline) < SameLine)
            .OrderBy(word => word.Left))
        {
            if (words.Sum(found => found.Text.Length) >= length)
            {
                break;
            }

            words.Add(word);
        }

        return words;
    }

    private static string Inserted(DocumentText text, TextInsertion insertion) =>
        string.Join(' ', Words(text, insertion).Select(word => word.Text));

    private static string Update(byte[] original, byte[] corrected) =>
        Encoding.Latin1.GetString(corrected, original.Length, corrected.Length - original.Length);

    private static byte[] Write(byte[] bytes, TextRemoval[] removals, IReadOnlyList<TextInsertion> insertions)
    {
        var result = PdfTextWriter.Write(bytes, removals, insertions, "test.pdf", new PdfReaderOptions());
        result.IsSuccess.ShouldBeTrue($"{result.Error?.MessageKey} {result.Error?.Detail}");
        return result.Value;
    }

    /// <summary>A one-page PDF with the standard font Helvetica and the given content stream.</summary>
    private static byte[] MinimalPdf(string content, bool indirectFonts = false)
    {
        var fonts = indirectFonts ? "6 0 R" : "<< /F1 5 0 R >>";
        string[] objects =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font " + fonts + " >> /Contents 4 0 R >>",
            $"<< /Length {content.Length} >>\nstream\n{content}\nendstream",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
            "<< /F1 5 0 R >>",
        ];
        var file = new StringBuilder("%PDF-1.7\n");
        var offsets = new List<int>();
        for (var i = 0; i < objects.Length; i++)
        {
            offsets.Add(file.Length);
            file.Append(CultureInfo.InvariantCulture, $"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }

        var crossReference = file.Length;
        file.Append(CultureInfo.InvariantCulture, $"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets)
        {
            file.Append(CultureInfo.InvariantCulture, $"{offset:D10} 00000 n \n");
        }

        file.Append(CultureInfo.InvariantCulture, $"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{crossReference}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(file.ToString());
    }

    private static Task<byte[]> Bytes(string path) => File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken);

    private static async Task<DocumentText> Read(byte[] bytes)
    {
        var path = Path.Combine(Directory.CreateTempSubdirectory("zollausfuhr-pdf-").FullName, "file.pdf");
        await File.WriteAllBytesAsync(path, bytes, TestContext.Current.CancellationToken);
        var text = await new PdfTextReader(new PdfReaderOptions(), TimeProvider.System).ReadAsync(path, TestContext.Current.CancellationToken);
        text.IsSuccess.ShouldBeTrue();
        return text.Value;
    }
}
