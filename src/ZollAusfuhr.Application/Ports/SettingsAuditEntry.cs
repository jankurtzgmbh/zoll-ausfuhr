using ZollAusfuhr.Application.Tenants;

namespace ZollAusfuhr.Application.Ports;

/// <summary>One line of the settings audit: who changed which value of a tenant, when, from what to what.</summary>
/// <param name="Timestamp">When the settings were saved.</param>
/// <param name="User">The Windows account.</param>
/// <param name="Machine">The machine name.</param>
/// <param name="ApplicationVersion">The version of the application.</param>
/// <param name="Revision">The revision of the settings that contains the change.</param>
/// <param name="Change">The change.</param>
public sealed record SettingsAuditEntry(
    DateTimeOffset Timestamp, string User, string Machine, string ApplicationVersion, long Revision, SettingsChange Change);
