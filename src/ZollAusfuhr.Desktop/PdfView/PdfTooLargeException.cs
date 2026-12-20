namespace ZollAusfuhr.Desktop.PdfView;

/// <summary>A PDF is over the limits of the view (<c>PdfLimits</c>): file, page count or page size. The view says so instead of "cannot be shown".</summary>
internal sealed class PdfTooLargeException : Exception
{
    public PdfTooLargeException()
    {
    }

    public PdfTooLargeException(string message)
        : base(message)
    {
    }

    public PdfTooLargeException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
