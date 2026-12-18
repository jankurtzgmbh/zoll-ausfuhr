using Shouldly;
using Xunit;

namespace ZollAusfuhr.Cli.Tests;

/// <summary>
/// Runs <c>invoice read</c> on the synthetic sample invoices. The expected output of every sample is stored
/// in the folder <c>Expected</c> (golden files); a change there must be reviewed like a change of code.
/// </summary>
public sealed class InvoiceReadTests : IDisposable
{
    private readonly StringWriter _out = new();
    private readonly StringWriter _error = new();

    public static TheoryData<string> Samples =>
        [.. Directory.GetFiles(SampleFolder, "*.pdf").Select(file => Path.GetFileNameWithoutExtension(file)!).Order(StringComparer.Ordinal)];

    private static string SampleFolder => Path.Combine(AppContext.BaseDirectory, "samples", "invoices");

    private static string Config => Path.Combine(AppContext.BaseDirectory, "samples", "config");

    public void Dispose()
    {
        _out.Dispose();
        _error.Dispose();
    }

    [Fact]
    public void EverySampleHasAnExpectedResult()
    {
        Samples.Count.ShouldBe(8);
        Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Expected"), "*.json")
            .Select(file => Path.GetFileNameWithoutExtension(file))
            .Order(StringComparer.Ordinal)
            .ShouldBe(Samples.Select(sample => sample.Data));
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public async Task SampleIsReadAsExpected(string sample)
    {
        var exitCode = await Run("invoice", "read", Pdf(sample), "--tenant", "MUSTER", "--config", Config, "--sources");

        exitCode.ShouldBe(ExitCodes.Ok);
        _error.ToString().ShouldBeEmpty();
        var expected = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Expected", sample + ".json"), TestContext.Current.CancellationToken);
        Normalise(_out.ToString()).ShouldBe(Normalise(expected));
    }

    [Fact]
    public async Task JsonWithoutSourcesLeavesThemOut()
    {
        (await Run("invoice", "read", Pdf("standard-single-invoice"), "--tenant", "MUSTER", "--config", Config, "--json")).ShouldBe(ExitCodes.Ok);

        _out.ToString().ShouldContain("\"number\": \"900101-11012027\"");
        _out.ToString().ShouldContain("\"sources\": null");
    }

    [Fact]
    public async Task TextOutputListsInvoicesAndItemsInGerman()
    {
        (await Run("invoice", "read", Pdf("consolidated-two-invoices"), "--tenant", "MUSTER", "--config", Config)).ShouldBe(ExitCodes.Ok);

        var output = _out.ToString();
        output.ShouldContain("Rechnungslayout: standard-invoice-v1");
        output.ShouldContain("Rechnung 900201-12012027 vom 12.01.2027 (Seite 1)");
        output.ShouldContain("Rechnung 900202-12012027 vom 12.01.2027 (Seite 2)");
        output.ShouldContain("Warenwert: 2.398,00 EUR");
        output.ShouldContain("1.192,00 EUR");
        output.ShouldContain("94016900 ID    NU");
        output.ShouldContain("Keine Befunde.");
    }

    [Fact]
    public async Task MissingFileIsReportedInGerman()
    {
        var exitCode = await Run("invoice", "read", Pdf("does-not-exist"), "--tenant", "MUSTER", "--config", Config);

        exitCode.ShouldBe(ExitCodes.ValidationErrors);
        _error.ToString().ShouldContain("wurde nicht gefunden");
        _out.ToString().ShouldBeEmpty();
    }

    [Fact]
    public async Task UnknownTenantIsReported()
    {
        var exitCode = await Run("invoice", "read", Pdf("standard-single-invoice"), "--tenant", "NIEMAND", "--config", Config);

        exitCode.ShouldBe(ExitCodes.ValidationErrors);
        _error.ToString().ShouldNotBeEmpty();
    }

    [Fact]
    public async Task InvalidTenantIdIsAUsageError()
    {
        var exitCode = await Run("invoice", "read", Pdf("standard-single-invoice"), "--tenant", "../x", "--config", Config);

        exitCode.ShouldBe(ExitCodes.Usage);
        _error.ToString().ShouldNotBeEmpty();
    }

    [Theory]
    [InlineData("Einführer/Importeur", "Text that is not printed", "passt kein Rechnungslayout")]
    [InlineData("\"displayName\": \"Handelsrechnung Standard\"", "\"displayName\": \"\"", "enthält Fehler")]
    public async Task UnusableLayoutIsReported(string find, string replace, string message)
    {
        var folder = Directory.CreateTempSubdirectory("zollausfuhr-cli-").FullName;
        try
        {
            var config = Path.Combine(folder, "config");
            foreach (var file in Directory.EnumerateFiles(Config, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(config, Path.GetRelativePath(Config, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }

            var layout = Path.Combine(config, "tenants", "MUSTER", "layouts", "standard-invoice-v1.layout.json");
            var json = await File.ReadAllTextAsync(layout, TestContext.Current.CancellationToken);
            json.ShouldContain(find);
            await File.WriteAllTextAsync(layout, json.Replace(find, replace, StringComparison.Ordinal), TestContext.Current.CancellationToken);

            var exitCode = await Run("invoice", "read", Pdf("standard-single-invoice"), "--tenant", "MUSTER", "--config", config);

            exitCode.ShouldBe(ExitCodes.ValidationErrors);
            _error.ToString().ShouldContain(message);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static string Pdf(string sample) => Path.Combine(SampleFolder, sample + ".pdf");

    private static string Normalise(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd();

    private Task<int> Run(params string[] args) =>
        CliApplication.RunAsync(args, new CliConsole(_out, _error, _ => null), CancellationToken.None);
}
