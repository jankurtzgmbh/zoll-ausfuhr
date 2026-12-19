namespace ZollAusfuhr.Tools.DesktopScreenshots;

/// <summary>One screenshot: a form in a fixed state at a fixed size.</summary>
/// <param name="FileName">Name of the PNG file, without folder.</param>
/// <param name="Size">Size of the window in logical pixels.</param>
/// <param name="CreateForm">Builds the form in its state.</param>
internal sealed record Scenario(string FileName, Size Size, Func<Form> CreateForm);
