using System.Text;
using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Pdf.Verification;

namespace ZollAusfuhr.Pdf.Tests.Verification;

public sealed class CorrectedPdfVerifierTests
{
    public static TheoryData<string> Samples => [.. CorrectionFixture.Samples];

    [Theory]
    [MemberData(nameof(Samples))]
    public void EverySampleCorrectedByTheWriterPasses(string file)
    {
        var bytes = File.ReadAllBytes(Path.Combine(CorrectionFixture.SampleFolder, file));
        var plan = CorrectionFixture.Plan(bytes);

        var corrected = CorrectionFixture.Correct(bytes, plan);

        Verify(bytes, corrected, plan).ShouldBeNull();
    }

    [Fact]
    public void AFileWithACrossReferenceStreamPasses()
    {
        var bytes = CorrectionFixture.ObjectStreams();
        var plan = CorrectionFixture.Plan(bytes);

        var corrected = CorrectionFixture.Correct(bytes, plan);

        Latin1(corrected, bytes.Length).ShouldContain("/XRef");
        Verify(bytes, corrected, plan).ShouldBeNull();
    }

    [Fact]
    public void ACorrectionOfACorrectedFilePasses()
    {
        var bytes = CorrectionFixture.Standard();
        var first = CorrectionFixture.Correct(bytes, CorrectionFixture.Plan(bytes));
        var plan = SecondPlan(first);

        var second = CorrectionFixture.Correct(first, plan);

        Verify(first, second, plan).ShouldBeNull();
    }

    [Fact]
    public void ABrokenOriginalPrefixIsReported()
    {
        var (bytes, plan, corrected) = Standard();
        corrected[20] ^= 0xFF;

        Failure(Verify(bytes, corrected, plan)).ShouldContain("original bytes");
    }

    [Fact]
    public void AWrongStartxrefIsReported()
    {
        var (bytes, plan, corrected) = Standard();

        var broken = Replace(corrected, bytes.Length, "startxref\n", "startxref\n9");

        Failure(Verify(bytes, broken, plan)).ShouldNotBeEmpty();
    }

    [Fact]
    public void AnObjectNotWhereTheTableSaysIsReported()
    {
        var (bytes, plan, corrected) = Standard();
        var text = Latin1(corrected, bytes.Length);
        var entry = text.IndexOf("xref\n", StringComparison.Ordinal);
        var row = text.IndexOf(" 00000 n", entry, StringComparison.Ordinal) - 10;

        var broken = Replace(corrected, bytes.Length, text.Substring(row, 10), (long.Parse(text.AsSpan(row, 10), System.Globalization.CultureInfo.InvariantCulture) + 1).ToString("D10", System.Globalization.CultureInfo.InvariantCulture));

        Failure(Verify(bytes, broken, plan)).ShouldContain("not at the offset");
    }

    [Fact]
    public void AnUpdateThatDoesNotPointBackIsReported()
    {
        var (bytes, plan, corrected) = Standard();
        var text = Latin1(corrected, bytes.Length);
        var prev = text.IndexOf("/Prev ", StringComparison.Ordinal);
        var length = text.AsSpan(prev + 6).IndexOfAnyExceptInRange('0', '9');

        var broken = Replace(corrected, bytes.Length, text.Substring(prev, 6 + length), "/Prev 1");

        Failure(Verify(bytes, broken, plan)).ShouldContain("point back");
    }

    [Fact]
    public void ASizeBelowAnObjectIsReported()
    {
        var (bytes, plan, corrected) = Standard();
        var text = Latin1(corrected, bytes.Length);
        var size = text.IndexOf("/Size ", StringComparison.Ordinal);
        var length = text.AsSpan(size + 6).IndexOfAnyExceptInRange('0', '9');

        var broken = Replace(corrected, bytes.Length, text.Substring(size, 6 + length), "/Size 3");

        Failure(Verify(bytes, broken, plan)).ShouldNotBeEmpty();
    }

    [Fact]
    public void AFileWithoutEndMarkerIsReported()
    {
        var (bytes, plan, corrected) = Standard();

        Failure(Verify(bytes, corrected[..^6], plan)).ShouldContain("%%EOF");
    }

    [Fact]
    public void AnUpdateThatChangesTheTextOfAnotherPlaceIsReported()
    {
        var bytes = CorrectionFixture.Standard();
        var planned = CorrectionFixture.Plan(bytes);
        var corrected = CorrectionFixture.Correct(bytes, planned);
        var shorter = new CorrectionPlan([planned.Steps[0]], []);

        Failure(Verify(bytes, corrected, shorter)).ShouldNotBeEmpty();
    }

    [Fact]
    public void APlanThatWasNotCarriedOutIsReported()
    {
        var bytes = CorrectionFixture.Standard();
        var plan = CorrectionFixture.Plan(bytes);
        var other = CorrectionFixture.Correct(bytes, new CorrectionPlan([plan.Steps[1]], []));

        Failure(Verify(bytes, other, plan)).ShouldNotBeEmpty();
    }

    private static CorrectionPlan SecondPlan(byte[] bytes)
    {
        var page = CorrectionFixture.Read(bytes).Pages[0];
        var style = page.Lines.First(line => line.Words.Count > 0).Words[0];
        return new CorrectionPlan([new CorrectionStep(CorrectionKind.Packages, [], [new TextInsertion(1, 40, page.Height - 90, "Zweite Zeile 7", style.FontSize, style.Left, style.Top)])], []);
    }

    private static (byte[] Original, CorrectionPlan Plan, byte[] Corrected) Standard()
    {
        var bytes = CorrectionFixture.Standard();
        var plan = CorrectionFixture.Plan(bytes);
        return (bytes, plan, CorrectionFixture.Correct(bytes, plan));
    }

    private static OperationError? Verify(byte[] original, byte[] corrected, CorrectionPlan plan) =>
        CorrectedPdfVerifier.Verify(original, corrected, plan, "test.pdf", CorrectionFixture.Options);

    private static string Failure(OperationError? error)
    {
        error.ShouldNotBeNull();
        error.MessageKey.ShouldBe(DocumentMessageKeys.CorrectionCheckFailed);
        return error.Detail ?? string.Empty;
    }

    private static string Latin1(byte[] bytes, int from) => Encoding.Latin1.GetString(bytes, from, bytes.Length - from);

    /// <summary>Replaces the first occurrence of a text in the appended part; the text must have the same length unless the file is meant to shift.</summary>
    private static byte[] Replace(byte[] corrected, int from, string find, string replacement)
    {
        var text = Latin1(corrected, from);
        var at = text.IndexOf(find, StringComparison.Ordinal);
        at.ShouldBeGreaterThanOrEqualTo(0);
        return [.. corrected.AsSpan(0, from), .. Encoding.Latin1.GetBytes(string.Concat(text.AsSpan(0, at), replacement, text.AsSpan(at + find.Length)))];
    }
}
