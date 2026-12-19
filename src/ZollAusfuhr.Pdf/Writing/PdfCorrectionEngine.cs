using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Pdf.Text;

namespace ZollAusfuhr.Pdf.Writing;

/// <summary>Opens invoice PDFs for correction with the PdfPig based reader, measurer and writer of this assembly.</summary>
/// <param name="options">The limits of the reader; <see cref="PdfReaderOptions.CorrectionTimeout"/> bounds the whole correction.</param>
/// <param name="timeProvider">The clock of the timeouts.</param>
/// <param name="fonts">Finds the installed fonts for text that the font of the invoice cannot show.</param>
public sealed class PdfCorrectionEngine(PdfReaderOptions options, TimeProvider timeProvider, IFontSource fonts) : IPdfCorrectionEngine
{
    private readonly PdfTextReader reader = new(options, timeProvider);

    /// <inheritdoc/>
    public async Task<Result<IPdfCorrectionSession>> OpenAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var name = Path.GetFileName(path);
        var clock = new Deadline(timeProvider, options.CorrectionTimeout, name);
        var content = await reader.ReadFileAsync(path, name, cancellationToken).ConfigureAwait(false);
        if (!content.IsSuccess)
        {
            return content.Error!;
        }

        var opened = await clock.RunAsync(() => Open(content.Value, name, clock, cancellationToken), cancellationToken).ConfigureAwait(false);
        return opened;
    }

    private Result<IPdfCorrectionSession> Open(byte[] content, string name, Deadline clock, CancellationToken cancellationToken)
    {
        var text = reader.Read(content, name, cancellationToken, refuseEncrypted: true);
        if (!text.IsSuccess)
        {
            return text.Error!;
        }

        var measurer = PdfTextMeasurer.Open(content, name, fonts);
        if (!measurer.IsSuccess)
        {
            return measurer.Error!;
        }

        return new Session(content, text.Value, measurer.Value, name, options, reader, fonts, clock);
    }

    /// <summary>
    /// The time left for one correction. PdfPig cannot be cancelled, so each step runs on the thread pool and is abandoned when
    /// the time is up; it works on bytes in memory, holds no file handle and ends on its own.
    /// </summary>
    private sealed class Deadline(TimeProvider timeProvider, TimeSpan limit, string name)
    {
        private readonly long started = timeProvider.GetTimestamp();

        public async Task<Result<T>> RunAsync<T>(Func<Result<T>> work, CancellationToken cancellationToken)
        {
            var left = Left();
            if (left <= TimeSpan.Zero)
            {
                return Expired();
            }

            try
            {
                return await Task.Run(work, cancellationToken).WaitAsync(left, timeProvider, cancellationToken).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                return Expired();
            }
        }

        private TimeSpan Left() => limit - timeProvider.GetElapsedTime(started);

        private OperationError Expired() =>
            OperationError.Create(ErrorKind.Invalid, DocumentMessageKeys.CorrectionTimeout, name, (long)limit.TotalSeconds);
    }

    private sealed class Session(
        byte[] original, DocumentText text, PdfTextMeasurer measurer, string name, PdfReaderOptions options, PdfTextReader reader, IFontSource fonts, Deadline clock)
        : IPdfCorrectionSession
    {
        public byte[] Original => original;

        public DocumentText Text => text;

        public ITextMeasurer Measurer => measurer;

        public Task<Result<CorrectedPdf>> ApplyAsync(CorrectionPlan plan, CancellationToken cancellationToken) => clock.RunAsync(
            () =>
            {
                var used = new List<string>();
                var corrected = PdfCorrectionWriter.Apply(original, plan, name, options, fonts, used);
                return corrected.IsSuccess ? new CorrectedPdf(corrected.Value, used) : Result.Fail<CorrectedPdf>(corrected.Error!);
            },
            cancellationToken);

        public Task<Result<DocumentText>> ReadTextAsync(byte[] corrected, CancellationToken cancellationToken) =>
            clock.RunAsync(() => reader.Read(corrected, name, cancellationToken, refuseEncrypted: true), cancellationToken);

        public void Dispose() => measurer.Dispose();
    }
}
