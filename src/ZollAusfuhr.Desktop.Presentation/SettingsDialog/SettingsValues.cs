using ZollAusfuhr.Application.Tenants;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Desktop.Presentation.SettingsDialog;

/// <summary>Builds the descriptions of the single values of the tenant, one method per kind of value.</summary>
/// <param name="Group">The heading of the group the values belong to.</param>
internal sealed record SettingsValues(string Group)
{
    public SettingsField<Tenant> Text(string name, Func<Tenant, string> read, Func<Tenant, string, Tenant> write, string? hintKey = null) =>
        Field(name, SettingsInputKind.Text, read, write, hintKey);

    public SettingsField<Tenant> LongText(string name, Func<Tenant, string> read, Func<Tenant, string, Tenant> write, string? hintKey = null) =>
        Field(name, SettingsInputKind.LongText, read, write, hintKey);

    public SettingsField<Tenant> Lines(
        string name, Func<Tenant, IEnumerable<string>> read, Func<Tenant, string[], Tenant> write, string? hintKey = null) =>
        Field(name, SettingsInputKind.Lines, t => string.Join(Environment.NewLine, read(t)), (t, v) => write(t, SettingsText.Lines(v)), hintKey);

    public SettingsField<Tenant> Choice(
        string name, IReadOnlyList<SettingsChoice> choices, Func<Tenant, string> read, Func<Tenant, string, Tenant> write, string? hintKey = null) =>
        Field(name, SettingsInputKind.Choice, read, write, hintKey) with { Choices = choices };

    public SettingsField<Tenant> Number(string name, Func<Tenant, decimal> read, Func<Tenant, decimal, Tenant> write, string? hintKey = null) =>
        Text(name, t => SettingsText.Number(read(t)), (t, v) => SettingsText.TryNumber(v, out var number) ? write(t, number) : t, hintKey) with
        {
            Problem = v => SettingsText.TryNumber(v, out _) ? null : DesktopText.Get("Settings_NotANumber"),
        };

    // Like Number, but an empty box means „no value“.
    public SettingsField<Tenant> OptionalNumber(string name, Func<Tenant, decimal?> read, Func<Tenant, decimal?, Tenant> write, string? hintKey = null) =>
        Text(
            name,
            t => read(t) is { } number ? SettingsText.Number(number) : string.Empty,
            (t, v) => write(t, SettingsText.TryNumber(v, out var number) ? number : null),
            hintKey) with
        {
            Problem = v => string.IsNullOrWhiteSpace(v) || SettingsText.TryNumber(v, out _) ? null : DesktopText.Get("Settings_NotANumber"),
        };

    public SettingsField<Tenant> WholeNumber(string name, Func<Tenant, int> read, Func<Tenant, int, Tenant> write, string? hintKey = null) =>
        Text(name, t => SettingsText.Number(read(t)), (t, v) => SettingsText.TryWholeNumber(v, out var number) ? write(t, number) : t, hintKey) with
        {
            Problem = v => SettingsText.TryWholeNumber(v, out _) ? null : DesktopText.Get("Settings_NotAWholeNumber"),
        };

    public SettingsField<Tenant> Time(string name, Func<Tenant, TimeOnly> read, Func<Tenant, TimeOnly, Tenant> write, string? hintKey = null) =>
        Text(name, t => SettingsText.Time(read(t)), (t, v) => SettingsText.TryTime(v, out var time) ? write(t, time) : t, hintKey) with
        {
            Problem = v => SettingsText.TryTime(v, out _) ? null : DesktopText.Get("Settings_NotATime"),
        };

    public SettingsField<Tenant> Days(string name, Func<Tenant, IReadOnlyList<DateOnly>> read, Func<Tenant, DateOnly[], Tenant> write, string? hintKey = null) =>
        Lines(
            name,
            t => read(t).Select(SettingsText.Day),
            (t, lines) => write(t, [.. lines.Select(line => SettingsText.TryDay(line, out var day) ? day : default)]),
            hintKey) with
        {
            Problem = v => SettingsText.Lines(v).FirstOrDefault(line => !SettingsText.TryDay(line, out _)) is { } wrong
                ? DesktopText.Format("Settings_NotADay", wrong)
                : null,
        };

    // The label is the text „Settings_Value_“ and the name with „_“ for the points and brackets of the name.
    private SettingsField<Tenant> Field(
        string name, SettingsInputKind kind, Func<Tenant, string> read, Func<Tenant, string, Tenant> write, string? hintKey) =>
        new(name, "Settings_Value_" + name.Replace('.', '_').Replace('[', '_').Replace("]", string.Empty, StringComparison.Ordinal), kind, read, write)
        {
            Group = Group,
            Hint = hintKey is null ? _ => string.Empty : _ => DesktopText.Get(hintKey),
        };
}
