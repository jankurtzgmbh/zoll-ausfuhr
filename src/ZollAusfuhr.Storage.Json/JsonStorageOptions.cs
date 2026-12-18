namespace ZollAusfuhr.Storage.Json;

/// <summary>Settings of the JSON configuration storage.</summary>
public sealed record JsonStorageOptions
{
    /// <summary>Gets the configuration root folder (contains global.json and tenants/).</summary>
    public required string ConfigRoot { get; init; }

    /// <summary>Gets the maximum size of a configuration file in bytes (threat T7).</summary>
    public long MaxFileBytes { get; init; } = 1024 * 1024;

    /// <summary>Gets how long a writer waits for the lock of a file.</summary>
    public TimeSpan LockTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Gets the pause between two attempts to take a lock.</summary>
    public TimeSpan LockRetryDelay { get; init; } = TimeSpan.FromMilliseconds(100);
}
