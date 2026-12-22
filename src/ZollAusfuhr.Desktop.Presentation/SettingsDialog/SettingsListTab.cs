using System.Globalization;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Tenants;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Desktop.Presentation.SettingsDialog;

/// <summary>The common part of the tabs: a list of entries that are described by <see cref="SettingsField{T}"/>.</summary>
/// <typeparam name="T">The type of the entries.</typeparam>
public abstract class SettingsListTab<T> : SettingsTab
    where T : class
{
    private const int LongestValue = 80;

    private readonly List<T> entries;

    private protected SettingsListTab(string section, string textPrefix, MessageCatalog messages, IReadOnlyList<T> entries)
        : base(section, textPrefix, messages)
    {
        this.entries = [.. entries];
        Selected = this.entries.Count > 0 ? 0 : -1;
    }

    /// <inheritdoc/>
    public override IReadOnlyList<SettingsRowView> Rows =>
        [.. entries.Select((entry, row) => new SettingsRowView(RowSymbol(row), NameOf(entry), DetailsOf(entry)))];

    /// <inheritdoc/>
    public override IReadOnlyList<SettingsFieldView> Fields => [.. Definitions.Select(View)];

    internal IReadOnlyList<T> Entries => entries;

    private protected abstract IReadOnlyList<SettingsField<T>> Definitions { get; }

    /// <inheritdoc/>
    public override void Add()
    {
        entries.Add(NewEntry());
        Selected = entries.Count - 1;
        OnEdited();
    }

    /// <inheritdoc/>
    public override void Remove()
    {
        if (Selected < 0)
        {
            return;
        }

        entries.RemoveAt(Selected);
        Selected = Math.Min(Selected, entries.Count - 1);
        OnEdited();
    }

    /// <inheritdoc/>
    public override void SetValue(string field, string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var definition = Definitions.Single(d => d.Name == field);
        if (Selected < 0 || definition.Read(entries[Selected]) == value)
        {
            return;
        }

        entries[Selected] = definition.Write(entries[Selected], value);
        AfterWrite(entries, Selected, field);
        OnEdited();
    }

    internal override (int Row, string Field) Locate(ValidationIssue issue)
    {
        // „goodsLocations[2].street“: the line and the value; „goodsLocations“ alone means the whole list.
        var rest = issue.Field[Section.Length..];
        var end = rest.IndexOf(']', StringComparison.Ordinal);
        if (end < 0 || !int.TryParse(rest.AsSpan(1, end - 1), NumberStyles.None, CultureInfo.InvariantCulture, out var row) || row >= entries.Count)
        {
            return (-1, string.Empty);
        }

        var name = rest[(end + 1)..].TrimStart('.');
        var known = Definitions.FirstOrDefault(d => name == d.Name || name.StartsWith(d.Name + "[", StringComparison.Ordinal));
        return (row, known?.Name ?? FieldOf(issue, entries[row]));
    }

    internal override string Place(int row, string field)
    {
        if (row < 0 || row >= entries.Count)
        {
            return Title;
        }

        var name = NameOf(entries[row]);
        return field.Length == 0 ? name : DesktopText.Format("Settings_Place", name, DesktopText.Get(Definitions.Single(d => d.Name == field).LabelKey));
    }

    internal override IEnumerable<string> Describe(IReadOnlyList<SettingsChange> changes)
    {
        foreach (var change in changes.Where(c => c.Section == Section))
        {
            var definition = Definitions.Single(d => d.Name == change.Field);
            if (change.Kind == SettingsChangeKind.Changed)
            {
                yield return DesktopText.Format(
                    TextPrefix + "_Changed", change.Entry, DesktopText.Get(definition.LabelKey), Display(definition, change.Old), Display(definition, change.New));
            }
            else if (definition == Definitions[0])
            {
                // A new or removed entry is one sentence; its first value names it.
                yield return DesktopText.Format(TextPrefix + (change.Kind == SettingsChangeKind.Added ? "_Added" : "_Removed"), change.Entry);
            }
        }
    }

    private protected abstract T NewEntry();

    private protected abstract string NameOf(T entry);

    private protected abstract string DetailsOf(T entry);

    /// <summary>Finds the value for a finding about a whole entry.</summary>
    private protected abstract string FieldOf(ValidationIssue issue, T entry);

    /// <summary>Lets a tab adapt the other entries to a changed value.</summary>
    private protected virtual void AfterWrite(IList<T> all, int row, string field)
    {
    }

    private static string Display(SettingsField<T> definition, string? value)
    {
        var text = definition.Kind switch
        {
            SettingsInputKind.Check => DesktopText.Get(value == SettingsFieldView.Yes ? "Settings_Yes" : "Settings_No"),
            SettingsInputKind.Choice => definition.Choices.FirstOrDefault(c => c.Value == value)?.Text ?? value,
            _ => value,
        };
        return string.IsNullOrEmpty(text)
            ? DesktopText.Get("Settings_Empty")
            : DesktopText.Format("Settings_Value", text.Length > LongestValue ? text[..LongestValue] + "…" : text);
    }

    private SettingsFieldView View(SettingsField<T> definition)
    {
        var view = new SettingsFieldView
        {
            Name = definition.Name,
            Label = DesktopText.Get(definition.LabelKey),
            Kind = definition.Kind,
            Choices = definition.Choices,
        };
        if (Selected < 0)
        {
            return view;
        }

        var entry = entries[Selected];
        var value = definition.Read(entry);
        return view with
        {
            Value = value,
            Enabled = definition.Enabled(entry),
            Hint = definition.Hint(entry),
            Problem = string.Join(Environment.NewLine, ProblemsOf(definition.Name)),

            // A value written into the file by hand that the list does not know is shown as it is, not replaced by another one.
            Choices = definition.Kind == SettingsInputKind.Choice && definition.Choices.All(c => c.Value != value)
                ? [.. definition.Choices, new SettingsChoice(value, value)]
                : definition.Choices,
        };
    }

    private IEnumerable<string> ProblemsOf(string field) =>
        from issue in Issues
        where issue.Severity != Severity.Info && Locate(issue) == (Selected, field)
        select DesktopText.Format("Settings_Problem", Symbol(issue.Severity), Messages.Format(issue));

    private string RowSymbol(int row)
    {
        var severities = Issues.Where(issue => issue.Severity != Severity.Info && Locate(issue).Row == row).Select(issue => issue.Severity).ToList();
        return severities.Count == 0 ? string.Empty : Symbol(severities.Contains(Severity.Error) ? Severity.Error : Severity.Warning);
    }
}
