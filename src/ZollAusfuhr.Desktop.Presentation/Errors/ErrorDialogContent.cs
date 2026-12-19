namespace ZollAusfuhr.Desktop.Presentation.Errors;

/// <summary>The texts of the dialog that replaces a crash. Buttons carry named verbs, never „Ja/Nein“.</summary>
public sealed record ErrorDialogContent
{
    /// <summary>Gets the window caption.</summary>
    public required string Caption { get; init; }

    /// <summary>Gets the heading: what happened.</summary>
    public required string Heading { get; init; }

    /// <summary>Gets the text: what it means and what to do.</summary>
    public required string Text { get; init; }

    /// <summary>Gets the technical details, shown only when the user expands them.</summary>
    public required string Details { get; init; }

    /// <summary>Gets the label of the expander while the details are hidden.</summary>
    public required string ShowDetails { get; init; }

    /// <summary>Gets the label of the expander while the details are shown.</summary>
    public required string HideDetails { get; init; }

    /// <summary>Gets the label of the button that keeps the application running, or <see langword="null"/> if it has to end.</summary>
    public string? ContinueButton { get; init; }

    /// <summary>Gets the label of the button that ends the application.</summary>
    public required string ExitButton { get; init; }
}
