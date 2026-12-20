using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Resources;

namespace ZollAusfuhr.Desktop.Presentation.Details;

/// <summary>
/// The data panel right of the PDF view: header values, items and findings of the invoice selected in the list (plan D5). A value with a
/// finding carries the symbol of the finding; a double click on a finding selects the value and the place in the PDF. The presenter only
/// arranges what the check found; it checks nothing itself.
/// </summary>
public sealed class DetailsPresenter
{
    private static readonly string[] ItemFallbacks =
        [InvoiceFieldNames.Position, InvoiceFieldNames.ItemNumber, InvoiceFieldNames.Description];

    private DocumentCheck? check;
    private string message = DesktopText.Get("Details_NothingSelected");
    private bool messageIsProblem;
    private int invoice;
    private string? selected;
    private string note = string.Empty;

    /// <summary>Raised when <see cref="State"/> changed.</summary>
    public event EventHandler? Changed;

    /// <summary>
    /// Raised when the user picked another invoice of the document in the picker. The window then makes it the active invoice of the list and
    /// the PDF view as well, so that all three always show the same one.
    /// </summary>
    public event EventHandler<int>? InvoiceChosen;

    /// <summary>Gets the position of the invoice shown in its document, or <see langword="null"/> while the panel shows no invoice.</summary>
    public int? ActiveInvoice => check is not null && message.Length == 0 ? invoice : null;

    /// <summary>Gets what the panel shows now.</summary>
    public DetailsState State => BuildState();

    /// <summary>Shows the sentence for an empty panel: no document selected.</summary>
    public void Clear()
    {
        check = null;
        SetMessage(DesktopText.Get("Details_NothingSelected"), problem: false);
    }

    /// <summary>Shows a document, at the invoice of the line that is selected.</summary>
    /// <param name="status">Where the document stands.</param>
    /// <param name="documentCheck">What the check found, or <see langword="null"/> until it is checked.</param>
    /// <param name="invoiceIndex">The invoice of an invoice line; <see langword="null"/> for the line of the document, which is its first invoice.</param>
    public void Show(DocumentStatus status, DocumentCheck? documentCheck, int? invoiceIndex)
    {
        var sameDocument = ReferenceEquals(check, documentCheck) && documentCheck is not null;
        check = documentCheck;
        if (documentCheck is null)
        {
            SetMessage(
                DesktopText.Get(status == DocumentStatus.NotChecked ? "Details_NotChecked" : "Details_Checking"),
                problem: status == DocumentStatus.NotChecked);
            return;
        }

        if (documentCheck.ReadProblem is { } problem)
        {
            SetMessage(DesktopText.Format("Details_Unreadable", problem), problem: true);
            return;
        }

        if (documentCheck.Details.Count == 0)
        {
            SetMessage(DesktopText.Get("Details_NoInvoice"), problem: true);
            return;
        }

        message = string.Empty;
        messageIsProblem = false;
        var target = Math.Clamp(invoiceIndex ?? 0, 0, documentCheck.Details.Count - 1);
        if (!sameDocument || target != invoice)
        {
            selected = null;
            note = string.Empty;
        }

        invoice = target;
        OnChanged();
    }

    /// <summary>Shows another invoice of the same document (the picker).</summary>
    /// <param name="index">The invoice, starting at 0.</param>
    public void SelectInvoice(int index)
    {
        if (check is null || index < 0 || index >= check.Details.Count || index == invoice)
        {
            return;
        }

        invoice = index;
        selected = null;
        note = string.Empty;
        OnChanged();
        InvoiceChosen?.Invoke(this, index);
    }

    /// <summary>Selects a value.</summary>
    /// <param name="field">The path of the value, e.g. <c>invoices[0].items[2].hsCode</c>; <see langword="null"/> selects nothing.</param>
    /// <returns>The paths whose marks the PDF view should show, best first; empty if the value has none (the form then calls <see cref="NoMarkFound"/>).</returns>
    public IReadOnlyList<string> SelectField(string? field)
    {
        note = string.Empty;
        if (field is null)
        {
            selected = null;
            OnChanged();
            return [];
        }

        selected = field;
        OnChanged();
        return RevealPaths(field);
    }

