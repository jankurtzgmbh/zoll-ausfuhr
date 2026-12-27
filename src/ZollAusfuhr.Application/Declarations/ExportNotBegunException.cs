namespace ZollAusfuhr.Application.Declarations;

/// <summary>
/// An unexpected failure before the export was entered in the log as begun: no file was published, and the export can be repeated. Any other
/// unexpected exception of <see cref="DeclarationExportService.ExportAsync"/> leaves open whether files were written.
/// </summary>
/// <param name="innerException">The failure.</param>
public sealed class ExportNotBegunException(Exception innerException) : Exception("The export failed before it began.", innerException);
