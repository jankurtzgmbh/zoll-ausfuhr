using ZollAusfuhr.Desktop.Presentation.Dialogs;
using ZollAusfuhr.Desktop.Presentation.Resources;

namespace ZollAusfuhr.Desktop.Presentation.Documents;

/// <summary>Decides what is asked before documents are removed from the list (<c>docs/ui-guidelines.md</c> 4: removing needs a confirmation).</summary>
public static class DocumentRemovePresenter
{
    /// <summary>Gets the confirmation for removing <paramref name="documents"/> documents.</summary>
    /// <param name="documents">How many documents are selected.</param>
    public static ConfirmContent Confirmation(int documents)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(documents, 1);
        return new ConfirmContent
        {
            Caption = DesktopText.Get("App_Name"),
            Heading = documents == 1 ? DesktopText.Get("Documents_RemoveConfirmOne") : DesktopText.Format("Documents_RemoveConfirmMany", documents),
            Text = DesktopText.Get("Documents_RemoveConfirmText"),
            ConfirmButton = DesktopText.Get("Documents_RemoveConfirmButton"),
            CancelButton = DesktopText.Get("Common_Cancel"),
        };
    }
}
