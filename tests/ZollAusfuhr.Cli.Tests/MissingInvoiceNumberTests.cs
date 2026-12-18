using Shouldly;
using Xunit;

namespace ZollAusfuhr.Cli.Tests;

/// <summary>An invoice whose number cannot be read is skipped; the commands must not report success for such a document.</summary>
public sealed class MissingInvoiceNumberTests : IDisposable
{
    private readonly StringWriter _out = new();
    private readonly StringWriter _error = new();
    private readonly string _config;

    public MissingInvoiceNumberTests()
    {
        _config = Path.Combine(Path.GetTempPath(), "zollausfuhr-tests", Guid.NewGuid().ToString("N"));
        var source = Path.Combine(AppContext.BaseDirectory, "samples", "config");
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(_config, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }

        // The number pattern no longer matches the printed text, the rest of the layout is unchanged.
        var layout = Path.Combine(_config, "tenants", "MUSTER", "layouts", "standard-invoice-v1.layout.json");
        var text = File.ReadAllText(layout);
        text.ShouldContain("^Handelsrechnung");
        File.WriteAllText(layout, text.Replace("\"^Handelsrechnung\\\\s+(?<value>", "\"^Nummer\\\\s+(?<value>", StringComparison.Ordinal));
    }

    private static string Pdf => Path.Combine(AppContext.BaseDirectory, "samples", "invoices", "standard-single-invoice.pdf");

    public void Dispose()
    {
        _out.Dispose();
        _error.Dispose();
        Directory.Delete(_config, recursive: true);
    }

    [Theory]
    [InlineData("check")]
    [InlineData("read")]
    public async Task DocumentWithASkippedInvoiceFails(string command)
    {
        var exitCode = await CliApplication.RunAsync(
            ["invoice", command, Pdf, "--tenant", "MUSTER", "--config", _config], new CliConsole(_out, _error, _ => null), CancellationToken.None);

        _out.ToString().ShouldContain("EXT002");
        exitCode.ShouldBe(ExitCodes.ValidationErrors);
    }
}
