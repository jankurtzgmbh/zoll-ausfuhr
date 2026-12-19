namespace ZollAusfuhr.Desktop.Presentation.Startup;

/// <summary>
/// What the desktop application was started with: the configuration folder, as for the command line
/// (<c>--config</c> or <c>ZOLLAUSFUHR_CONFIG</c>), and the files to open („Senden an“, drag onto the program icon).
/// </summary>
public sealed record StartupOptions
{
    /// <summary>Name of the option with the configuration folder, the same as in the command line.</summary>
    public const string ConfigOption = "--config";

    /// <summary>Name of the environment variable with the configuration folder, the same as in the command line.</summary>
    public const string ConfigVariable = "ZOLLAUSFUHR_CONFIG";

    /// <summary>Name of the option with the tenant to open, the same as in the command line. Without it, the tenant selection is shown.</summary>
    public const string TenantOption = "--tenant";

    /// <summary>Gets the configuration folder, or <see langword="null"/> if none was given.</summary>
    public string? ConfigRoot { get; init; }

    /// <summary>Gets whether the configuration folder was found.</summary>
    public ConfigFolderStatus ConfigStatus { get; init; }

    /// <summary>Gets the code of the tenant to open without the tenant selection, or <see langword="null"/> if none was given.</summary>
    public string? Tenant { get; init; }

    /// <summary>Gets the files to open, in the order given.</summary>
    public IReadOnlyList<string> Files { get; init; } = [];

    /// <summary>Gets the options that the application does not know. They are shown, not silently dropped.</summary>
    public IReadOnlyList<string> UnknownOptions { get; init; } = [];

    /// <summary>Reads the command line arguments of the desktop application.</summary>
    /// <param name="args">The arguments, without the program name.</param>
    /// <param name="getEnvironmentVariable">Reads an environment variable.</param>
    /// <param name="directoryExists">Tells whether a folder exists.</param>
    public static StartupOptions Parse(
        IReadOnlyList<string> args, Func<string, string?> getEnvironmentVariable, Func<string, bool> directoryExists)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(getEnvironmentVariable);
        ArgumentNullException.ThrowIfNull(directoryExists);

        string? configRoot = null;
        string? tenant = null;
        var files = new List<string>();
        var unknown = new List<string>();
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (string.Equals(arg, ConfigOption, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count)
            {
                configRoot = args[++i];
            }
            else if (string.Equals(arg, TenantOption, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count
                && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                tenant = args[++i].Trim();
            }
            else if (arg.StartsWith("--", StringComparison.Ordinal))
            {
                unknown.Add(arg);
            }
            else
            {
                files.Add(arg);
            }
        }

        configRoot ??= getEnvironmentVariable(ConfigVariable);
        configRoot = string.IsNullOrWhiteSpace(configRoot) ? null : configRoot.Trim();
        return new StartupOptions
        {
            ConfigRoot = configRoot,
            ConfigStatus = configRoot is null ? ConfigFolderStatus.NotSet
                : directoryExists(configRoot) ? ConfigFolderStatus.Found
                : ConfigFolderStatus.FolderMissing,
            Tenant = string.IsNullOrEmpty(tenant) ? null : tenant,
            Files = files,
            UnknownOptions = unknown,
        };
    }
}
