namespace ZollAusfuhr.Desktop.Presentation.OpenExports;

/// <summary>An open export that the user cleared.</summary>
/// <param name="InvoiceNumbers">The invoice numbers of the declaration.</param>
/// <param name="Imported">Whether the customs software has the declaration.</param>
public sealed record ClearedExport(IReadOnlyList<string> InvoiceNumbers, bool Imported);
