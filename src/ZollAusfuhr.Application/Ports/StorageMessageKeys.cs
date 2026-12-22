namespace ZollAusfuhr.Application.Ports;

/// <summary>Message keys that storage adapters use in their <see cref="Domain.Common.OperationError"/> results.</summary>
public static class StorageMessageKeys
{
    /// <summary>The file does not exist. Argument: item name.</summary>
    public const string NotFound = "Storage_NotFound";

    /// <summary>The file is locked by another process. Argument: item name.</summary>
    public const string Locked = "Storage_Locked";

    /// <summary>The file was changed by someone else. Arguments: item name, expected and actual revision.</summary>
    public const string Conflict = "Storage_Conflict";

    /// <summary>The file exceeds the size limit. Arguments: item name, limit in bytes.</summary>
    public const string TooLarge = "Storage_TooLarge";

    /// <summary>The file content is not valid. Arguments: item name. The technical detail is in the error's detail.</summary>
    public const string InvalidContent = "Storage_InvalidContent";

    /// <summary>The file is not valid JSON at a known line. Arguments: item name, line number (1-based).</summary>
    public const string InvalidContentAtLine = "Storage_InvalidContentAtLine";

    /// <summary>A line of the export log is complete but means nothing to this version (written by a newer one). Arguments: item name, line number (1-based).</summary>
    public const string LineNotUnderstood = "Storage_LineNotUnderstood";

    /// <summary>The schema version is not supported. Arguments: item name, version.</summary>
    public const string UnsupportedSchema = "Storage_UnsupportedSchema";

    /// <summary>The tenant ID in the file differs from its folder. Arguments: folder, ID in file.</summary>
    public const string TenantIdMismatch = "Storage_TenantIdMismatch";

    /// <summary>The profile ID in the file differs from its file name. Arguments: item name, ID in file.</summary>
    public const string LayoutIdMismatch = "Storage_LayoutIdMismatch";

    /// <summary>Reading or writing failed. Arguments: item name, technical detail.</summary>
    public const string Failure = "Storage_Failure";
}
