namespace ZollAusfuhr.Application.Declarations;

/// <summary>Who exports and with which program; written into every entry of the export log.</summary>
/// <param name="User">The Windows account.</param>
/// <param name="Machine">The machine name.</param>
/// <param name="ApplicationVersion">The version of the application.</param>
public sealed record ExportLogContext(string User, string Machine, string ApplicationVersion);
