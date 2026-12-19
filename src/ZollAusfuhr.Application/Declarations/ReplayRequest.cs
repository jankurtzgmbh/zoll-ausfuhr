namespace ZollAusfuhr.Application.Declarations;

/// <summary>
/// What a file of the previous solution (1.0.3) tells about the inputs of an export: the data the user typed in then. It is
/// read from the file by the export target; the application recreates the declaration of the same invoice from it.
/// </summary>
/// <param name="Reference">The reference of the declaration (the number of the first invoice).</param>
/// <param name="PresentationDate">The day on which the goods were presented.</param>
/// <param name="Packages">The number of packages.</param>
/// <param name="GoodsLocationStreet">The street of the goods location.</param>
/// <param name="GoodsLocationPostalCode">The postal code of the goods location.</param>
/// <param name="GoodsLocationCity">The city of the goods location.</param>
/// <param name="Manual">The manual inputs of the earlier export that the file does not show (companion file); <see langword="null"/> if there are none.</param>
public sealed record ReplayRequest(
    string Reference,
    DateOnly PresentationDate,
    int Packages,
    string GoodsLocationStreet,
    string GoodsLocationPostalCode,
    string GoodsLocationCity,
    ReplayManualInputs? Manual = null);
