namespace ZollAusfuhr.Cli;

/// <summary>Output streams and environment of one command line run; replaced in tests.</summary>
/// <param name="Out">Standard output.</param>
/// <param name="Error">Standard error.</param>
/// <param name="GetEnvironmentVariable">Reads an environment variable.</param>
public sealed record CliConsole(TextWriter Out, TextWriter Error, Func<string, string?> GetEnvironmentVariable);
