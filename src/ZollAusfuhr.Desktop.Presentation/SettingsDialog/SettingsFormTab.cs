using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Tenants;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Desktop.Presentation.SettingsDialog;

/// <summary>The common part of the tabs without a list: single values of the tenant, described by <see cref="SettingsField{T}"/>.</summary>
public abstract class SettingsFormTab : SettingsTab
{
    private const int LongestValue = 80;

    private readonly TenantDraft draft;

    // What was typed in but cannot be read, by the name of the value. The draft keeps the last value that could be read.
    private readonly Dictionary<string, (string Text, string Message)> unreadable = new(StringComparer.Ordinal);

    private protected SettingsFormTab(string section, string textPrefix, MessageCatalog messages, TenantDraft draft)
        : base(section, textPrefix, messages) => this.draft = draft;

    /// <inheritdoc/>
    public override bool HasList => false;

    /// <inheritdoc/>
    public override IReadOnlyList<SettingsRowView> Rows => [];

    /// <inheritdoc/>
    public override IReadOnlyList<SettingsFieldView> Fields => [.. Definitions.Select(View)];

    internal override IReadOnlyList<(string Field, string Message)> Unreadable =>
        [.. unreadable.Select(entry => (entry.Key, entry.Value.Message))];

    private protected abstract IReadOnlyList<SettingsField<Tenant>> Definitions { get; }

    private protected Tenant Tenant => draft.Value;

    /// <inheritdoc/>
    public override void Add()
    {
    }

    /// <inheritdoc/>
    public override void Remove()
    {
    }

    /// <inheritdoc/>
    public override void SetValue(string field, string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var definition = Definitions.Single(d => d.Name == field);
        if (definition.Problem(value) is { } problem)
        {
            unreadable[field] = (value, problem);
            OnEdited();
            return;
        }

        var readable = unreadable.Remove(field);
        if (definition.Read(draft.Value) != value)
        {
            draft.Value = definition.Write(draft.Value, value);
        }
        else if (!readable)
        {
            return;
        }

        OnEdited();
    }

    internal override bool Owns(ValidationIssue issue) => Definitions.Any(d => Matches(issue.Field, d.Name)) || FieldOf(issue) is not null;

    internal override (int Row, string Field) Locate(ValidationIssue issue) =>
        (-1, FieldOf(issue) ?? Definitions.FirstOrDefault(d => Matches(issue.Field, d.Name))?.Name ?? string.Empty);

    internal override string Place(int row, string field) =>
        field.Length == 0 ? Title : DesktopText.Format("Settings_Place", Title, DesktopText.Get(Definitions.Single(d => d.Name == field).LabelKey));

    internal override IEnumerable<string> Describe(IReadOnlyList<SettingsChange> changes)
    {
        foreach (var change in changes.Where(c => c.Kind == SettingsChangeKind.Changed))
        {
            // Names as in the findings: „contact.email“, but „displayName“ without a section.
            var name = change.Section == SettingsComparer.General ? change.Field : change.Section + "." + change.Field;
            if (Definitions.FirstOrDefault(d => d.Name == name) is { } definition)
            {
                yield return DesktopText.Format(
                    "Settings_Value_Changed", DesktopText.Get(definition.LabelKey), Display(definition, change.Old), Display(definition, change.New));
            }
        }
    }

    /// <summary>Finds the value of a finding that does not carry the name of the value.</summary>
    private protected virtual string? FieldOf(ValidationIssue issue) => null;

    private static bool Matches(string field, string name) =>
        field == name || (field.StartsWith(name, StringComparison.Ordinal) && field.Length > name.Length && field[name.Length] == '[');

    private static string Display(SettingsField<Tenant> definition, string? value)
    {
        var text = definition.Kind == SettingsInputKind.Choice ? definition.Choices.FirstOrDefault(c => c.Value == value)?.Text ?? value : value;
        return string.IsNullOrEmpty(text)
            ? DesktopText.Get("Settings_Empty")
            : DesktopText.Format("Settings_Value", text.Length > LongestValue ? text[..LongestValue] + "…" : text);
    }

    private SettingsFieldView View(SettingsField<Tenant> definition)
    {
        var typed = unreadable.TryGetValue(definition.Name, out var entry);
        var value = typed ? entry.Text : definition.Read(draft.Value);
        var problems = Issues
            .Where(issue => issue.Severity != Severity.Info && Locate(issue).Field == definition.Name)
            .Select(issue => DesktopText.Format("Settings_Problem", Symbol(issue.Severity), Messages.Format(issue)));
        if (typed)
        {
            problems = problems.Prepend(DesktopText.Format("Settings_Problem", Symbol(Severity.Error), entry.Message));
        }

        return new SettingsFieldView
        {
            Name = definition.Name,
            Group = definition.Group,
            Label = DesktopText.Get(definition.LabelKey),
            Kind = definition.Kind,
            Value = value,
            Enabled = definition.Enabled(draft.Value),
            Hint = definition.Hint(draft.Value),
            Problem = string.Join(Environment.NewLine, problems),

            // A value written into the file by hand that the list does not know is shown as it is, not replaced by another one.
            Choices = definition.Kind == SettingsInputKind.Choice && definition.Choices.All(c => c.Value != value)
                ? [.. definition.Choices, new SettingsChoice(value, value)]
                : definition.Choices,
        };
    }
}
