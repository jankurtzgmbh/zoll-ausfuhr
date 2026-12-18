namespace ZollAusfuhr.Application.Ports;

/// <summary>Message keys of errors while an export file is created or stored.</summary>
public static class ExportMessageKeys
{
    /// <summary>The file does not conform to the target format; this is a defect, not a data problem. Argument: first deviation.</summary>
    public const string SchemaViolation = "Export_SchemaViolation";

    /// <summary>The output folder is missing in the tenant settings or cannot be used. Argument: folder.</summary>
    public const string FolderInvalid = "Export_FolderInvalid";

    /// <summary>A file with this name exists already. Argument: file name.</summary>
    public const string FileExists = "Export_FileExists";

    /// <summary>The file name would leave the output folder. Argument: file name.</summary>
    public const string OutsideFolder = "Export_OutsideFolder";

    /// <summary>The file could not be written. Argument: folder.</summary>
    public const string WriteFailed = "Export_WriteFailed";

    /// <summary>Package count or load carriers cannot be given for several declarations at once.</summary>
    public const string InputForOneDeclaration = "Export_InputForOneDeclaration";
}
