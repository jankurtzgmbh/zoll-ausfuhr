namespace ZollAusfuhr.Domain.Declarations;

/// <summary>A customs exchange rate as it was used for a declaration (part of an <see cref="ExportLogEntry"/>).</summary>
/// <param name="Currency">The ISO 4217 code.</param>
/// <param name="UnitsPerEuro">Units of the currency per euro, as published.</param>
/// <param name="ValidFrom">The first day the rate applies.</param>
/// <param name="ValidTo">The last day the rate applies.</param>
public sealed record ExportLogRate(string Currency, decimal UnitsPerEuro, DateOnly ValidFrom, DateOnly ValidTo);
