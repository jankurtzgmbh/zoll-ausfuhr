using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Desktop.Presentation.SettingsDialog;

/// <summary>A finding of the check with the place it belongs to.</summary>
/// <param name="Symbol">The symbol of the severity.</param>
/// <param name="Place">The entry and value in words.</param>
/// <param name="Text">What is wrong.</param>
/// <param name="Severity">The severity.</param>
/// <param name="Tab">The tab, or -1 if the value is not in this window.</param>
/// <param name="Row">The entry in the tab, or -1.</param>
/// <param name="Field">The value of the entry, or an empty text.</param>
public sealed record SettingsFindingView(string Symbol, string Place, string Text, Severity Severity, int Tab, int Row, string Field);
