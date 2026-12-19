using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Application.Ports;

/// <summary>Opens an invoice PDF for correction: the bytes are read once, and everything that follows works on those bytes.</summary>
public interface IPdfCorrectionEngine
{
    /// <summary>Reads a file into memory and opens it.</summary>
    /// <param name="path">The path of the file.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The open file, or an error (not found, too large, protected, damaged, …). Never throws for a bad file.</returns>
    Task<Result<IPdfCorrectionSession>> OpenAsync(string path, CancellationToken cancellationToken);
}

/// <summary>An invoice PDF held in memory, with what is needed to plan, carry out and check a correction.</summary>
public interface IPdfCorrectionSession : IDisposable
{
    /// <summary>Gets the bytes of the original file.</summary>
    byte[] Original { get; }

    /// <summary>Gets the text of the original file, read from <see cref="Original"/>.</summary>
    DocumentText Text { get; }

    /// <summary>Gets the measurer for the planner; it measures the way the writer will write.</summary>
    ITextMeasurer Measurer { get; }

    /// <summary>Carries out a plan and verifies the result a second time.</summary>
    /// <param name="plan">The plan, made with <see cref="Measurer"/>.</param>
    /// <returns>The corrected file (the original bytes if the plan has no steps), or the reason why it cannot be corrected.</returns>
    Result<byte[]> Apply(CorrectionPlan plan);

    /// <summary>Reads the text of a corrected file.</summary>
    /// <param name="corrected">The bytes of the file.</param>
    /// <returns>The text, or an error.</returns>
    Result<DocumentText> ReadText(byte[] corrected);
}
