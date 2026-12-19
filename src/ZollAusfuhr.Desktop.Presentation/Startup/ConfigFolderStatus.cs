namespace ZollAusfuhr.Desktop.Presentation.Startup;

/// <summary>Whether the configuration folder (global settings, tenants, layouts) could be found at start.</summary>
public enum ConfigFolderStatus
{
    /// <summary>A folder was given and exists.</summary>
    Found,

    /// <summary>Neither <c>--config</c> nor the environment variable names a folder.</summary>
    NotSet,

    /// <summary>A folder was given but does not exist.</summary>
    FolderMissing,
}
