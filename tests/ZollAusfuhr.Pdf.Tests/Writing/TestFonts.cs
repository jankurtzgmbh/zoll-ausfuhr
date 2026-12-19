using System.Buffers.Binary;
using System.Text;
using ZollAusfuhr.Application.Ports;

namespace ZollAusfuhr.Pdf.Tests.Writing;

/// <summary>Fonts for tests: Noto Sans under another name, with chosen embedding permission.</summary>
internal static class TestFonts
{
    public static byte[] Noto()
    {
        using var stream = typeof(ZollAusfuhr.Pdf.Text.PdfTextReader).Assembly.GetManifestResourceStream("ZollAusfuhr.Pdf.NotoSans-Regular.ttf")!;
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    /// <summary>Noto Sans with the <c>fsType</c> of its OS/2 table set.</summary>
    public static byte[] NotoWithFsType(ushort fsType)
    {
        var bytes = Noto();
        var count = BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(4));
        for (var i = 0; i < count; i++)
        {
            var entry = 12 + (i * 16);
            if (Encoding.ASCII.GetString(bytes, entry, 4) == "OS/2")
            {
                var offset = (int)BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(entry + 8));
                BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(offset + 8), fsType);
                return bytes;
            }
        }

        throw new InvalidOperationException("No OS/2 table.");
    }

    /// <summary>A font source that has one program for every name.</summary>
    public sealed class Source(byte[] program) : IFontSource
    {
        private readonly Dictionary<string, InstalledFont> found = [];

        public InstalledFont? Find(string fontName) =>
            found.TryGetValue(fontName, out var font) ? font : found[fontName] = new InstalledFont(fontName, program);
    }
}
