namespace ZollAusfuhr.Cli;

/// <summary>Process exit codes of the command line.</summary>
public static class ExitCodes
{
    /// <summary>The command succeeded.</summary>
    public const int Ok = 0;

    /// <summary>Validation found errors, or data could not be loaded.</summary>
    public const int ValidationErrors = 1;

    /// <summary>The command line was invalid.</summary>
    public const int Usage = 2;

    /// <summary>The command is not implemented yet.</summary>
    public const int NotImplemented = 3;

    /// <summary>
    /// The declaration file is published (the customs software may already have it), but what follows is incomplete: the end of the
    /// export in the log, the item memory or the exit customs office. Do not repeat the export.
    /// </summary>
    public const int PublishedIncomplete = 4;

    /// <summary>An unexpected error occurred (a defect, not a validation result).</summary>
    public const int Unexpected = 70;

    /// <summary>The run was cancelled with Ctrl+C.</summary>
    public const int Cancelled = 130;
}
