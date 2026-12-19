using System.IO.Compression;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Core;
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

    /// <summary>The most filters one stream may chain. Real files use one or two.</summary>
    private const int MaxFilters = 8;

    /// <summary>How deep arrays and object references inside <c>/Filter</c> may nest.</summary>
    private const int MaxFilterDepth = 4;

    /// <summary>The most tokens read for the <c>/Filter</c> of one stream.</summary>
    private const int MaxFilterTokens = 32;

    /// <summary>The most parts the <c>/Contents</c> of one page may have.</summary>
    private const int MaxContentParts = 1000;

    /// <summary>The most intermediate nodes (<c>/Pages</c>) of the page tree.</summary>
    private const int MaxPageTreeNodes = 1000;

    /// <summary>Returns an error for the first violation, or <see langword="null"/> when the document is within the limits.</summary>
    public static OperationError? Check(PdfDocument document, string name, PdfReaderOptions options, CancellationToken cancellationToken)
    {
        var structure = document.Structure;
        var total = 0L;
        var sizes = new Dictionary<long, long>();
        foreach (var reference in structure.CrossReferenceTable.ObjectOffsets.Keys.OrderBy(key => key.ObjectNumber))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (structure.GetObject(reference).Data is not StreamToken stream)
            {
                continue;
            }

            var filters = FilterNames(structure, stream.StreamDictionary);
            if (filters is null)
            {
                return OperationError.Create(ErrorKind.Unsupported, DocumentMessageKeys.StreamFilterChainInvalid, name, reference.ObjectNumber, MaxFilters);
            }

            var size = UnpackedSize(structure, stream, filters, options.MaxStreamBytes, out var unsupported);
            if (unsupported is not null)
            {
                return OperationError.Create(ErrorKind.Unsupported, DocumentMessageKeys.StreamFilterUnsupported, name, unsupported);
            }

            if (size > options.MaxStreamBytes)
            {
                return OperationError.Create(
                    ErrorKind.TooLarge, DocumentMessageKeys.StreamTooLarge, name, reference.ObjectNumber, Megabytes(options.MaxStreamBytes));
            }

            sizes[reference.ObjectNumber] = size;
            total += size;
            if (total > options.MaxDocumentBytes)
            {
                return OperationError.Create(
                    ErrorKind.TooLarge, DocumentMessageKeys.UnpackedTooLarge, name, Megabytes(options.MaxDocumentBytes));
            }
        }

        return CheckPageContents(document, sizes, name, options, cancellationToken);
    }

    /// <summary>
    /// The content of every page is unpacked again whenever the page is read. A page may name the same stream many times in its
    /// <c>/Contents</c>, and many pages may share one stream; so the unpacked size counts once per mention, and all mentions of all
    /// pages together must stay within the limit of the document.
    /// </summary>
    private static OperationError? CheckPageContents(
        PdfDocument document, Dictionary<long, long> sizes, string name, PdfReaderOptions options, CancellationToken cancellationToken)
    {
        var structure = document.Structure;
        var total = 0L;
        var nodes = new Stack<IToken>();
        if (structure.GetObject(structure.Trailer.Root).Data is DictionaryToken catalog && catalog.TryGet(NameToken.Pages, out var root))
        {
            nodes.Push(root);
        }

        var pages = 0;
        var inner = 0;
        while (nodes.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Resolve(structure, nodes.Pop()) is not DictionaryToken node)
            {
                continue;
            }

            // A page tree that names the same node again and again, or itself, has more nodes than any real document.
            if (node.TryGet(NameToken.Kids, out var kids))
            {
                if (++inner > MaxPageTreeNodes)
                {
                    return OperationError.Create(ErrorKind.Invalid, DocumentMessageKeys.Damaged, name);
                }

                foreach (var kid in (Resolve(structure, kids) as ArrayToken)?.Data ?? [])
                {
                    nodes.Push(kid);
                }

                continue;
            }

            if (++pages > options.MaxPages)
            {
                return OperationError.Create(ErrorKind.TooLarge, DocumentMessageKeys.TooManyPages, name, pages, options.MaxPages);
            }

            if (!node.TryGet(NameToken.Contents, out var contents))
            {
                continue;
            }

            var parts = Resolve(structure, contents) is ArrayToken array ? array.Data : [contents];
            if (parts.Count > MaxContentParts)
            {
                return OperationError.Create(ErrorKind.TooLarge, DocumentMessageKeys.UnpackedTooLarge, name, Megabytes(options.MaxDocumentBytes));
            }

            foreach (var part in parts)
            {
                total += part is IndirectReferenceToken stream ? sizes.GetValueOrDefault(stream.Data.ObjectNumber) : 0;
                if (total > options.MaxDocumentBytes)
                {
                    return OperationError.Create(
                        ErrorKind.TooLarge, DocumentMessageKeys.UnpackedTooLarge, name, Megabytes(options.MaxDocumentBytes));
                }
            }
        }

        return null;
    }

    /// <summary>Follows a reference (one level; a reference to a reference is no valid page tree entry).</summary>
    private static IToken? Resolve(Structure structure, IToken token) =>
        token is IndirectReferenceToken reference ? structure.GetObject(reference.Data)?.Data : token;

    private static long Megabytes(long bytes) => (long)Math.Ceiling(bytes / BytesPerMegabyte);

    /// <summary>Unpacks the stream through its filters. Returns the size, or a value above the limit as soon as it is exceeded.</summary>
    private static long UnpackedSize(Structure structure, StreamToken stream, List<string> filters, long limit, out string? unsupported)
    {
        unsupported = null;
        byte[] current = stream.Data.ToArray();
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

    /// <summary>
    /// The names of the filters of a stream, in order. <c>/Filter</c> is a name or an array of names, each possibly stored as its own
    /// object. The tokens are followed without recursion, at most <see cref="MaxFilterDepth"/> levels deep and without visiting an
    /// object twice, so a nested or circular <c>/Filter</c> cannot exhaust the stack. Null if the chain is malformed or longer than
    /// <see cref="MaxFilters"/>.
    /// </summary>
    private static List<string>? FilterNames(Structure structure, DictionaryToken dictionary)
    {
        var names = new List<string>();
        if (!dictionary.TryGet(NameToken.Filter, out var filter))
        {
            return names;
        }

        var seen = new HashSet<IndirectReference>();
        var pending = new Stack<(IToken Token, int Depth)>();
        pending.Push((filter, 0));
        var tokens = 0;
        while (pending.Count > 0)
        {
            var (token, depth) = pending.Pop();
            if (depth > MaxFilterDepth || ++tokens > MaxFilterTokens)
            {
                return null;
            }

            switch (token)
            {
                case NameToken name:
                    names.Add(name.Data);
                    if (names.Count > MaxFilters)
                    {
                        return null;
                    }

                    break;
                case ArrayToken array:
                    // A stack takes the last element first; push backwards to keep the order of the filters.
                    for (var i = array.Data.Count - 1; i >= 0; i--)
                    {
                        pending.Push((array.Data[i], depth + 1));
                    }

                    break;
                case IndirectReferenceToken reference:
                    if (!seen.Add(reference.Data))
                    {
                        return null;
                    }

                    pending.Push((structure.GetObject(reference.Data).Data, depth + 1));
                    break;
                default:
                    names.Add(token.ToString() ?? "?");
                    break;
            }
        }

        return names;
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
