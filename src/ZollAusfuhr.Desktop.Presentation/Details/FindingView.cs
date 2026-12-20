namespace ZollAusfuhr.Desktop.Presentation.Details;

/// <summary>How serious a finding is. The forms colour by it; they do not know the validation of the core.</summary>
public enum FindingLevel
{
    /// <summary>A note; nothing to do.</summary>
    Info = 0,

    /// <summary>A warning; look at it.</summary>
    Warning = 1,

    /// <summary>An error; data are missing or wrong.</summary>
    Error = 2,
}

/// <summary>Where a finding belongs in the data panel.</summary>
public enum FindingTarget
{
    /// <summary>A value that the panel shows (header field or cell of an item); <see cref="FindingView.FieldPath"/> says which.</summary>
    Field = 0,

    /// <summary>The table of items as a whole (a line that was not understood, no items at all). It has no field of its own.</summary>
    ItemTable = 1,

    /// <summary>The document or a part that was skipped; there is no field of an invoice for it.</summary>
    Document = 2,
}

/// <summary>One finding for the list „Prüfung“.</summary>
/// <param name="Severity">The severity.</param>
/// <param name="Symbol">The symbol: ✖ error, ▲ warning, ℹ note.</param>
/// <param name="Word">The word: Fehler, Warnung or Hinweis.</param>
/// <param name="Code">The code, e.g. <c>INV017</c>.</param>
/// <param name="Text">The German text, with the suggestion if there is one.</param>
/// <param name="Target">Where the finding belongs.</param>
/// <param name="FieldPath">The path of the value for <see cref="FindingTarget.Field"/>, otherwise empty.</param>
/// <param name="Place">Where the finding is, in words: „Position 3: Warennummer“, „Positionen“, „Dokument“.</param>
public sealed record FindingView(FindingLevel Severity, string Symbol, string Word, string Code, string Text, FindingTarget Target, string FieldPath, string Place);

/// <summary>Everything the data panel shows about one invoice.</summary>
/// <param name="Index">The position of the invoice in the document, starting at 0.</param>
/// <param name="Number">The invoice number as read.</param>
/// <param name="Header">The values of the header, in the order they are shown.</param>
/// <param name="ItemColumns">The names of the item columns.</param>
/// <param name="ItemColumnPaths">The names of the values in the columns, e.g. <c>hsCode</c>.</param>
/// <param name="Items">The items.</param>
/// <param name="Findings">The findings about this invoice, errors first.</param>
/// <param name="ItemsSummary">The sums of the items as read, e.g. „Summe Wert 838,80 EUR · Eigenmasse 34,6 kg“; empty if no item has a value.</param>
public sealed record InvoiceDetails(
    int Index,
    string Number,
    IReadOnlyList<FieldView> Header,
    IReadOnlyList<string> ItemColumns,
    IReadOnlyList<string> ItemColumnPaths,
    IReadOnlyList<ItemRowView> Items,
    IReadOnlyList<FindingView> Findings,
    string ItemsSummary = "");
