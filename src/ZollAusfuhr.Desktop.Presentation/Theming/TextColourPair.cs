namespace ZollAusfuhr.Desktop.Presentation.Theming;

/// <summary>A text colour on a background colour that the user interface uses together.</summary>
/// <param name="Name">What the pair is used for, for test output.</param>
/// <param name="Text">The text colour.</param>
/// <param name="Background">The background colour.</param>
public sealed record TextColourPair(string Name, Rgb Text, Rgb Background);
