namespace ZollAusfuhr.Application.Tenants;

/// <summary>What happened to an entry of the settings.</summary>
public enum SettingsChangeKind
{
    /// <summary>A value of an existing entry changed.</summary>
    Changed = 0,

    /// <summary>The value belongs to an entry that is new.</summary>
    Added = 1,

    /// <summary>The value belonged to an entry that was removed.</summary>
    Removed = 2,
}
