namespace ZollAusfuhr.Desktop.Presentation.SettingsDialog;

/// <summary>An entry of a pick list.</summary>
/// <param name="Value">The value that is stored.</param>
/// <param name="Text">What the list shows.</param>
public sealed record SettingsChoice(string Value, string Text);
