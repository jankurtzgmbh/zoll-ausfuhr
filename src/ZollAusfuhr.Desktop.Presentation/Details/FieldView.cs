using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Desktop.Presentation.Details;

/// <summary>One value of the invoice as the data panel shows it, with the worst finding about it.</summary>
/// <param name="Path">The path of the value in the document, e.g. <c>invoices[0].items[2].hsCode</c>. It is the same path the marks in the PDF carry.</param>
/// <param name="Label">The German name of the value, e.g. „Warennummer“.</param>
/// <param name="Value">The value as read, formatted; a dash if nothing was read.</param>
/// <param name="IsMissing">Whether nothing was read for the value.</param>
/// <param name="Finding">The worst severity of the findings about the value, or <see langword="null"/> if there is none.</param>
/// <param name="Symbol">The symbol of the worst finding (✖, ▲ or ℹ), empty without a finding. The symbol always comes with the text, never colour alone.</param>
/// <param name="ToolTip">The findings about the value, one per line; empty without a finding.</param>
public sealed record FieldView(string Path, string Label, string Value, bool IsMissing, Severity? Finding, string Symbol, string ToolTip)
{
    /// <summary>Gets the text for a cell: the symbol of the finding in front of the value.</summary>
    public string CellText => Symbol.Length > 0 ? Symbol + " " + Value : Value;
}

/// <summary>One item (position) of the invoice: its values in the order of the columns.</summary>
/// <param name="Index">The position of the item in the invoice, starting at 0.</param>
/// <param name="Cells">The values, in the order of <see cref="InvoiceDetails.ItemColumns"/>.</param>
public sealed record ItemRowView(int Index, IReadOnlyList<FieldView> Cells);
