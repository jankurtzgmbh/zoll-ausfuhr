using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Pdf.Text;

namespace ZollAusfuhr.Pdf.Writing;

/// <summary>Opens invoice PDFs for correction with the PdfPig based reader, measurer and writer of this assembly.</summary>
/// <param name="options">The limits of the reader.</param>
/// <param name="timeProvider">The clock of the reader's timeout.</param>
/// <param name="fonts">Finds the installed fonts for text that the font of the invoice cannot show.</param>
public sealed class PdfCorrectionEngine(PdfReaderOptions options, TimeProvider timeProvider, IFontSource fonts) : IPdfCorrectionEngine
{
    private readonly PdfTextReader reader = new(options, timeProvider);

    /// <inheritdoc/>
    public async Task<Result<IPdfCorrectionSession>> OpenAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var name = Path.GetFileName(path);
        var content = await reader.ReadFileAsync(path, name, cancellationToken).ConfigureAwait(false);
        if (!content.IsSuccess)
        {
            return content.Error!;
        }

        var text = reader.Read(content.Value, name, cancellationToken);
        if (!text.IsSuccess)
        {
            return text.Error!;
        }

        var measurer = PdfTextMeasurer.Open(content.Value, name, fonts);
        if (!measurer.IsSuccess)
        {
            return measurer.Error!;
        }

        return new Session(content.Value, text.Value, measurer.Value, name, options, reader, fonts);
    }

    private sealed class Session(byte[] original, DocumentText text, PdfTextMeasurer measurer, string name, PdfReaderOptions options, PdfTextReader reader, IFontSource fonts)
        : IPdfCorrectionSession
    {
        public byte[] Original => original;

        public DocumentText Text => text;

        public ITextMeasurer Measurer => measurer;

        public Result<CorrectedPdf> Apply(CorrectionPlan plan)
        {
            var used = new List<string>();
            var corrected = PdfCorrectionWriter.Apply(original, plan, name, options, fonts, used);
            return corrected.IsSuccess ? new CorrectedPdf(corrected.Value, used) : corrected.Error!;
        }

        public Result<DocumentText> ReadText(byte[] corrected) => reader.Read(corrected, name, CancellationToken.None);

        public void Dispose() => measurer.Dispose();
    }
}
