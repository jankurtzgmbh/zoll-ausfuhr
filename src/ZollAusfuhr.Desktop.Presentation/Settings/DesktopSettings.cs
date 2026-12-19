namespace ZollAusfuhr.Desktop.Presentation.Settings;

/// <summary>
/// The settings of one user of the desktop application, kept on the machine in <c>%APPDATA%\Zoll-Ausfuhr\desktop.json</c>
/// (specification 3.4). Later steps add the window size and column widths. Never holds business data.
/// </summary>
public sealed record DesktopSettings
{
    /// <summary>Gets the code of the tenant that was open last. The selection offers it first.</summary>
    public string? LastTenant { get; init; }
}
