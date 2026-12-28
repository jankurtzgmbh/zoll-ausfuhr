using System.Security.Cryptography;
using System.Text;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Tokens;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Pdf.Text;

/// <summary>Works out the fingerprint of the letterhead of a page: the largest picture that reaches into the top quarter of the page.</summary>
internal static class LetterheadReader
{
    // A letterhead may also be one picture of the whole page, with the foot line in it.
    private const double TopPart = 0.75;

    /// <summary>Reads the fingerprint of the letterhead.</summary>
    /// <param name="page">The page.</param>
    /// <returns>The fingerprint, or <see langword="null"/> if there is no such picture. A picture that cannot be read counts as none: the text matters, not the picture.</returns>
    public static string? Read(Page page)
    {
        try
        {
            var picture = page.GetImages()
                .Where(image => image.BoundingBox.Top >= page.Height * TopPart)
                .MaxBy(image => Math.Abs(image.BoundingBox.Width * image.BoundingBox.Height));
            return picture is null ? null : Fingerprint(picture);
        }
#pragma warning disable CA1031 // PdfPig reports damaged pictures with many exception types; the document can still be read.
        catch (Exception)
#pragma warning restore CA1031
        {
            return null;
        }
    }

    private static string Fingerprint(IPdfImage picture)
    {
        // Only Flate is unpacked: its size was checked (StreamLimitCheck), and a program that packs the same picture again must not
        // change the fingerprint. Picture formats such as JPEG count as they are stored.
        var isFlate = picture.ImageDictionary.TryGet(NameToken.Filter, out var filter)
            && (filter is ArrayToken { Data: [NameToken single] } ? single : filter as NameToken)?.Data == NameToken.FlateDecode.Data;
        var content = isFlate && picture.TryGetBytesAsMemory(out var unpacked) ? unpacked.Span : picture.RawBytes;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.ASCII.GetBytes(FormattableString.Invariant($"{picture.WidthInSamples}x{picture.HeightInSamples}:")));
        hash.AppendData(content);
        return Convert.ToHexString(hash.GetHashAndReset())[..LetterheadEntry.FingerprintLength];
    }
}
