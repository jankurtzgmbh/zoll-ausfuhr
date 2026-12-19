namespace ZollAusfuhr.Application.Ports;

/// <summary>Message keys that document readers use in their <see cref="Domain.Common.OperationError"/> results.</summary>
public static class DocumentMessageKeys
{
    /// <summary>The file does not exist. Argument: file name.</summary>
    public const string NotFound = "Document_NotFound";

    /// <summary>The file exceeds the size limit. Arguments: file name, limit in megabytes.</summary>
    public const string TooLarge = "Document_TooLarge";

    /// <summary>The document has more pages than allowed. Arguments: file name, page count, limit.</summary>
    public const string TooManyPages = "Document_TooManyPages";

    /// <summary>A stream of the document is larger than allowed once unpacked. Arguments: file name, object number, limit in megabytes.</summary>
    public const string StreamTooLarge = "Document_StreamTooLarge";

    /// <summary>All streams of the document together are larger than allowed once unpacked. Arguments: file name, limit in megabytes.</summary>
    public const string UnpackedTooLarge = "Document_UnpackedTooLarge";

    /// <summary>A stream uses a compression that cannot be checked. Arguments: file name, filter name.</summary>
    public const string StreamFilterUnsupported = "Document_StreamFilterUnsupported";

    /// <summary>The filters of a stream are nested too deep, circular or more than allowed. Arguments: file name, object number, most filters allowed.</summary>
    public const string StreamFilterChainInvalid = "Document_StreamFilterChainInvalid";

    /// <summary>The document is password protected. Argument: file name.</summary>
    public const string Protected = "Document_Protected";

    /// <summary>The file is damaged or not a PDF document. Argument: file name.</summary>
    public const string Damaged = "Document_Damaged";

    /// <summary>Reading took longer than allowed. Arguments: file name, limit in seconds.</summary>
    public const string Timeout = "Document_Timeout";

    /// <summary>Correcting the file (opening, writing and checking) took longer than allowed. Arguments: file name, limit in seconds.</summary>
    public const string CorrectionTimeout = "Document_CorrectionTimeout";

    /// <summary>The file could not be opened (access denied, in use, …). Argument: file name.</summary>
    public const string Unreadable = "Document_Unreadable";

    /// <summary>The text to be changed does not stand at the expected place. Arguments: file name, page, text.</summary>
    public const string TextNotFound = "Document_TextNotFound";

    /// <summary>The file is built in a way that cannot be corrected (rotated page, unusual structure). Argument: file name.</summary>
    public const string NotCorrectable = "Document_NotCorrectable";

    /// <summary>A page to be corrected holds text that is read but not seen (render mode, clipping, transparency). Arguments: file name, page.</summary>
    public const string HiddenText = "Document_HiddenText";

    /// <summary>A new text cannot be written, neither in the font of the invoice nor in the replacement font. Arguments: file name, page, text.</summary>
    public const string TextNotWritable = "Document_TextNotWritable";

    /// <summary>The corrected file, read again, differs from the original in more than the corrected places. Arguments: file name, page (0 for the whole file).</summary>
    public const string CorrectionCheckFailed = "Document_CorrectionCheckFailed";
}
