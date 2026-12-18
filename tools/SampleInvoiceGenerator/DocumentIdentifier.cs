using System.Security.Cryptography;
using System.Text;

namespace ZollAusfuhr.Tools.SampleInvoiceGenerator;

/// <summary>
/// Replaces the random file identifier in the trailer by one derived from the content,
/// so that generating the same document twice gives identical files.
/// </summary>
internal static class DocumentIdentifier
{
    private const int HexLength = 32;
    private static readonly byte[] Marker = Encoding.ASCII.GetBytes("/ID [ <");

    public static void Stabilise(byte[] pdf)
    {
        var first = pdf.AsSpan().LastIndexOf(Marker);
        if (first < 0)
        {
            throw new InvalidOperationException("The PDF trailer has no file identifier.");
        }

        first += Marker.Length;
        var second = first + HexLength + 2;
        if (second + HexLength >= pdf.Length || pdf[first + HexLength] != (byte)'>' || pdf[second - 1] != (byte)'<')
        {
            throw new InvalidOperationException("The file identifier in the PDF trailer has an unexpected form.");
        }

        pdf.AsSpan(first, HexLength).Fill((byte)'0');
        pdf.AsSpan(second, HexLength).Fill((byte)'0');
        var hex = Encoding.ASCII.GetBytes(Convert.ToHexString(SHA256.HashData(pdf)));
        hex.AsSpan(0, HexLength).CopyTo(pdf.AsSpan(first));
        hex.AsSpan(HexLength, HexLength).CopyTo(pdf.AsSpan(second));
    }
}
