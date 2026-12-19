using ZollAusfuhr.Desktop.Presentation.Resources;

namespace ZollAusfuhr.Desktop.Presentation.Errors;

/// <summary>
/// Describes an unexpected error for the user (last line of defence at the composition root). The message is German
/// and free of technical terms; the technical details are only behind „Details anzeigen“ (<c>docs/ui-guidelines.md</c> 5).
/// </summary>
public static class UnexpectedErrorPresenter
{
    /// <summary>Builds the dialog for an unexpected error.</summary>
    /// <param name="exception">The error.</param>
    /// <param name="canContinue">Whether the application can keep running (error on the user interface thread) or has to end.</param>
    public static ErrorDialogContent Describe(Exception exception, bool canContinue)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return new ErrorDialogContent
        {
            Caption = DesktopText.Get("App_Name"),
            Heading = DesktopText.Get("Error_Heading"),
            Text = DesktopText.Get(canContinue ? "Error_TextContinue" : "Error_TextExit"),
            Details = exception.ToString(),
            ShowDetails = DesktopText.Get("Error_ShowDetails"),
            HideDetails = DesktopText.Get("Error_HideDetails"),
            ContinueButton = canContinue ? DesktopText.Get("Error_Continue") : null,
            ExitButton = DesktopText.Get("Error_Exit"),
        };
    }
}
