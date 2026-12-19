using System.Globalization;
using System.Text;
using Shouldly;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Tokens;
using Xunit;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Pdf.Tests.Verification;
using ZollAusfuhr.Pdf.Text;
using ZollAusfuhr.Pdf.Writing;

namespace ZollAusfuhr.Pdf.Tests.Writing;

public sealed class PdfCorrectionEngineTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("zollausfuhr-engine-").FullName;

    private static string Encrypted => Path.Combine(AppContext.BaseDirectory, "TestData", "encrypted-without-password.pdf");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task AnEncryptedFileThatOpensWithoutPasswordCanBeReadButNotCorrected()
    {
        var read = await new PdfTextReader(new PdfReaderOptions(), TimeProvider.System).ReadAsync(Encrypted, TestContext.Current.CancellationToken);
        read.IsSuccess.ShouldBeTrue(read.Error?.MessageKey);

        var opened = await Engine(new PdfReaderOptions(), TimeProvider.System).OpenAsync(Encrypted, TestContext.Current.CancellationToken);

        opened.Error!.MessageKey.ShouldBe(DocumentMessageKeys.Protected);
    }

    [Fact]
    public async Task TheWriterRefusesAnEncryptedFile()
    {
        var bytes = await File.ReadAllBytesAsync(Encrypted, TestContext.Current.CancellationToken);
        var word = CorrectionFixture.Read(bytes).Pages[0].Lines[0].Words[0];

        var result = PdfTextWriter.Write(bytes, [new(1, word.Left, word.Right, word.Top, word.Text)], [], "test.pdf", new PdfReaderOptions());

        result.Error!.MessageKey.ShouldBe(DocumentMessageKeys.Protected);
    }

    [Fact]
    public async Task OpeningStopsWhenTheCorrectionHasNoTimeLeft()
    {
        var path = await Copy(CorrectionFixture.Standard());

        var opened = await Engine(new PdfReaderOptions { CorrectionTimeout = TimeSpan.Zero }, TimeProvider.System)
            .OpenAsync(path, TestContext.Current.CancellationToken);

        opened.Error!.MessageKey.ShouldBe(DocumentMessageKeys.CorrectionTimeout);
        opened.Error.Arguments.ShouldBe(["standard.pdf", 0L]);
    }

    [Fact]
    public async Task TheTimeLimitCoversWritingAndReadingAgain()
    {
        var bytes = CorrectionFixture.Standard();
        var clock = new ManualClock();
        var opened = await Engine(new PdfReaderOptions { CorrectionTimeout = TimeSpan.FromSeconds(60) }, clock)
            .OpenAsync(await Copy(bytes), TestContext.Current.CancellationToken);
        using var session = opened.Value;

        clock.Advance(TimeSpan.FromSeconds(61));

        (await session.ApplyAsync(CorrectionFixture.Plan(bytes), TestContext.Current.CancellationToken)).Error!.MessageKey.ShouldBe(DocumentMessageKeys.CorrectionTimeout);
        (await session.ReadTextAsync(bytes, TestContext.Current.CancellationToken)).Error!.MessageKey.ShouldBe(DocumentMessageKeys.CorrectionTimeout);
    }

    [Fact]
    public async Task WithinTheTimeLimitTheSessionCorrects()
    {
        var bytes = CorrectionFixture.Standard();
        var opened = await Engine(new PdfReaderOptions(), TimeProvider.System).OpenAsync(await Copy(bytes), TestContext.Current.CancellationToken);
        using var session = opened.Value;

        var corrected = await session.ApplyAsync(CorrectionFixture.Plan(bytes), TestContext.Current.CancellationToken);

        corrected.IsSuccess.ShouldBeTrue(corrected.Error?.Detail);
        (await session.ReadTextAsync(corrected.Value.Content, TestContext.Current.CancellationToken)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task TheFingerprintTellsFilesWithTheSameTextApart()
    {
        var bytes = CorrectionFixture.Standard();
        var changed = bytes.Concat("% another revision\n"u8.ToArray()).ToArray();
        var reader = new PdfTextReader(new PdfReaderOptions(), TimeProvider.System);

        var first = reader.Read(bytes, "a.pdf", CancellationToken.None).Value;
        var second = reader.Read(changed, "b.pdf", CancellationToken.None).Value;

        first.Fingerprint.ShouldNotBeNull().Length.ShouldBe(64);
        second.Pages.Select(page => page.Lines.Count).ShouldBe(first.Pages.Select(page => page.Lines.Count));
        first.IsSameFileAs(second).ShouldBeFalse();
        first.IsSameFileAs(reader.Read(bytes, "a.pdf", CancellationToken.None).Value).ShouldBeTrue();
    }

    [Fact]
    public void NewObjectsGetNumbersAboveEveryExistingObjectEvenIfSizeIsTooSmall()
    {
        var bytes = CorrectionFixture.Standard();
        var text = Encoding.Latin1.GetString(bytes);
        var size = text.LastIndexOf("/Size ", StringComparison.Ordinal);
        var end = text.IndexOfAny([' ', '/', '>', '\n', '\r'], size + 6);
        var small = Encoding.Latin1.GetBytes(string.Concat(text.AsSpan(0, size + 6), "2", text.AsSpan(end)));
        using var document = PdfDocument.Open(small);
        var highest = document.Structure.CrossReferenceTable.ObjectOffsets.Keys.Max(key => key.ObjectNumber);
        ((long)document.Structure.Trailer.Size).ShouldBeLessThan(highest);

        var added = new IncrementalUpdate(small, document.Structure).Add(new NumericToken(1));

        added.ObjectNumber.ShouldBe(highest + 1);
    }

    [Fact]
    public void AStartxrefThatPointsToAnOrdinaryObjectIsNoCrossReferenceStream()
    {
        var bytes = CorrectionFixture.Standard();
        var text = Encoding.Latin1.GetString(bytes);
        var catalog = text.IndexOf("\n8 0 obj", StringComparison.Ordinal) + 1;
        var at = text.LastIndexOf("startxref", StringComparison.Ordinal);
        var end = text.IndexOf("%%EOF", at, StringComparison.Ordinal);
        var wrong = Encoding.Latin1.GetBytes(string.Concat(text.AsSpan(0, at), string.Create(CultureInfo.InvariantCulture, $"startxref\n{catalog}\n"), text.AsSpan(end)));

        using var document = PdfDocument.Open(wrong);
        var update = new IncrementalUpdate(wrong, document.Structure);
        update.Add(new NumericToken(1));

        Should.Throw<FormatException>(update.Write);
    }

    private static PdfCorrectionEngine Engine(PdfReaderOptions options, TimeProvider clock) => new(options, clock, InstalledFont.None);

    private async Task<string> Copy(byte[] bytes)
    {
        var path = Path.Combine(_folder, "standard.pdf");
        await File.WriteAllBytesAsync(path, bytes, TestContext.Current.CancellationToken);
        return path;
    }

    /// <summary>A clock that only moves when told to.</summary>
    private sealed class ManualClock : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Interlocked.Read(ref _ticks);

        public void Advance(TimeSpan time) => Interlocked.Add(ref _ticks, time.Ticks);
    }
}
