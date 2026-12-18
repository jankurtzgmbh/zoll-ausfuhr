using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Extraction;

/// <summary>An item row that is still being read.</summary>
internal sealed class ItemDraft(int index, double left, LineItem item)
{
    public int Index { get; } = index;

    /// <summary>Gets the left edge of the first line of the item.</summary>
    public double Left { get; } = left;

    public LineItem Item { get; set; } = item;

    public List<string> Description { get; } = [item.Description];

    /// <summary>Gets the weight lines in the order printed: per unit first, then the whole line.</summary>
    public List<(Mass? Net, Mass? Gross, ValueSource NetSource, ValueSource GrossSource)> Weights { get; } = [];

    public List<PageLine> OriginLines { get; } = [];

    public string Field(string name) => InvoiceFieldNames.Item(Index, name);
}
