using System.IO.Compression;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Tokens;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Pdf.Text;

/// <summary>
/// Checks the unpacked size of all streams in a PDF document before any page is read (threat T1: decompression bomb).
/// PdfPig hands out the raw stream bytes, so the check unpacks them itself with a counter that stops at the limit
/// and never keeps the result. Streams that are read while the document is opened (cross-reference and object
/// streams) are outside this check; they are small in every normal file and bounded by the file size limit.
/// </summary>
internal static class StreamLimitCheck
{
    private const double BytesPerMegabyte = 1024 * 1024;
    private const int BufferSize = 81920;

    /// <summary>Returns an error for the first violation, or <see langword="null"/> when the document is within the limits.</summary>
    public static OperationError? Check(PdfDocument document, string name, PdfReaderOptions options, CancellationToken cancellationToken)
    {
        var structure = document.Structure;
        var total = 0L;
        foreach (var reference in structure.CrossReferenceTable.ObjectOffsets.Keys.OrderBy(key => key.ObjectNumber))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (structure.GetObject(reference).Data is not StreamToken stream)
            {
                continue;
            }

            var size = UnpackedSize(structure, stream, options.MaxStreamBytes, out var unsupported);
            if (unsupported is not null)
            {
                return OperationError.Create(ErrorKind.Unsupported, DocumentMessageKeys.StreamFilterUnsupported, name, unsupported);
            }

            if (size > options.MaxStreamBytes)
            {
                return OperationError.Create(
                    ErrorKind.TooLarge, DocumentMessageKeys.StreamTooLarge, name, reference.ObjectNumber, Megabytes(options.MaxStreamBytes));
            }

            total += size;
            if (total > options.MaxDocumentBytes)
            {
                return OperationError.Create(
                    ErrorKind.TooLarge, DocumentMessageKeys.UnpackedTooLarge, name, Megabytes(options.MaxDocumentBytes));
            }
        }

        return null;
    }

    private static long Megabytes(long bytes) => (long)Math.Ceiling(bytes / BytesPerMegabyte);

    /// <summary>Unpacks the stream through its filters. Returns the size, or a value above the limit as soon as it is exceeded.</summary>
    private static long UnpackedSize(Structure structure, StreamToken stream, long limit, out string? unsupported)
    {
        unsupported = null;
        byte[] current = stream.Data.ToArray();
        var filters = FilterNames(structure, stream.StreamDictionary);
        for (var index = 0; index < filters.Count; index++)
        {
            switch (filters[index])
            {
                case "FlateDecode" or "Fl":
                    var unpacked = Flate(current, limit);
                    if (unpacked.Length > limit)
                    {
                        return unpacked.Length;
                    }

                    current = unpacked;
                    break;
                case "RunLengthDecode" or "RL":
                    current = RunLength(current, limit);
                    if (current.Length > limit)
                    {
                        return current.Length;
                    }

                    break;
                case "ASCIIHexDecode" or "AHx" or "ASCII85Decode" or "A85":
                    // The output is never larger than the input, so PdfPig can do this safely.
                    var filter = structure.FilterProvider.GetNamedFilters([NameToken.Create(filters[index])])[0];
                    current = filter.Decode(current, stream.StreamDictionary, structure.FilterProvider, index).ToArray();
                    break;
                case "Crypt":
                    break;
                case "DCTDecode" or "DCT" or "JPXDecode" or "CCITTFaxDecode" or "CCF" or "JBIG2Decode":
                    // Image formats end the chain. Nobody unpacks them here, so the stored size counts.
                    return current.Length;
                default:
                    unsupported = filters[index];
                    return 0;
            }
        }

        return current.Length;
    }

    private static List<string> FilterNames(Structure structure, DictionaryToken dictionary)
    {
        var names = new List<string>();
        if (!dictionary.TryGet(NameToken.Filter, out var token))
        {
            return names;
        }

        Add(structure, token, names);
        return names;
    }

    private static void Add(Structure structure, IToken token, List<string> names)
    {
        switch (token)
        {
            case NameToken name:
                names.Add(name.Data);
                break;
            case ArrayToken array:
                foreach (var item in array.Data)
                {
                    Add(structure, item, names);
                }

                break;
            case IndirectReferenceToken reference:
                Add(structure, structure.GetObject(reference.Data).Data, names);
                break;
            default:
                names.Add(token.ToString() ?? "?");
                break;
        }
    }

    /// <summary>Unpacks Flate data, but only as far as the limit. A damaged tail ends the count, it is no error here.</summary>
    private static byte[] Flate(byte[] data, long limit)
    {
        using var input = new MemoryStream(data, writable: false);
        using var inflate = new ZLibStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        var buffer = new byte[BufferSize];
        try
        {
            int read;
            while ((read = inflate.Read(buffer, 0, buffer.Length)) > 0)
            {
                // Keep one byte above the limit so the caller sees the overflow; never more.
                output.Write(buffer, 0, read);
                if (output.Length > limit)
                {
                    break;
                }
            }
        }
        catch (InvalidDataException)
        {
            // Damaged compressed data: what was unpacked so far counts. PdfPig fails on it later in its own way.
        }

        return output.ToArray();
    }

    private static byte[] RunLength(byte[] data, long limit)
    {
        using var output = new MemoryStream();
        var position = 0;
        while (position < data.Length && output.Length <= limit)
        {
            var length = data[position++];
            if (length == 128)
            {
                break;
            }

            if (length < 128)
            {
                var count = Math.Min(length + 1, data.Length - position);
                output.Write(data, position, count);
                position += count;
            }
            else if (position < data.Length)
            {
                var value = data[position++];
                for (var i = 0; i < 257 - length; i++)
                {
                    output.WriteByte(value);
                }
            }
        }

        return output.ToArray();
    }
}
