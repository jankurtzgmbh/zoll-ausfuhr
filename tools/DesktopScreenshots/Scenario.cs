namespace ZollAusfuhr.Tools.DesktopScreenshots;

/// <summary>One screenshot: a form in a fixed state at a fixed size.</summary>
/// <param name="FileName">Name of the PNG file, without folder.</param>
/// <param name="Size">Size of the window in logical pixels.</param>
/// <param name="CreateForm">Builds the form in its state.</param>
/// <param name="Prepare">What is done with the shown form before the picture is taken, e.g. selecting a document; the tool waits until the PDF view is drawn.</param>
internal sealed record Scenario(string FileName, Size Size, Func<Form> CreateForm, Action<Form>? Prepare = null);
