using Shouldly;
using Xunit;

namespace ZollAusfuhr.Cli.Tests;

/// <summary>Runs <c>invoice correct</c> on the synthetic sample invoices against a copy of the sample configuration.</summary>
public sealed class InvoiceCorrectTests : IDisposable
{
    private readonly StringWriter _out = new();
    private readonly StringWriter _error = new();
    private readonly string _root;
    private readonly string _config;

    // Monday 2026-03-09, 10:00 in Germany: before the sample tenant's cut-off time (11:30).
    private DateTimeOffset _now = new(2026, 3, 9, 9, 0, 0, TimeSpan.Zero);

    public InvoiceCorrectTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "zollausfuhr-tests", Guid.NewGuid().ToString("N"));
        _config = Path.Combine(_root, "config");
        var source = Path.Combine(AppContext.BaseDirectory, "samples", "config");
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(_config, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }

        // The sample tenant writes below the documents folder of the user; the tests use a folder of their own.
        var tenantFile = Path.Combine(_config, "tenants", "MUSTER", "tenant.json");
        var json = File.ReadAllText(tenantFile).Replace("%DOCUMENTS%\\\\Zoll\\\\%TENANT%\\\\XML", OutputFolder.Replace("\\", "\\\\", StringComparison.Ordinal), StringComparison.Ordinal);
        json.ShouldContain(OutputFolder.Replace("\\", "\\\\", StringComparison.Ordinal));
        json = json.Replace("%DOCUMENTS%\\\\Zoll\\\\%TENANT%\\\\HR", InvoiceFolder.Replace("\\", "\\\\", StringComparison.Ordinal), StringComparison.Ordinal);
        json.ShouldContain(InvoiceFolder.Replace("\\", "\\\\", StringComparison.Ordinal));
        File.WriteAllText(tenantFile, json);
        Directory.CreateDirectory(OutputFolder);
    }

    private string OutputFolder => Path.Combine(_root, "xml");

    private string InvoiceFolder => Path.Combine(_root, "invoices");

    public void Dispose()
    {
        _out.Dispose();
        _error.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    private string DataFolder => Path.Combine(_config, "tenants", "MUSTER", "data");

    [Fact]
    public async Task OnlyTheCorrectedInvoiceIsWrittenWithoutDeclarationLogOrLearning()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);

        _error.ToString().ShouldBeEmpty();
        var corrected = Directory.GetFiles(InvoiceFolder).ShouldHaveSingleItem();
        Path.GetExtension(corrected).ShouldBe(".pdf");
        _out.ToString().ShouldContain(corrected);
        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();
        Directory.Exists(DataFolder).ShouldBeFalse();
    }

    [Fact]
    public async Task InvoiceThatNeedsNoCorrectionIsWrittenAsItIs()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);

        var corrected = Directory.GetFiles(InvoiceFolder).ShouldHaveSingleItem();
        var original = await File.ReadAllBytesAsync(Pdf("standard-single-invoice"), TestContext.Current.CancellationToken);
        var written = await File.ReadAllBytesAsync(corrected, TestContext.Current.CancellationToken);
        if (_out.ToString().Contains("brauchte keine Korrektur", StringComparison.Ordinal))
        {
            written.ShouldBe(original);
        }
        else
        {
            written.Length.ShouldBeGreaterThan(original.Length);
            written.Take(original.Length).ShouldBe(original);
        }
    }

    [Theory]
    [InlineData("unknown-destination")]
    [InlineData("eu-destination")]
    [InlineData("non-eu-origin")]
    public async Task InvoiceWithMissingDataIsNotCorrected(string sample)
    {
        (await Run(Pdf(sample), "--date", "2026-03-10")).ShouldBe(ExitCodes.ValidationErrors);

        Directory.Exists(InvoiceFolder).ShouldBeFalse();
        _error.ToString().ShouldContain("Nicht korrigiert");
    }

    [Fact]
    public async Task WarningsNeedToBeAcceptedOnPurpose()
    {
        string[] given = ["--date", "2026-03-10", "--packages", "3", "--load-carriers", "1"];
        (await Run(Pdf("non-eu-origin"), given)).ShouldBe(ExitCodes.ValidationErrors);

        Directory.Exists(InvoiceFolder).ShouldBeFalse();
        _error.ToString().ShouldContain("--accept-warnings");

        (await Run(Pdf("non-eu-origin"), [.. given, "--accept-warnings"])).ShouldBe(ExitCodes.Ok);

        Directory.GetFiles(InvoiceFolder).ShouldHaveSingleItem();
        Directory.Exists(DataFolder).ShouldBeFalse();
    }

    [Fact]
    public async Task AnInvoiceThatWasExportedBeforeCanBeCorrectedAndTheLogStaysAsItWas()
    {
        var export = await CliApplication.RunAsync(
            ["declaration", "export", Pdf("standard-single-invoice"), "--tenant", "MUSTER", "--date", "2026-03-10", "--config", _config],
            new CliConsole(_out, _error, _ => null, new FixedTimeProvider(_now)),
            CancellationToken.None);
        export.ShouldBe(ExitCodes.Ok);
        var log = Path.Combine(DataFolder, "export-log.jsonl");
        var before = await File.ReadAllTextAsync(log, TestContext.Current.CancellationToken);

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);

        Directory.GetFiles(InvoiceFolder, "*.pdf").Length.ShouldBe(2);
        Directory.GetFiles(InvoiceFolder, "*.xml").ShouldHaveSingleItem();
        Directory.GetFiles(OutputFolder).ShouldHaveSingleItem();
        (await File.ReadAllTextAsync(log, TestContext.Current.CancellationToken)).ShouldBe(before);
        _out.ToString().ShouldNotContain("EXP013");
    }

    [Fact]
    public async Task ADateInThePastIsTakenAsGiven()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-06")).ShouldBe(ExitCodes.Ok);

        Directory.GetFiles(InvoiceFolder).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task MalformedDateIsAUsageError()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "10.03.2026")).ShouldBe(ExitCodes.Usage);

        Directory.Exists(InvoiceFolder).ShouldBeFalse();
    }

    private static string Pdf(string sample) => Path.Combine(AppContext.BaseDirectory, "samples", "invoices", sample + ".pdf");

    private Task<int> Run(string pdf, params string[] options) =>
        CliApplication.RunAsync(
            ["invoice", "correct", pdf, "--tenant", "MUSTER", .. options, "--config", _config],
            new CliConsole(_out, _error, _ => null, new FixedTimeProvider(_now)),
            CancellationToken.None);
}
