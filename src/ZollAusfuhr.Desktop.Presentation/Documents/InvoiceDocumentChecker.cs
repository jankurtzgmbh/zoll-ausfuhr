using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Desktop.Presentation.Details;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Desktop.Presentation.Documents;

/// <summary>
/// Checks a document with <see cref="InvoiceCheckService"/>, the service behind <c>invoice check</c>, so that the list shows the same
/// statuses as the command line. The reading of the PDF runs on a worker thread; the window stays responsive.
/// </summary>
public sealed class InvoiceDocumentChecker(InvoiceCheckService service, MessageCatalog messages) : IDocumentChecker
{
    /// <inheritdoc/>
    public async Task<DocumentCheck> CheckAsync(string tenantId, string path, ManualInput manual, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(manual);
        var id = TenantId.TryCreate(tenantId);
        if (!id.IsSuccess)
        {
            return new DocumentCheck { ReadProblem = messages.Format(id.Error!) };
        }

        var result = await Task.Run(() => service.CheckAsync(id.Value, path, manual.ToEntries(), cancellationToken), cancellationToken).ConfigureAwait(false);
        return result.IsSuccess ? Summarise(result.Value, messages) : new DocumentCheck { ReadProblem = messages.Format(result.Error!) };
    }

    /// <summary>Counts the findings of a report per invoice and for the whole document.</summary>
    /// <param name="report">The report of the check.</param>
    /// <param name="messages">Gives the German texts of the findings.</param>
    public static DocumentCheck Summarise(InvoiceCheckReport report, MessageCatalog messages)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(messages);
        var (details, documentFindings) = InvoiceDetailsBuilder.Build(report, messages);
        var invoices = report.Read.Document.Invoices;
        var issues = report.Check.Issues;
        var list = new List<InvoiceCheck>(invoices.Count);
        for (var index = 0; index < invoices.Count; index++)
        {
            var prefix = InvoiceFieldNames.Invoice(index, string.Empty);
            var own = issues.Where(issue => issue.Field.StartsWith(prefix, StringComparison.Ordinal)).ToList();
            list.Add(new InvoiceCheck(
                invoices[index].Invoice.Number.Value,
                invoices[index].FirstPage,
                report.Check.Statuses[index] switch
                {
                    InvoiceStatus.Ready => DocumentStatus.Ready,
                    InvoiceStatus.Review => DocumentStatus.Review,
                    _ => DocumentStatus.DataMissing,
                },
                own.Count(issue => issue.Severity == Severity.Error),
                own.Count(issue => issue.Severity == Severity.Warning)));
        }

        return new DocumentCheck
        {
            Invoices = list,
            Marks = Marks(report),
            Details = details,
            DocumentFindings = documentFindings,
            Hints = ManualEntryHints.From(report),
            Pages = report.Read.Text?.Pages.Select(page => new PageSize(page.Width, page.Height)).ToList() ?? [],
            Errors = issues.Count(issue => issue.Severity == Severity.Error),
            Warnings = issues.Count(issue => issue.Severity == Severity.Warning),
        };
    }

    /// <summary>
    /// Turns the places where the values were read into rectangles around the printed text. A place knows the baseline and the left and right
    /// edge of its text; the height comes from the font size of the word there, so the rectangle covers the letters from the top of the capitals to
    /// below the descenders.
    /// </summary>
    /// <param name="report">The report of the check.</param>
    public static IReadOnlyList<SourceMark> Marks(InvoiceCheckReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var invoices = report.Read.Document.Invoices;
        var pages = report.Read.Text?.Pages ?? [];
        var marks = new List<SourceMark>();
        for (var index = 0; index < invoices.Count; index++)
        {
            foreach (var source in invoices[index].Sources)
            {
                var size = FontSizeAt(pages, source);
                var field = InvoiceFieldNames.Invoice(index, source.Field);
                marks.Add(new SourceMark(
                    field,
                    FieldLabels.Describe(source.Field),
                    source.Text,
                    source.Page,
                    source.Left - (MarkPadding * size),
                    source.Top - (Ascent * size),
                    source.Right + (MarkPadding * size),
                    source.Top + (Descent * size)));
            }
        }

        return marks;
    }

    // Upper edge above the baseline and lower edge below it, in font sizes: covers capitals, accents and descenders of common fonts.
    private const double Ascent = 0.95;
    private const double Descent = 0.3;
    private const double MarkPadding = 0.15;
    private const double DefaultFontSize = 9;
    private const double Tolerance = 0.5;

    private static double FontSizeAt(IReadOnlyList<TextPage> pages, ValueSource source)
    {
        var line = pages.FirstOrDefault(page => page.Number == source.Page)?.Lines.FirstOrDefault(line => Math.Abs(line.Top - source.Top) <= Tolerance);
        if (line is null || line.Words.Count == 0)
        {
            return DefaultFontSize;
        }

        var word = line.Words.FirstOrDefault(word => Math.Abs(word.Left - source.Left) <= Tolerance) ?? line.Words[0];
        return word.FontSize > 0 ? word.FontSize : DefaultFontSize;
    }
}
