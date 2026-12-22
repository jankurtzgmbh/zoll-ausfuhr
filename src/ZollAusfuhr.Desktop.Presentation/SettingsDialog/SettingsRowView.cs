namespace ZollAusfuhr.Desktop.Presentation.SettingsDialog;

/// <summary>A line of the list of a tab.</summary>
/// <param name="Symbol">The symbol of an entry with a problem, or an empty text.</param>
/// <param name="Title">The name of the entry.</param>
/// <param name="Details">What the list shows beside the name.</param>
public sealed record SettingsRowView(string Symbol, string Title, string Details);
