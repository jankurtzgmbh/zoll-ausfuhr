using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Declarations;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>The declaration files of a document, created but not written.</summary>
/// <param name="Check">The invoices as read and checked.</param>
/// <param name="BuildIssues">Findings of the declaration (<c>EXP001</c> and following), for all declarations.</param>
/// <param name="Files">The files in the order of the declarations; empty if the export is blocked.</param>
/// <param name="WarningsUnconfirmed">The declarations could be built, but warnings remain that the user has not accepted.</param>
public sealed record DeclarationPreparation(
    InvoiceCheckReport Check, IReadOnlyList<ValidationIssue> BuildIssues, IReadOnlyList<SerializedDeclaration> Files, bool WarningsUnconfirmed = false)
{
    /// <summary>Gets the declarations behind <see cref="Files"/>, in the same order; empty if the export is blocked.</summary>
    public IReadOnlyList<ExportDeclaration> Declarations { get; init; } = [];
}
