namespace ZollAusfuhr.Application.Declarations;

/// <summary>Where the placeholders of the output folders point.</summary>
/// <param name="DocumentsFolder">The documents folder of the user (<c>%DOCUMENTS%</c>).</param>
public sealed record ExportFolderOptions(string DocumentsFolder);
