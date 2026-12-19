namespace ZollAusfuhr.Pdf.Text;

/// <summary>Limits for reading PDF documents (threat T1: malformed or malicious files).</summary>
public sealed record PdfReaderOptions
{
    /// <summary>Gets the maximum file size in bytes.</summary>
    public long MaxFileBytes { get; init; } = 20 * 1024 * 1024;

    /// <summary>Gets the maximum number of pages.</summary>
    public int MaxPages { get; init; } = 200;

    /// <summary>Gets the maximum unpacked size of one stream in bytes.</summary>
    public long MaxStreamBytes { get; init; } = 50 * 1024 * 1024;

    /// <summary>Gets the maximum unpacked size of all streams of one document in bytes.</summary>
    public long MaxDocumentBytes { get; init; } = 200 * 1024 * 1024;

    /// <summary>Gets how long reading one document may take.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Gets how long the correction of one document may take, from opening it to the last check of the result.</summary>
    public TimeSpan CorrectionTimeout { get; init; } = TimeSpan.FromSeconds(120);

    /// <summary>Gets the vertical distance in points within which words belong to the same line.</summary>
    public double LineTolerance { get; init; } = 3.0;
}
