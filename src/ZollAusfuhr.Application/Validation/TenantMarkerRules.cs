using System.Text;
using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Validation;

/// <summary>
/// Warns if no marker text of the tenant is in a document (specification 3.1): the invoice may belong to another tenant. This is a
/// check, not a detection, and it looks at the whole document, because a letterhead need not be repeated on every page.
/// </summary>
internal static class TenantMarkerRules
{
    public static void Check(ExtractedDocument document, DocumentText text, Tenant tenant, Findings findings)
    {
        var markers = tenant.MarkerTexts.Select(Flatten).Where(marker => marker.Length > 0).ToList();
        if (markers.Count == 0)
        {
            return;
        }

        var content = Flatten(string.Concat(text.Pages.SelectMany(page => page.Lines).SelectMany(line => line.Words).Select(word => word.Text)));
        if (markers.Exists(marker => content.Contains(marker, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        // On every invoice, so that each of them has to be reviewed and each declaration logs the accepted warning.
        for (var index = 0; index < document.Invoices.Count; index++)
        {
            findings.Add(InvoiceIssues.TenantMarkerNotFound, index, InvoiceFieldNames.Number, tenant.DisplayName);
        }
    }

    // Where a PDF puts its spaces says little about what is printed ("GmbH&Co." or "GmbH & Co."), so white space does not count.
    private static string Flatten(string text) => string.Concat(text.Normalize(NormalizationForm.FormKC).Where(character => !char.IsWhiteSpace(character)));
}
