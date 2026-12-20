namespace ZollAusfuhr.Application.Validation;

/// <summary>A preference statement the user chose by hand for an invoice, in place of the default text of the destination country.</summary>
/// <param name="Invoice">The number of the invoice; <see langword="null"/> for every invoice of the document that has no entry of its own.</param>
/// <param name="Text">The statement as it is printed on the invoice.</param>
public sealed record PreferenceStatementEntry(string? Invoice, string Text);
