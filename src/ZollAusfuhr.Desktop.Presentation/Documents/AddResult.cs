namespace ZollAusfuhr.Desktop.Presentation.Documents;

/// <summary>What happened to the files the user gave: how many were added, and why the others were not.</summary>
/// <param name="Added">The files that are new in the list.</param>
/// <param name="AlreadyListed">The files that were in the list already.</param>
/// <param name="NotPdf">The files that are not PDF files (or are folders).</param>
public sealed record AddResult(int Added, int AlreadyListed, int NotPdf);
