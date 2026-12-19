using System.Text;
using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Pdf.Verification;
using ZollAusfuhr.Pdf.Writing;

namespace ZollAusfuhr.Pdf.Tests.Verification;

/// <summary>
/// Feeds the writer and the verifier with damaged and unusual files (threat T1). The mutations are random but seeded, so a
/// failure can be repeated. The rule: no exception ever; a file is either refused with an error result or corrected and verified.
/// </summary>
public sealed class PdfWriterFuzzTests
{
    private const int Rounds = 40;

    public static TheoryData<string> Samples => [.. CorrectionFixture.Samples, "TestData/object-streams.pdf"];

    [Theory]
    [MemberData(nameof(Samples))]
    public void ADamagedFileIsRefusedOrCorrectedAndVerified(string file)
    {
        var bytes = Load(file);
        var plan = CorrectionFixture.Plan(bytes);
        var random = new Random(Seed(file));
        var corrected = 0;
        var refused = 0;

        for (var round = 0; round < Rounds; round++)
        {
            var damaged = Mutate(bytes, random, out var how);
            Result<byte[]> result = default!;
            Should.NotThrow(() => result = PdfCorrectionWriter.Apply(damaged, plan, "fuzz.pdf", CorrectionFixture.Options), $"round {round}: {how}");
            if (result.IsSuccess)
            {
                corrected++;
                CorrectedPdfVerifier.Verify(damaged, result.Value, plan, "fuzz.pdf", CorrectionFixture.Options).ShouldBeNull($"round {round}: {how}");
            }
            else
            {
                refused++;
                result.Error!.MessageKey.ShouldStartWith("Document_", Case.Sensitive, $"round {round}: {how}");
            }
        }

        (corrected + refused).ShouldBe(Rounds);
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public void TheVerifierNeverThrowsOnADamagedCorrection(string file)
    {
        var bytes = Load(file);
        var plan = CorrectionFixture.Plan(bytes);
        var good = CorrectionFixture.Correct(bytes, plan);
        var random = new Random(Seed(file) + 1);

        for (var round = 0; round < Rounds; round++)
        {
            var damaged = Mutate(good, random, out var how);
            OperationError? error = null;
            Should.NotThrow(() => error = CorrectedPdfVerifier.Verify(bytes, damaged, plan, "fuzz.pdf", CorrectionFixture.Options), $"round {round}: {how}");
            error?.MessageKey.ShouldBe(DocumentMessageKeys.CorrectionCheckFailed, $"round {round}: {how}");
        }
    }

    [Fact]
    public void BlankSpaceAfterTheEndMarkerIsAccepted()
    {
        var bytes = CorrectionFixture.Standard();
        var padded = Append(bytes, new string('\n', 200));
        var plan = CorrectionFixture.Plan(bytes);

        var corrected = CorrectionFixture.Correct(padded, plan);

        CorrectedPdfVerifier.Verify(padded, corrected, plan, "test.pdf", CorrectionFixture.Options).ShouldBeNull();
    }

    [Fact]
    public void GarbageBehindTheEndMarkerIsRefusedWithoutAnException()
    {
        var bytes = CorrectionFixture.Standard();
        var plan = CorrectionFixture.Plan(bytes);

        var result = PdfCorrectionWriter.Apply(Append(bytes, new string('x', 4000)), plan, "test.pdf", CorrectionFixture.Options);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.MessageKey.ShouldBe(DocumentMessageKeys.NotCorrectable);
    }

    [Fact]
    public void AFileThatIsNotAPdfIsRefused()
    {
        var plan = CorrectionFixture.Plan(CorrectionFixture.Standard());

        foreach (var bytes in new[] { [], "%PDF-1.7\n"u8.ToArray(), "hello"u8.ToArray(), new byte[4096] })
        {
            var result = PdfCorrectionWriter.Apply(bytes, plan, "test.pdf", CorrectionFixture.Options);

            result.IsSuccess.ShouldBeFalse();
            result.Error!.MessageKey.ShouldStartWith("Document_", Case.Sensitive);
        }
    }

    [Fact]
    public void ThreeCorrectionsInARowStayReadable()
    {
        var bytes = CorrectionFixture.Standard();
        var original = bytes;
        for (var i = 0; i < 3; i++)
        {
            var page = CorrectionFixture.Read(bytes).Pages[0];
            var style = page.Lines.First(line => line.Words.Count > 0).Words[0];
            var plan = new CorrectionPlan([new CorrectionStep(CorrectionKind.Packages, [], [new TextInsertion(1, 40, page.Height - 40 - (i * 14), $"Zeile {i} Ω", style.FontSize, style.Left, style.Top)])], []);
            var next = CorrectionFixture.Correct(bytes, plan);
            CorrectedPdfVerifier.Verify(bytes, next, plan, "test.pdf", CorrectionFixture.Options).ShouldBeNull();
            bytes = next;
        }

        bytes.AsSpan(0, original.Length).SequenceEqual(original).ShouldBeTrue("the first revision stays byte for byte");
        CorrectionFixture.Read(bytes).Pages[0].Lines.Count(line => line.Text.Contains("Zeile", StringComparison.Ordinal)).ShouldBe(3);
    }

    private static byte[] Load(string file) =>
        file.StartsWith("TestData/", StringComparison.Ordinal)
            ? File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, file))
            : File.ReadAllBytes(Path.Combine(CorrectionFixture.SampleFolder, file));

    private static byte[] Append(byte[] bytes, string text) => [.. bytes, .. Encoding.ASCII.GetBytes(text)];

    private static int Seed(string file) => file.Aggregate(17, (hash, character) => unchecked((hash * 31) + character));

    private static byte[] Mutate(byte[] bytes, Random random, out string how)
    {
        var copy = bytes.ToArray();
        switch (random.Next(5))
        {
            case 0:
                var flips = random.Next(1, 5);
                for (var i = 0; i < flips; i++)
                {
                    copy[random.Next(copy.Length)] ^= (byte)random.Next(1, 256);
                }

                how = $"flipped {flips} bytes";
                return copy;
            case 1:
                var keep = random.Next(1, copy.Length);
                how = $"cut to {keep} bytes";
                return copy[..keep];
            case 2:
                var start = random.Next(copy.Length);
                var length = Math.Min(random.Next(1, 64), copy.Length - start);
                Array.Clear(copy, start, length);
                how = $"cleared {length} bytes at {start}";
                return copy;
            case 3:
                var from = random.Next(copy.Length);
                var size = Math.Min(random.Next(1, 200), copy.Length - from);
                how = $"inserted a copy of {size} bytes at {from}";
                return [.. copy.AsSpan(0, from), .. copy.AsSpan(from, size), .. copy.AsSpan(from)];
            default:
                var at = random.Next(copy.Length);
                var removed = Math.Min(random.Next(1, 100), copy.Length - at);
                how = $"removed {removed} bytes at {at}";
                return [.. copy.AsSpan(0, at), .. copy.AsSpan(at + removed)];
        }
    }
}