    /// <summary>Goes to the place of a finding: its value, or for a finding without a value a note why there is no place.</summary>
    /// <param name="finding">The finding.</param>
    /// <returns>The paths whose marks the PDF view should show, as for <see cref="SelectField"/>.</returns>
    public IReadOnlyList<string> Jump(FindingView finding)
    {
        ArgumentNullException.ThrowIfNull(finding);
        switch (finding.Target)
        {
            case FindingTarget.Field:
                return SelectField(finding.FieldPath);
            case FindingTarget.ItemTable:
                selected = null;
                note = DesktopText.Get("Details_NoMarkTable");
                break;
            default:
                selected = null;
                note = DesktopText.Get("Details_NoMarkDocument");
                break;
        }

        OnChanged();
        return [];
    }

    /// <summary>Tells the presenter that the PDF has no mark for the value selected (it was not read, or the page cannot be marked).</summary>
    public void NoMarkFound()
    {
        if (selected is null)
        {
            return;
        }

        var label = FindField(selected)?.Label ?? selected;
        note = DesktopText.Format("Details_NoMark", label);
        OnChanged();
    }

    /// <summary>Gets the paths that can show the place of a value in the PDF: the value itself and, for an item, the values of its row that are always printed.</summary>
    /// <param name="field">The path of the value.</param>
    public static IReadOnlyList<string> RevealPaths(string field)
    {
        ArgumentNullException.ThrowIfNull(field);
        var dot = field.LastIndexOf('.');
        if (!field.Contains(".items[", StringComparison.Ordinal) || dot < 0)
        {
            return [field];
        }

        var row = field[..dot];
        return [field, .. ItemFallbacks.Select(name => row + "." + name).Where(path => path != field)];
    }

    private FieldView? FindField(string path)
    {
        var details = check?.Details.ElementAtOrDefault(invoice);
        return details?.Header.FirstOrDefault(field => field.Path == path)
            ?? details?.Items.SelectMany(item => item.Cells).FirstOrDefault(field => field.Path == path);
    }

    private void SetMessage(string text, bool problem)
    {
        message = text;
        messageIsProblem = problem;
        selected = null;
        note = string.Empty;
        OnChanged();
    }

    private DetailsState BuildState()
    {
        if (check is null || message.Length > 0)
        {
            return new DetailsState
            {
                Message = message,
                MessageIsProblem = messageIsProblem,
                AccessibleName = DesktopText.Format("Details_AccessibleEmpty", message),
            };
        }

        var details = check.Details[invoice];
        var findings = details.Findings.Concat(check.DocumentFindings).ToList();
        return new DetailsState
        {
            HasInvoice = true,
            InvoiceChoices = [.. check.Details.Select((item, index) => DesktopText.Format("Details_InvoicePickerItem", item.Number, check.Invoices[index].FirstPage))],
            InvoiceIndex = invoice,
            Title = DesktopText.Format("Details_Title", details.Number),
            ItemsHeading = DesktopText.Format("Details_ItemsHeading", details.Items.Count),
            ItemsSummary = details.ItemsSummary,
            Header = details.Header,
            ItemColumns = details.ItemColumns,
            Items = details.Items,
            Findings = findings,
            FindingsSummary = findings.Count switch
            {
                0 => DesktopText.Get("Details_FindingsNone"),
                1 => DesktopText.Get("Details_FindingsOne"),
                _ => DesktopText.Format("Details_FindingsMany", findings.Count),
            },
            SelectedField = selected,
            Note = note,
            AccessibleName = DesktopText.Format("Details_AccessibleInvoice", details.Number, findings.Count),
        };
    }

    private void OnChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
