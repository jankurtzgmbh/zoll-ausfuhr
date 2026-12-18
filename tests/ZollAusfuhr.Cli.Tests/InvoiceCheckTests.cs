using Shouldly;
using Xunit;

namespace ZollAusfuhr.Cli.Tests;

/// <summary>
/// Runs <c>invoice check</c> on the synthetic sample invoices. The expected status and findings of every sample are
/// stored in the folder <c>ExpectedCheck</c> (golden files); a change there must be reviewed like a change of code.
/// </summary>
public sealed class InvoiceCheckTests : IDisposable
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
    public void EverySampleHasAnExpectedCheck()
    {
        Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "ExpectedCheck"), "*.json")
            .Select(file => Path.GetFileNameWithoutExtension(file))
            .Order(StringComparer.Ordinal)
            .ShouldBe(Samples.Select(sample => sample.Data));
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public async Task SampleIsCheckedAsExpected(string sample)
    {
        var exitCode = await Run("invoice", "check", Pdf(sample), "--tenant", "MUSTER", "--config", Config, "--json");

        _error.ToString().ShouldBeEmpty();
        var expected = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "ExpectedCheck", sample + ".json"), TestContext.Current.CancellationToken);
        Normalise(_out.ToString()).ShouldBe(Normalise(expected));
        exitCode.ShouldBe(expected.Contains("\"status\": \"DataMissing\"", StringComparison.Ordinal) ? ExitCodes.ValidationErrors : ExitCodes.Ok);
    }

    [Fact]
    public async Task TextOutputShowsTheStatusInGerman()
    {
        (await Run("invoice", "check", Pdf("standard-single-invoice"), "--tenant", "MUSTER", "--config", Config)).ShouldBe(ExitCodes.Ok);

        var output = _out.ToString();
        output.ShouldContain("Rechnung 900101-11012027 (Seite 1): bereit");
        output.ShouldContain("[Hinweis] INV038");
    }

    [Fact]
    public async Task TextOutputListsErrorsAndFailsTheCommand()
    {
        var exitCode = await Run("invoice", "check", Pdf("eu-destination"), "--tenant", "MUSTER", "--config", Config);

        exitCode.ShouldBe(ExitCodes.ValidationErrors);
        _out.ToString().ShouldContain("(Seite 1): Daten fehlen");
        _out.ToString().ShouldContain("[Fehler] INV008");
    }

    [Fact]
    public async Task ConsolidatedShipmentGetsOneStatusPerInvoice()
    {
        await Run("invoice", "check", Pdf("consolidated-two-invoices"), "--tenant", "MUSTER", "--config", Config);

        var output = _out.ToString();
        output.ShouldContain("Rechnung 900201-12012027 (Seite 1)");
        output.ShouldContain("Rechnung 900202-12012027 (Seite 2)");
    }

    [Fact]
    public async Task MissingFileIsReportedInGerman()
    {
        var exitCode = await Run("invoice", "check", Pdf("does-not-exist"), "--tenant", "MUSTER", "--config", Config);

        exitCode.ShouldBe(ExitCodes.ValidationErrors);
        _error.ToString().ShouldContain("wurde nicht gefunden");
    }

    [Fact]
    public async Task InvalidTenantIdIsAUsageError()
    {
        (await Run("invoice", "check", Pdf("standard-single-invoice"), "--tenant", "../x", "--config", Config)).ShouldBe(ExitCodes.Usage);
    }

    private static string Pdf(string sample) => Path.Combine(SampleFolder, sample + ".pdf");

    private static string Normalise(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd();

    private Task<int> Run(params string[] args) =>
        CliApplication.RunAsync(args, new CliConsole(_out, _error, _ => null), CancellationToken.None);
}
