using System.Buffers.Binary;
using System.IO.Compression;
using Shouldly;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Writer;
using Xunit;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Pdf.Tests.Verification;

namespace ZollAusfuhr.Pdf.Tests.Text;

/// <summary>The letterheads here are invented: pictures of one colour.</summary>
public sealed class LetterheadReaderTests
{
    private static readonly PdfRectangle Head = new(20, 660, 590, 820);
    private static readonly PdfRectangle Foot = new(0, 0, 595, 116);

    [Fact]
    public void TheSameLetterheadHasTheSameFingerprintWhateverStandsBelow()
    {
        var german = Letterhead((Head, 10), (Foot, 20));

        LetterheadEntry.FingerprintOf(german.ShouldNotBeNull()).ShouldBe(german);
        Letterhead((Foot, 30), (Head, 10)).ShouldBe(german);
        Letterhead((Head, 11), (Foot, 20)).ShouldNotBe(german);
    }

    [Fact]
    public void TheLargestPictureAtTheTopCounts()
    {
        Letterhead((new PdfRectangle(10, 800, 30, 820), 50), (Head, 10)).ShouldBe(Letterhead((Head, 10)));
    }

    [Fact]
    public void APictureOfTheWholePageIsALetterhead()
    {
        Letterhead((new PdfRectangle(0, 0, 595, 842), 40)).ShouldNotBeNull();
    }

    [Fact]
    public void WithoutAPictureAtTheTopThereIsNoLetterhead()
    {
        Letterhead().ShouldBeNull();
        Letterhead((Foot, 20)).ShouldBeNull();
    }

    private static string? Letterhead(params (PdfRectangle Place, byte Shade)[] pictures)
    {
        using var builder = new PdfDocumentBuilder();
        var page = builder.AddPage(PageSize.A4);
        foreach (var (place, shade) in pictures)
        {
            page.AddPng(Png(shade), place);
        }

        return CorrectionFixture.Read(builder.Build()).Letterhead;
    }

    // A grey picture of 8 x 4 pixels.
    private static byte[] Png(byte shade)
    {
        using var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        Chunk(png, "IHDR"u8, [0, 0, 0, 8, 0, 0, 0, 4, 8, 2, 0, 0, 0]);
        using var packed = new MemoryStream();
        using (var zlib = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true))
        {
            for (var row = 0; row < 4; row++)
            {
                zlib.WriteByte(0);
                zlib.Write(Enumerable.Repeat(shade, 8 * 3).ToArray());
            }
        }

        Chunk(png, "IDAT"u8, packed.ToArray());
        Chunk(png, "IEND"u8, []);
        return png.ToArray();
    }

    private static void Chunk(MemoryStream png, ReadOnlySpan<byte> type, byte[] data)
    {
        var number = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        png.Write(number);
        byte[] content = [.. type, .. data];
        png.Write(content);
        BinaryPrimitives.WriteUInt32BigEndian(number, Crc32(content));
        png.Write(number);
    }

    private static uint Crc32(byte[] data)
    {
        var crc = uint.MaxValue;
        foreach (var value in data)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc >> 1) ^ ((crc & 1) * 0xEDB88320u);
            }
        }

        return ~crc;
    }
}
