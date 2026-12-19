using System.Text.RegularExpressions;
using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.Layouts;

namespace ZollAusfuhr.Application.Extraction;

/// <summary>
/// Reads invoices from the text of a document as described by a layout profile. The engine is generic and
/// deterministic: it only applies the rules of the profile and records where every value was found.
/// </summary>
public static class InvoiceExtractor
{
    /// <summary>Reads all invoices of a document.</summary>
    /// <param name="text">The text of the document.</param>
    /// <param name="profile">The layout profile; it should have passed <see cref="LayoutProfileValidator"/>.</param>
    /// <param name="settings">Settings outside the profile.</param>
    /// <returns>
    /// The invoices and the findings, or an error if no invoice starts in the document or a pattern is unusable.
    /// </returns>
    public static Result<ExtractedDocument> Extract(DocumentText text, LayoutProfile profile, ExtractionSettings settings)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(settings);

        ProfilePatterns patterns;
        try
        {
            patterns = new ProfilePatterns(profile, settings.FreightItemPattern);
        }
        catch (ArgumentException exception)
        {
            return Failure(ExtractionMessageKeys.PatternInvalid, profile, exception);
        }

        try
        {
            return Read(text, profile, patterns, settings);
        }
        catch (RegexMatchTimeoutException exception)
        {
            return Failure(ExtractionMessageKeys.PatternTimeout, profile, exception);
        }
    }

    private static Result<ExtractedDocument> Read(
        DocumentText text, LayoutProfile profile, ProfilePatterns patterns, ExtractionSettings settings)
    {
        var sections = SectionSplitter.Split(text, patterns);
        if (sections.Count == 0)
        {
            return OperationError.Create(ErrorKind.NotFound, ExtractionMessageKeys.NoInvoiceFound, profile.Id.Value);
        }

        var invoices = new List<ExtractedInvoice>();
        var issues = new List<ValidationIssue>();
        for (var sectionIndex = 0; sectionIndex < sections.Count; sectionIndex++)
        {
            var log = new ExtractionLog(invoices.Count);
            if (ReadInvoice(sections[sectionIndex], profile, patterns, settings, log) is { } invoice)
            {
                invoices.Add(invoice);
                issues.AddRange(log.Issues);
            }
            else
            {
                // The index of the next invoice is the same, so the findings must not use it: they would be
                // attributed to an invoice that was read correctly.
                issues.AddRange(log.Issues.Select(issue => issue with { Field = log.Skipped(issue.Field, sectionIndex) }));
            }
        }

        return new ExtractedDocument(invoices, issues);
    }

    private static ExtractedInvoice? ReadInvoice(
        IReadOnlyList<PageLine> section, LayoutProfile profile, ProfilePatterns patterns, ExtractionSettings settings, ExtractionLog log)
    {
        var firstPage = section.First(line => patterns.InvoiceStart!.IsMatch(line.Text)).Page;
        var header = new HeaderValues(section, profile, patterns, log);
        if (header.Number() is not { } number)
        {
            log.Issue(ExtractionIssues.InvoiceNumberMissing, InvoiceFieldNames.Number, firstPage);
            return null;
        }

        var table = new ItemTableReader(profile, patterns, settings, log);
        var items = table.Read(section);
        var (importer, delivery) = new AddressReader(profile, patterns, log).Read(section);
        var currency = table.Currency ?? profile.DefaultCurrency;
        var invoice = new Invoice(number)
        {
            DeliveryNoteNumber = header.DeliveryNoteNumber(),
            Date = header.Date(),
            Incoterm = header.Incoterm(),
            Importer = importer,
            DeliveryAddress = delivery,
            Items = items,
            Freight = table.Freight,
            TotalValue = currency is null ? null : header.Money(HeaderField.TotalValue, InvoiceFieldNames.TotalValue, currency),
            TotalGrossMass = header.Mass(HeaderField.TotalGrossMass, InvoiceFieldNames.TotalGrossMass),
            TotalNetMass = header.Mass(HeaderField.TotalNetMass, InvoiceFieldNames.TotalNetMass),
            GrossMassIncludingLoadCarriers = header.Mass(
                HeaderField.GrossMassInclLoadCarriers, InvoiceFieldNames.GrossMassIncludingLoadCarriers),
            Packages = header.Packages(),
        };

        var statement = new StatementReader(profile, patterns, log).Read(section);
        return new ExtractedInvoice(invoice, firstPage)
        {
            PrintedPreferenceStatement = statement?.Text,
            PrintedPreferenceStatementUnclear = statement is { IsComplete: false },
            Sources = log.Sources,
        };
    }

    private static OperationError Failure(string messageKey, LayoutProfile profile, Exception exception)
    {
        var error = OperationError.Create(ErrorKind.Invalid, messageKey, profile.Id.Value);
        return error with { Detail = exception.Message };
    }
}
