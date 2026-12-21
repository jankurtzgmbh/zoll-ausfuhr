using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Tests.Validation;

/// <summary>
/// The check of one declaration of a document that is declared invoice by invoice (replay): the document is reduced to the invoice of the
/// reference only if exactly one invoice carries it, so that the export can still tell an ambiguous reference from a clear one.
/// </summary>
public sealed class InvoiceCheckScopeTests
{
    private static readonly Tenant PerInvoice = ValidationFixtures.Tenant(tenant => tenant with
    {
        Rules = tenant.Rules with { ShipmentDeclaration = ShipmentDeclarationMode.OneDeclarationPerInvoice },
    });

    private static ExtractedDocument Document(params string[] numbers) => new(
        [.. numbers.Select(number => ValidationFixtures.Extracted(ValidationFixtures.Invoice(number)))],
        [.. numbers.Select((_, index) => new ValidationIssue(Severity.Warning, "EXT010", "Key", $"invoices[{index}].number", [index]))]);

    [Fact]
    public void TheInvoiceOfTheReferenceIsKeptAsTheFirstWithItsOwnFindings()
    {
        var scoped = InvoiceCheckService.Scope(Document("R-1", "R-2", "R-3"), PerInvoice, "R-2");

        scoped.Invoices.ShouldHaveSingleItem().Invoice.Number.Value.ShouldBe("R-2");
        var issue = scoped.Issues.ShouldHaveSingleItem();
        issue.Field.ShouldBe("invoices[0].number");
        issue.Arguments.ShouldBe([1]);
    }

    [Fact]
    public void AReferenceThatTwoInvoicesCarryLeavesTheDocumentWholeSoThatTheExportCallsItAmbiguous()
    {
        var document = Document("R-1", "R-2", "R-1");

        var scoped = InvoiceCheckService.Scope(document, PerInvoice, "R-1");

        // Before, the document was reduced to the first R-1, and the check of the export for a second one could never see it.
        scoped.ShouldBeSameAs(document);
        scoped.Invoices.Count(extracted => extracted.Invoice.Number.Value == "R-1").ShouldBe(2);
    }

    [Fact]
    public void AnUnknownReferenceOrADocumentDeclaredAsAWholeIsLeftAsItIs()
    {
        var document = Document("R-1", "R-2");

        InvoiceCheckService.Scope(document, PerInvoice, "R-9").ShouldBeSameAs(document);
        InvoiceCheckService.Scope(document, ValidationFixtures.Tenant(), "R-1").ShouldBeSameAs(document);
        InvoiceCheckService.Scope(document, PerInvoice, null).ShouldBeSameAs(document);
    }
}
