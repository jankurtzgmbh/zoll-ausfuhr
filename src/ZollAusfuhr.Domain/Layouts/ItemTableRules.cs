namespace ZollAusfuhr.Domain.Layouts;

/// <summary>Reads the item table of an invoice. Positions are in points from the left page edge.</summary>
public sealed record ItemTableRules
{
    /// <summary>Gets the pattern of the first line of the table heading.</summary>
    public string StartPattern { get; init; } = string.Empty;

    /// <summary>Gets the pattern of the first line after the table.</summary>
    public string EndPattern { get; init; } = string.Empty;

    /// <summary>
    /// Gets the pattern of the first line of an item with the groups <c>position</c>, <c>itemNumber</c>,
    /// <c>description</c>, <c>unitPrice</c>, <c>quantity</c> and <c>total</c>; optional groups are
    /// <c>priceUnit</c>, <c>unit</c>, <c>currency</c> and <c>hsCode</c>.
    /// </summary>
    public string RowPattern { get; init; } = string.Empty;

    /// <summary>
    /// Gets the pattern of the first line of a set heading with the group <c>position</c>; empty if the invoices have none. A set heading is a
    /// row without a price that stands for a set which exists on paper only: its components follow as rows with positions such as
    /// <c>7-1</c>. The heading and its text lines are no item; the components are.
    /// </summary>
    public string SetHeaderPattern { get; init; } = string.Empty;

    /// <summary>Gets the position left of which an item line must start.</summary>
    public double RowStartMaxLeft { get; init; } = 100;

    /// <summary>
    /// Gets the pattern of a weight line with the groups <c>net</c> and <c>gross</c> and the optional group
    /// <c>description</c>. Its first match in an item is the weight per unit, the second the weight of the line.
    /// </summary>
    public string WeightPattern { get; init; } = string.Empty;

    /// <summary>Gets the position right of which a line is read as origin or preference mark.</summary>
    public double OriginMinLeft { get; init; } = 350;

    /// <summary>Gets the text that marks an item as preferential, e.g. <c>EU</c>.</summary>
    public string PreferentialMark { get; init; } = string.Empty;

    /// <summary>Gets the text that marks an item as non-preferential, e.g. <c>NU</c>.</summary>
    public string NonPreferentialMark { get; init; } = string.Empty;

    /// <summary>Gets how far right of the item start a line must begin to continue the description.</summary>
    public double ContinuationMinIndent { get; init; } = 30;
}
