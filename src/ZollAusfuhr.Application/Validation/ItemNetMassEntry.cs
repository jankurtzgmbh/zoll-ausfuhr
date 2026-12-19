namespace ZollAusfuhr.Application.Validation;

/// <summary>A net mass given by hand for one item row of an invoice that prints none.</summary>
/// <param name="Invoice">The number of the invoice; <see langword="null"/> if the document holds one invoice only.</param>
/// <param name="Position">The position of the row as printed on the invoice.</param>
/// <param name="Kilograms">The net mass of the row (all pieces of the row) in kilograms.</param>
public sealed record ItemNetMassEntry(string? Invoice, string Position, decimal Kilograms);
