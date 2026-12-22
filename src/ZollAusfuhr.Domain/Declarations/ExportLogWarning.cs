namespace ZollAusfuhr.Domain.Declarations;

/// <summary>A warning that the user accepted for a declaration, as it was shown (part of an <see cref="ExportLogEntry"/>).</summary>
/// <param name="Code">The code of the warning (docs/validation-codes.md).</param>
/// <param name="InvoiceNumbers">The invoices of the declaration that the warning is about; all of them if it is about the declaration as a whole.</param>
/// <param name="Text">The text the user saw. It is kept because the wording and the values behind it can change later.</param>
public sealed record ExportLogWarning(string Code, IReadOnlyList<string> InvoiceNumbers, string Text);
