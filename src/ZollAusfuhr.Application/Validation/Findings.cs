using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Application.Validation;

/// <summary>Collects the findings of a validation run; every finding belongs to one invoice of the document.</summary>
internal sealed class Findings
{
    private readonly List<ValidationIssue> _issues = [];

    public IReadOnlyList<ValidationIssue> Issues => _issues;

    public void Add(IssueDefinition definition, int invoice, string field, params object[] arguments) =>
        _issues.Add(definition.For(InvoiceFieldNames.Invoice(invoice, field), arguments));

    public void AddWithSuggestion(string suggestion, IssueDefinition definition, int invoice, string field, params object[] arguments) =>
        _issues.Add(definition.For(InvoiceFieldNames.Invoice(invoice, field), arguments) with { Suggestion = suggestion });
}
