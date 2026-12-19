namespace ZollAusfuhr.Domain.Declarations;

/// <summary>What could be read of the export log of a tenant.</summary>
/// <param name="Entries">The entries in the order they were written (older archive files first).</param>
/// <param name="Problems">What could not be read and was left out, for each case a description for the user (file and line); empty if everything was read.</param>
public sealed record ExportLogRead(IReadOnlyList<ExportLogEntry> Entries, IReadOnlyList<string> Problems)
{
    /// <summary>Gets a log with nothing in it.</summary>
    public static ExportLogRead Empty { get; } = new([], []);
}
