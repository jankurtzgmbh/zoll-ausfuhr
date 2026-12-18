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
}
