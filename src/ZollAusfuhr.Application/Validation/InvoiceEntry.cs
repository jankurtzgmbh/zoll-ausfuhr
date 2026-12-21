namespace ZollAusfuhr.Application.Validation;

/// <summary>What the user gave by hand for the declaration of one invoice; a value that is <see langword="null"/> was not given.</summary>
/// <param name="Invoice">The number of the invoice, which names its declaration (the first invoice of a declaration is its reference).</param>
/// <param name="Packages">The number of packages (Colli).</param>
/// <param name="LoadCarriers">The number of load carriers; 0 means loose packages.</param>
/// <param name="Freight">The freight in the currency of the invoice, for an invoice that prints none.</param>
public sealed record InvoiceEntry(string Invoice, int? Packages = null, int? LoadCarriers = null, decimal? Freight = null);
