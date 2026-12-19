namespace ZollAusfuhr.Application.Corrections;

/// <summary>The correction planned for one invoice of a document, with what the declaration of the invoice says.</summary>
/// <param name="Index">The position of the invoice in the document, starting at 0.</param>
/// <param name="DeclaredGrossMass">The gross mass including load carriers of the declaration, in kilograms.</param>
/// <param name="Plan">The plan for this invoice.</param>
/// <param name="Input">What the plan was made with.</param>
/// <param name="Group">The positions of all invoices of the declaration.</param>
public sealed record PlannedInvoice(int Index, decimal DeclaredGrossMass, CorrectionPlan Plan, CorrectionInput Input, IReadOnlyList<int> Group);
