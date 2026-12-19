using ZollAusfuhr.Desktop.Presentation.Dialogs;
using ZollAusfuhr.Desktop.Presentation.Resources;

namespace ZollAusfuhr.Desktop.Presentation.Tenants;

/// <summary>Decides what happens when the user wants to switch to another tenant while documents are open (<c>docs/ui-guidelines.md</c> 4: nothing is lost silently).</summary>
public static class TenantSwitchPresenter
{
    /// <summary>Gets the confirmation that has to come before switching, or <see langword="null"/> if nothing would be lost.</summary>
    /// <param name="openDocuments">The number of documents in the list, which a switch empties.</param>
    public static ConfirmContent? Confirmation(int openDocuments)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(openDocuments);
        if (openDocuments == 0)
        {
            return null;
        }

        return new ConfirmContent
        {
            Caption = DesktopText.Get("App_Name"),
            Heading = DesktopText.Get("Tenant_SwitchConfirmHeading"),
            Text = openDocuments == 1
                ? DesktopText.Get("Tenant_SwitchConfirmOne")
                : DesktopText.Format("Tenant_SwitchConfirmMany", openDocuments),
            ConfirmButton = DesktopText.Get("Tenant_SwitchConfirmButton"),
            CancelButton = DesktopText.Get("Common_Cancel"),
        };
    }
}
