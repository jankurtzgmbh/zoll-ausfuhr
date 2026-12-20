using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Desktop.Presentation.Details;

/// <summary>The two views of the data panel.</summary>
public enum DetailsTab
{
    /// <summary>The values of the header.</summary>
    Header = 0,

    /// <summary>The table of items.</summary>
    Items = 1,
}

/// <summary>Everything the data panel shows. The control only lays it out.</summary>
public sealed record DetailsState
{
    /// <summary>Gets the sentence shown instead of the data: nothing selected, still checking, not readable. Empty if data are shown.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>Gets whether <see cref="Message"/> reports a problem (shown with the problem symbol).</summary>
    public bool MessageIsProblem { get; init; }

    /// <summary>Gets whether an invoice is shown.</summary>
    public bool HasInvoice { get; init; }

    /// <summary>Gets the invoices of the document, for the picker; the picker is only shown for more than one.</summary>
    public IReadOnlyList<string> InvoiceChoices { get; init; } = [];

    /// <summary>Gets the invoice shown, starting at 0.</summary>
    public int InvoiceIndex { get; init; }

    /// <summary>Gets the view shown.</summary>
    public DetailsTab Tab { get; init; }

    /// <summary>Gets the text of the tab with the items, e.g. „Positionen (12)“.</summary>
    public string ItemsTabText { get; init; } = string.Empty;

    /// <summary>Gets the values of the header.</summary>
    public IReadOnlyList<FieldView> Header { get; init; } = [];

    /// <summary>Gets the names of the item columns.</summary>
    public IReadOnlyList<string> ItemColumns { get; init; } = [];

    /// <summary>Gets the items.</summary>
    public IReadOnlyList<ItemRowView> Items { get; init; } = [];

    /// <summary>Gets the findings: those of the invoice shown, then those of the document, errors first.</summary>
    public IReadOnlyList<FindingView> Findings { get; init; } = [];

    /// <summary>Gets the line above the findings, e.g. „2 Befunde“ or „Keine Befunde. Die Rechnung ist bereit.“.</summary>
    public string FindingsSummary { get; init; } = string.Empty;

    /// <summary>Gets the path of the value selected, or <see langword="null"/>.</summary>
    public string? SelectedField { get; init; }

    /// <summary>Gets a note below the findings, e.g. why a finding has no place in the PDF. Empty if there is none.</summary>
    public string Note { get; init; } = string.Empty;

    /// <summary>Gets the accessible name of the panel.</summary>
    public string AccessibleName { get; init; } = string.Empty;

    /// <summary>Gets the worst severity of the invoice shown, or <see langword="null"/> without findings.</summary>
    public Severity? Worst => Findings.Count == 0 ? null : Findings.Max(finding => finding.Severity);
}
