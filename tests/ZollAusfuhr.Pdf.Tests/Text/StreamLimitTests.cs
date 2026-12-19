using System.IO.Compression;
using System.Text;
using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Pdf.Text;

namespace ZollAusfuhr.Pdf.Tests.Text;

public sealed class StreamLimitTests : IDisposable
{
    private const int Megabyte = 1024 * 1024;

    private readonly string _folder = Directory.CreateTempSubdirectory("zollausfuhr-limit-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task StreamAboveTheLimitIsRefusedBeforeAnyPageIsRead()
    {
        // 8 MB of zeros pack to a few kilobytes, the file itself is tiny.
        var path = await Write("bombe.pdf", Pdf(Flate(8 * Megabyte)));

        var error = await ReadError(path, new PdfReaderOptions { MaxStreamBytes = 2 * Megabyte });

        new FileInfo(path).Length.ShouldBeLessThan(100_000);
        error.Kind.ShouldBe(ErrorKind.TooLarge);
        error.MessageKey.ShouldBe(DocumentMessageKeys.StreamTooLarge);
        error.Arguments.ShouldBe(["bombe.pdf", 5L, 2L]);
    }

    [Fact]
    public async Task StreamWithTheDefaultLimitOfFiftyMegabytesIsRefused()
    {
        var path = await Write("gross.pdf", Pdf(Flate(51 * Megabyte)));

        var error = await ReadError(path, new PdfReaderOptions());

        error.MessageKey.ShouldBe(DocumentMessageKeys.StreamTooLarge);
        error.Arguments.ShouldBe(["gross.pdf", 5L, 50L]);
    }

    [Fact]
    public async Task StreamJustBelowTheLimitIsAccepted()
    {
        var path = await Write("noch-ok.pdf", Pdf(Flate(Megabyte)));

        var result = await Reader(new PdfReaderOptions { MaxStreamBytes = 2 * Megabyte }).ReadAsync(path, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task SeveralStreamsAboveTheDocumentLimitAreRefused()
    {
        var streams = Enumerable.Repeat(Flate(Megabyte), 4).ToArray();
        var path = await Write("summe.pdf", Pdf(streams));

        var error = await ReadError(path, new PdfReaderOptions { MaxStreamBytes = 2 * Megabyte, MaxDocumentBytes = 3 * Megabyte });

        error.Kind.ShouldBe(ErrorKind.TooLarge);
        error.MessageKey.ShouldBe(DocumentMessageKeys.UnpackedTooLarge);
        error.Arguments.ShouldBe(["summe.pdf", 3L]);
    }

    [Fact]
    public async Task ChainOfFiltersIsFollowedToTheEnd()
    {
        var hex = Convert.ToHexString(Pack(4 * Megabyte)) + ">";
        var path = await Write("kette.pdf", Pdf(new Stream("/Filter [/ASCIIHexDecode /FlateDecode]", Encoding.ASCII.GetBytes(hex))));

        var error = await ReadError(path, new PdfReaderOptions { MaxStreamBytes = 2 * Megabyte });

        error.MessageKey.ShouldBe(DocumentMessageKeys.StreamTooLarge);
    }

    [Fact]
    public async Task RunLengthStreamAboveTheLimitIsRefused()
    {
        // Every pair of bytes (129, 0) stands for 128 zeros.
        var data = new byte[2 * Megabyte];
        for (var i = 0; i < data.Length; i += 2)
        {
            data[i] = 129;
        }

        var path = await Write("lauflaenge.pdf", Pdf(new Stream("/Filter /RunLengthDecode", data)));

        var error = await ReadError(path, new PdfReaderOptions { MaxStreamBytes = Megabyte });

        error.MessageKey.ShouldBe(DocumentMessageKeys.StreamTooLarge);
    }

    [Fact]
    public async Task StreamWithAFilterThatCannotBeCheckedIsRefused()
    {
        var path = await Write("lzw.pdf", Pdf(new Stream("/Filter /LZWDecode", [128, 0, 1, 2, 3])));

        var error = await ReadError(path, new PdfReaderOptions());

        error.Kind.ShouldBe(ErrorKind.Unsupported);
        error.MessageKey.ShouldBe(DocumentMessageKeys.StreamFilterUnsupported);
        error.Arguments.ShouldBe(["lzw.pdf", "LZWDecode"]);
    }

    [Fact]
    public async Task DamagedCompressedDataDoesNotEndInAnException()
    {
        var path = await Write("kaputt.pdf", Pdf(new Stream("/Filter /FlateDecode", [1, 2, 3, 4, 5, 6, 7, 8])));

        var result = await Reader(new PdfReaderOptions()).ReadAsync(path, TestContext.Current.CancellationToken);

        if (!result.IsSuccess)
        {
            result.Error!.MessageKey.ShouldBe(DocumentMessageKeys.Damaged);
        }
    }

    [Fact]
    public async Task AFilterThatRefersToItselfIsRefused()
    {
        // Object 5 is the stream, object 6 an array of filters that contains itself.
        var path = await Write("zirkel.pdf", Pdf(new Stream("/Filter 6 0 R", [1, 2, 3]), Raw("[/FlateDecode 6 0 R]")));

        var error = await ReadError(path, new PdfReaderOptions());

        error.Kind.ShouldBe(ErrorKind.Unsupported);
        error.MessageKey.ShouldBe(DocumentMessageKeys.StreamFilterChainInvalid);
        error.Arguments.ShouldBe(["zirkel.pdf", 5L, 8]);
    }

    [Fact]
    public async Task DeeplyNestedFiltersAreRefusedWithoutRecursion()
    {
        var nested = new string('[', 5000) + "/FlateDecode" + new string(']', 5000);
        var path = await Write("tief.pdf", Pdf(new Stream($"/Filter {nested}", [1, 2, 3])));

        var result = await Reader(new PdfReaderOptions()).ReadAsync(path, TestContext.Current.CancellationToken);

        // PdfPig itself may already refuse the nesting; either way the result is an error, never a stack overflow.
        result.IsSuccess.ShouldBeFalse();
    }

    [Fact]
    public async Task MoreThanEightFiltersAreRefused()
    {
        var filters = string.Join(' ', Enumerable.Repeat("/ASCIIHexDecode", 9));
        var path = await Write("lang.pdf", Pdf(new Stream($"/Filter [{filters}]", Encoding.ASCII.GetBytes("41>"))));

        var error = await ReadError(path, new PdfReaderOptions());

        error.MessageKey.ShouldBe(DocumentMessageKeys.StreamFilterChainInvalid);
    }

    [Fact]
    public async Task TheSameContentStreamNamedManyTimesCountsEveryTime()
    {
        // One stream of 1 MB, named 5 times by the page: PdfPig would unpack it 5 times.
        var path = await Write("mehrfach.pdf", Pdf("[5 0 R 5 0 R 5 0 R 5 0 R 5 0 R]", Flate(Megabyte)));

        var error = await ReadError(path, new PdfReaderOptions { MaxStreamBytes = 2 * Megabyte, MaxDocumentBytes = 4 * Megabyte });

        error.MessageKey.ShouldBe(DocumentMessageKeys.UnpackedTooLarge);
        error.Arguments.ShouldBe(["mehrfach.pdf", 4L]);
    }

    [Fact]
    public async Task AContentStreamNamedOnceIsCountedOnce()
    {
        var path = await Write("einmal.pdf", Pdf("[5 0 R]", Flate(Megabyte)));

        var result = await Reader(new PdfReaderOptions { MaxStreamBytes = 2 * Megabyte, MaxDocumentBytes = 3 * Megabyte })
            .ReadAsync(path, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue(result.Error?.MessageKey);
    }

    [Fact]
    public async Task SampleInvoicesStayFarBelowTheDefaultLimits()
    {
        var sample = Path.Combine(AppContext.BaseDirectory, "samples", "invoices", "many-items.pdf");

        var result = await Reader(new PdfReaderOptions { MaxStreamBytes = Megabyte, MaxDocumentBytes = 2 * Megabyte })
            .ReadAsync(sample, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
    }

    private static PdfTextReader Reader(PdfReaderOptions options) => new(options, TimeProvider.System);

    private static Stream Flate(int unpackedBytes) => new("/Filter /FlateDecode", Pack(unpackedBytes));

    private static byte[] Pack(int unpackedBytes)
    {
        using var output = new MemoryStream();
        using (var zip = new ZLibStream(output, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            var zeros = new byte[Megabyte];
            for (var left = unpackedBytes; left > 0; left -= zeros.Length)
            {
                zip.Write(zeros, 0, Math.Min(left, zeros.Length));
            }
        }

        return output.ToArray();
    }

    private static byte[] Pdf(params Stream[] streams) => Pdf("4 0 R", streams);

    private static Stream Raw(string body) => new(body, null);

    /// <summary>
    /// Builds a one-page document. Objects 1 to 3 are catalog, pages and page; object 4 is an empty stream, the page's content
    /// unless <paramref name="contents"/> says otherwise; the streams start at object 5. A stream without data is a plain object.
    /// </summary>
    private static byte[] Pdf(string contents, params Stream[] streams)
    {
        using var file = new MemoryStream();
        var offsets = new List<long>();

        void Write(string text) => file.Write(Encoding.ASCII.GetBytes(text));

        void StartObject(int number)
        {
            offsets.Add(file.Position);
            Write($"{number} 0 obj\n");
        }

        Write("%PDF-1.7\n");
        StartObject(1);
        Write("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
        StartObject(2);
        Write("<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n");
        StartObject(3);
        Write($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] /Contents {contents} >>\nendobj\n");
        StartObject(4);
        Write("<< /Length 0 >>\nstream\n\nendstream\nendobj\n");
        var number = 5;
        foreach (var stream in streams)
        {
            StartObject(number++);
            if (stream.Data is null)
            {
                Write($"{stream.Dictionary}\nendobj\n");
                continue;
            }

            Write($"<< {stream.Dictionary} /Length {stream.Data.Length} >>\nstream\n");
            file.Write(stream.Data);
            Write("\nendstream\nendobj\n");
        }

        var xref = file.Position;
        Write($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets)
        {
            Write($"{offset:D10} 00000 n \n");
        }

        Write($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return file.ToArray();
    }

    private async Task<string> Write(string name, byte[] content)
    {
        var path = Path.Combine(_folder, name);
        await File.WriteAllBytesAsync(path, content, TestContext.Current.CancellationToken);
        return path;
    }

    private static async Task<OperationError> ReadError(string path, PdfReaderOptions options)
    {
        var result = await Reader(options).ReadAsync(path, TestContext.Current.CancellationToken);
        result.IsSuccess.ShouldBeFalse();
        return result.Error!;
    }

    private sealed record Stream(string Dictionary, byte[]? Data);
}
