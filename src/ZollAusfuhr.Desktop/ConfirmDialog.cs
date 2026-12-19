using ZollAusfuhr.Desktop.Presentation.Dialogs;

namespace ZollAusfuhr.Desktop;

/// <summary>Asks before something is done that cannot be undone, in a task dialog with named German buttons (<c>docs/ui-guidelines.md</c> 7), never „Ja/Nein“.</summary>
internal static class ConfirmDialog
{
    /// <summary>Asks the question. The cancel button has the focus, so that Enter alone never confirms.</summary>
    /// <returns><see langword="true"/> if the user chose the confirm button.</returns>
    public static bool Ask(IWin32Window? owner, ConfirmContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var confirm = new TaskDialogButton(content.ConfirmButton);
        var cancel = new TaskDialogButton(content.CancelButton);
        var page = new TaskDialogPage
        {
            Caption = content.Caption,
            Heading = content.Heading,
            Text = content.Text,
            Icon = TaskDialogIcon.Warning,
            AllowCancel = true,
        };
        page.Buttons.Add(confirm);
        page.Buttons.Add(cancel);
        page.DefaultButton = cancel;
        var result = owner is null ? TaskDialog.ShowDialog(page) : TaskDialog.ShowDialog(owner, page);
        return result == confirm;
    }
}
