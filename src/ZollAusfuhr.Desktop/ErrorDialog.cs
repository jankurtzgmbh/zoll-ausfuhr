using ZollAusfuhr.Desktop.Presentation.Errors;

namespace ZollAusfuhr.Desktop;

/// <summary>Shows an unexpected error in a task dialog with named German buttons and the details behind an expander.</summary>
internal static class ErrorDialog
{
    /// <summary>Shows the dialog. Ends the application if it cannot continue or the user chooses to end it.</summary>
    public static void Show(Exception exception, bool canContinue)
    {
        var content = UnexpectedErrorPresenter.Describe(exception, canContinue);
        var exit = new TaskDialogButton(content.ExitButton);
        var page = new TaskDialogPage
        {
            Caption = content.Caption,
            Heading = content.Heading,
            Text = content.Text,
            Icon = TaskDialogIcon.Error,
            Expander = new TaskDialogExpander(content.Details)
            {
                CollapsedButtonText = content.ShowDetails,
                ExpandedButtonText = content.HideDetails,
                Position = TaskDialogExpanderPosition.AfterFootnote,
            },
            AllowCancel = content.ContinueButton is not null,
        };
        if (content.ContinueButton is not null)
        {
            var keepRunning = new TaskDialogButton(content.ContinueButton);
            page.Buttons.Add(keepRunning);
            page.DefaultButton = keepRunning;
        }

        page.Buttons.Add(exit);

        TaskDialogButton result;
        try
        {
            result = TaskDialog.ShowDialog(page);
        }
#pragma warning disable CA1031 // If even the dialog fails, the application ends; there is nothing left to show.
        catch (Exception)
#pragma warning restore CA1031
        {
            result = exit;
        }

        if (result == exit)
        {
            Environment.Exit(1);
        }
    }
}
