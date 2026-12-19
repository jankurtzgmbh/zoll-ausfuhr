using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Pdf.Text;

namespace ZollAusfuhr.Pdf.Verification;

/// <summary>
/// Checks a corrected invoice PDF independently of the code that wrote it (see <c>docs/pdf-writer.md</c>): the structure of the
/// appended update, and what the file reads as when it is opened again, compared with the original and with the plan.
/// </summary>
public static class CorrectedPdfVerifier
{
    private const int MaxFindingsShown = 5;

    /// <summary>Verifies a corrected file.</summary>
    /// <param name="original">The bytes of the original file.</param>
    /// <param name="corrected">The bytes of the corrected file.</param>
    /// <param name="plan">The plan that was carried out.</param>
    /// <param name="name">The file name for messages.</param>
    /// <param name="options">The limits of the reader.</param>
    /// <returns><see langword="null"/> if the file is as planned, otherwise the error <c>Document_CorrectionCheckFailed</c> with the findings as detail.</returns>
    public static OperationError? Verify(byte[] original, byte[] corrected, CorrectionPlan plan, string name, PdfReaderOptions options)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(corrected);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(options);
        var pages = plan.Steps.SelectMany(step => step.Removals.Select(removal => removal.Page).Concat(step.Insertions.Select(insertion => insertion.Page))).Distinct().ToList();
        List<string> findings;
        try
        {
            findings = UpdateStructureCheck.Check(original, corrected, pages);
            if (findings.Count == 0)
            {
                findings.AddRange(TextFindings(original, corrected, plan, name, options));
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException and not OutOfMemoryException)
        {
            // PdfPig reports damaged files with many exception types; a file that cannot be checked is not verified.
            findings = [$"The file cannot be checked ({exception.GetType().Name}: {exception.Message})."];
        }

        if (findings.Count == 0)
        {
            return null;
        }

        var detail = string.Join(' ', findings.Take(MaxFindingsShown));
        if (findings.Count > MaxFindingsShown)
        {
            detail += $" (and {findings.Count - MaxFindingsShown} more)";
        }

        return OperationError.Create(ErrorKind.Invalid, DocumentMessageKeys.CorrectionCheckFailed, name, 0) with { Detail = detail };
    }

    private static List<string> TextFindings(byte[] original, byte[] corrected, CorrectionPlan plan, string name, PdfReaderOptions options)
    {
        var reader = new PdfTextReader(options, TimeProvider.System);
        var before = reader.Read(original, name, CancellationToken.None);
        var after = reader.Read(corrected, name, CancellationToken.None);
        if (!before.IsSuccess || !after.IsSuccess)
        {
            return [$"The file cannot be read again: {(after.IsSuccess ? before.Error : after.Error)!.MessageKey}."];
        }

        return [.. CorrectionOutcomeCheck.Check(plan, before.Value, after.Value)];
    }
}
