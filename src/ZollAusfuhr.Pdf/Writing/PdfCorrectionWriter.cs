using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Pdf.Text;
using ZollAusfuhr.Pdf.Verification;

namespace ZollAusfuhr.Pdf.Writing;

/// <summary>Carries out a correction plan on an invoice PDF (see <c>docs/pdf-writer.md</c>).</summary>
public static class PdfCorrectionWriter
{
    /// <summary>Removes and writes the texts of all steps of a plan in one incremental update, then verifies the result.</summary>
    /// <param name="pdf">The bytes of the original file.</param>
    /// <param name="plan">The plan; its texts must have been measured with a <see cref="PdfTextMeasurer"/> of the same file.</param>
    /// <param name="name">The file name for messages.</param>
    /// <param name="options">The limits of the reader.</param>
    /// <param name="fonts">The installed fonts; must be the source the plan was measured with. Null: none.</param>
    /// <param name="usedFonts">Receives a line for every font in which new text was set (name and origin: invoice, installed or bundled).</param>
    /// <returns>The corrected file (the original bytes if the plan has no steps), or the reason why it cannot be corrected.</returns>
    public static Result<byte[]> Apply(byte[] pdf, CorrectionPlan plan, string name, PdfReaderOptions options, IFontSource? fonts = null, List<string>? usedFonts = null)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        ArgumentNullException.ThrowIfNull(plan);
        var corrected = PdfTextWriter.Write(
            pdf, [.. plan.Steps.SelectMany(step => step.Removals)], [.. plan.Steps.SelectMany(step => step.Insertions)], name, options, fonts, usedFonts);
        if (!corrected.IsSuccess || plan.IsEmpty)
        {
            return corrected;
        }

        // The writer checks its own work letter by letter; this second look does not share its code (docs/pdf-writer.md).
        return CorrectedPdfVerifier.Verify(pdf, corrected.Value, plan, name, options) is { } error ? error : corrected;
    }
}
