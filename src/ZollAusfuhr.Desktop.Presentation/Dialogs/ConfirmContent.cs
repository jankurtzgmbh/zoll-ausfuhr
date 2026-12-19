namespace ZollAusfuhr.Desktop.Presentation.Dialogs;

/// <summary>The texts of a confirmation for something that cannot be undone. Both buttons carry named verbs, never „Ja/Nein“.</summary>
public sealed record ConfirmContent
{
    /// <summary>Gets the window caption.</summary>
    public required string Caption { get; init; }

    /// <summary>Gets the heading: the question.</summary>
    public required string Heading { get; init; }

    /// <summary>Gets the text: what happens.</summary>
    public required string Text { get; init; }

    /// <summary>Gets the label of the button that does it.</summary>
    public required string ConfirmButton { get; init; }

    /// <summary>Gets the label of the button that leaves everything as it is. It has the focus.</summary>
    public required string CancelButton { get; init; }
}
