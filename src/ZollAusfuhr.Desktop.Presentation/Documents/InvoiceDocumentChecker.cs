using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Validation;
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
    public async Task<DocumentCheck> CheckAsync(string tenantId, string path, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var id = TenantId.TryCreate(tenantId);
        if (!id.IsSuccess)
        {
            return new DocumentCheck { ReadProblem = messages.Format(id.Error!) };
        }

        var result = await Task.Run(() => service.CheckAsync(id.Value, path, cancellationToken), cancellationToken).ConfigureAwait(false);
        return result.IsSuccess ? Summarise(result.Value) : new DocumentCheck { ReadProblem = messages.Format(result.Error!) };
    }

    /// <summary>Counts the findings of a report per invoice and for the whole document.</summary>
    /// <param name="report">The report of the check.</param>
    public static DocumentCheck Summarise(InvoiceCheckReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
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
            Errors = issues.Count(issue => issue.Severity == Severity.Error),
            Warnings = issues.Count(issue => issue.Severity == Severity.Warning),
        };
    }
}
