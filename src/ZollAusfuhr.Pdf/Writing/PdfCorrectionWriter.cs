using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Pdf.Text;

namespace ZollAusfuhr.Pdf.Writing;

/// <summary>Carries out a correction plan on an invoice PDF (see <c>docs/pdf-writer.md</c>).</summary>
public static class PdfCorrectionWriter
{
    /// <summary>Removes and writes the texts of all steps of a plan in one incremental update.</summary>
    /// <param name="pdf">The bytes of the original file.</param>
    /// <param name="plan">The plan; its texts must have been measured with a <see cref="PdfTextMeasurer"/> of the same file.</param>
    /// <param name="name">The file name for messages.</param>
    /// <param name="options">The limits of the reader.</param>
    /// <returns>The corrected file (the original bytes if the plan has no steps), or the reason why it cannot be corrected.</returns>
    public static Result<byte[]> Apply(byte[] pdf, CorrectionPlan plan, string name, PdfReaderOptions options)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        ArgumentNullException.ThrowIfNull(plan);
        return PdfTextWriter.Write(
            pdf, [.. plan.Steps.SelectMany(step => step.Removals)], [.. plan.Steps.SelectMany(step => step.Insertions)], name, options);
    }
}
