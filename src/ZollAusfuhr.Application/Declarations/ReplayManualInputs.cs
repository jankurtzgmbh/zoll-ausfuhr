using ZollAusfuhr.Application.Validation;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>
/// The inputs of an earlier export that the file of the previous solution does not show and that the user documented by hand
/// (the companion file of a reference case). Each value that is set replaces what the replay would otherwise take from the
/// invoice or from the old file.
/// </summary>
/// <param name="Freight">Freight costs in the invoice currency for an invoice that prints no freight line.</param>
/// <param name="LoadCarriers">The number of load carriers.</param>
/// <param name="RateDay">The day whose customs exchange rate was used.</param>
/// <param name="Packages">The number of packages, if it differs from the sum of the old file.</param>
/// <param name="Repacked">Whether the goods were repacked.</param>
/// <param name="ItemNetMasses">The net masses typed in for item rows that print none.</param>
public sealed record ReplayManualInputs(
    decimal? Freight = null,
    int? LoadCarriers = null,
    DateOnly? RateDay = null,
    int? Packages = null,
    bool Repacked = false,
    IReadOnlyList<ItemNetMassEntry>? ItemNetMasses = null);
