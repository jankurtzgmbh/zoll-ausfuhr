using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Tenants;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Desktop.Presentation.SettingsDialog;

/// <summary>A tab of the settings with a list of entries and the values of the chosen one.</summary>
public abstract class SettingsTab
{
    private protected SettingsTab(string section, string textPrefix, MessageCatalog messages)
    {
        Section = section;
        TextPrefix = textPrefix;
        Messages = messages;
    }

    /// <summary>Gets the name of the list in the settings file, e.g. <c>goodsLocations</c>.</summary>
    public string Section { get; }

    /// <summary>Gets the title of the tab.</summary>
    public string Title => DesktopText.Get(TextPrefix + "_Title");

    /// <summary>Gets the sentence above the list.</summary>
    public string Intro => DesktopText.Get(TextPrefix + "_Intro");

    /// <summary>Gets the head of the column with the names.</summary>
    public string TitleColumn => DesktopText.Get(TextPrefix + "_ColTitle");

    /// <summary>Gets the head of the column with the details.</summary>
    public string DetailsColumn => DesktopText.Get(TextPrefix + "_ColDetails");

    /// <summary>Gets the chosen entry, or -1.</summary>
    public int Selected { get; private protected set; } = -1;

    /// <summary>Gets the lines of the list.</summary>
    public abstract IReadOnlyList<SettingsRowView> Rows { get; }

    /// <summary>Gets the values of the chosen entry; without one they are empty and cannot be entered.</summary>
    public abstract IReadOnlyList<SettingsFieldView> Fields { get; }

    private protected string TextPrefix { get; }

    private protected MessageCatalog Messages { get; }

    private protected IReadOnlyList<ValidationIssue> Issues { get; private set; } = [];

    /// <summary>Raised when an entry was added, removed or changed.</summary>
    internal event EventHandler? Edited;

    /// <summary>Chooses an entry.</summary>
    /// <param name="row">The line of the list; a line that does not exist chooses nothing.</param>
    public void Select(int row) => Selected = row >= 0 && row < Rows.Count ? row : -1;

    /// <summary>Adds an entry and chooses it.</summary>
    public abstract void Add();

    /// <summary>Removes the chosen entry and chooses its neighbour.</summary>
    public abstract void Remove();

    /// <summary>Changes a value of the chosen entry.</summary>
    /// <param name="field">The name of the value.</param>
    /// <param name="value">The value as entered.</param>
    public abstract void SetValue(string field, string value);

    internal void ShowIssues(IReadOnlyList<ValidationIssue> issues) => Issues = [.. issues.Where(Owns)];

    internal bool Owns(ValidationIssue issue) => issue.Field.StartsWith(Section, StringComparison.Ordinal);

    /// <summary>Finds the entry and the value a finding belongs to.</summary>
    /// <returns>The line (-1 for the whole list) and the name of the value (empty for the whole entry).</returns>
    internal abstract (int Row, string Field) Locate(ValidationIssue issue);

    /// <summary>Names the place of a finding in words.</summary>
    internal abstract string Place(int row, string field);

    /// <summary>Describes the changes of this tab, one sentence per changed value or per new or removed entry.</summary>
    internal abstract IEnumerable<string> Describe(IReadOnlyList<SettingsChange> changes);

    private protected void OnEdited() => Edited?.Invoke(this, EventArgs.Empty);

    private protected static string Symbol(Severity severity) =>
        DesktopText.Get(severity == Severity.Error ? "Documents_SymbolMissing" : "Documents_SymbolReview");
}
