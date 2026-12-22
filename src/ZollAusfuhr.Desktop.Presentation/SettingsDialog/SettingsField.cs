namespace ZollAusfuhr.Desktop.Presentation.SettingsDialog;

/// <summary>
/// Describes one value of an entry: how it is read, written and entered. A new value of the settings needs one of these in its tab, its texts
/// and its line in <see cref="Application.Tenants.SettingsComparer"/> (a single value also one in <see cref="Domain.Tenants.TenantCanonicalForm"/>
/// and <see cref="Application.Tenants.TenantSettingsEdit"/> if it is a new member of the tenant); the window builds itself from it.
/// </summary>
/// <typeparam name="T">The type of the entry.</typeparam>
/// <param name="Name">The name of the value as in the settings file and in the findings, e.g. <c>preference.mode</c>.</param>
/// <param name="LabelKey">The key of the label.</param>
/// <param name="Kind">How the value is entered.</param>
/// <param name="Read">Reads the value.</param>
/// <param name="Write">Returns the entry with another value.</param>
internal sealed record SettingsField<T>(
    string Name, string LabelKey, SettingsInputKind Kind, Func<T, string> Read, Func<T, string, T> Write)
{
    /// <summary>Gets the pick list.</summary>
    public IReadOnlyList<SettingsChoice> Choices { get; init; } = [];

    /// <summary>Gets the hint for an entry.</summary>
    public Func<T, string> Hint { get; init; } = _ => string.Empty;

    /// <summary>Gets whether the value matters for an entry.</summary>
    public Func<T, bool> Enabled { get; init; } = _ => true;

    /// <summary>Gets the heading of the group of values, or an empty text.</summary>
    public string Group { get; init; } = string.Empty;

    /// <summary>Gets why a text cannot be written, or <see langword="null"/> if it can.</summary>
    public Func<string, string?> Problem { get; init; } = _ => null;
}
