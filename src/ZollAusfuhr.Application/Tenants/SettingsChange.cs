namespace ZollAusfuhr.Application.Tenants;

/// <summary>One changed value of the settings.</summary>
/// <param name="Kind">Whether the value changed, or came or went with its entry.</param>
/// <param name="Section">The list the entry is in, e.g. <see cref="SettingsComparer.GoodsLocations"/>.</param>
/// <param name="Entry">The name of the entry before the change: the name of a goods location, the code of a country.</param>
/// <param name="Field">The value, e.g. <c>exitCustomsOffice</c> or <c>preference.mode</c>.</param>
/// <param name="Old">The value before; <see langword="null"/> for a new entry.</param>
/// <param name="New">The value after; <see langword="null"/> for a removed entry.</param>
public sealed record SettingsChange(SettingsChangeKind Kind, string Section, string Entry, string Field, string? Old, string? New);
