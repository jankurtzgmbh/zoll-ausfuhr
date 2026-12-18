using Shouldly;
using Xunit;
using ZollAusfuhr.Export.ZAtlas.ExpDat;

namespace ZollAusfuhr.Cli.Tests;

/// <summary>Runs <c>declaration export</c> on the synthetic sample invoices against a copy of the sample configuration.</summary>
public sealed class DeclarationExportTests : IDisposable
{
    private readonly StringWriter _out = new();
    private readonly StringWriter _error = new();
    private readonly string _root;
    private readonly string _config;

    public DeclarationExportTests()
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
        File.WriteAllText(tenantFile, json);
    }

    private string OutputFolder => Path.Combine(_root, "xml");

    public void Dispose()
    {
        _out.Dispose();
        _error.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task ReadyInvoiceIsExportedAsAFileThatConformsToTheSchema()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.Ok);

        var files = Directory.GetFiles(OutputFolder);
        files.Length.ShouldBe(1);
        Path.GetFileName(files[0]).ShouldStartWith("E_EXP_DAT_");
        Path.GetExtension(files[0]).ShouldBe(".xml");
        ExpDatSchema.Validate(await File.ReadAllBytesAsync(files[0], TestContext.Current.CancellationToken)).ShouldBeEmpty();
        _out.ToString().ShouldContain(files[0]);
        _error.ToString().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("unknown-destination")]
    [InlineData("eu-destination")]
    [InlineData("non-eu-origin")]
    [InlineData("consolidated-two-invoices")]
    public async Task InvoiceWithMissingDataIsNotExported(string sample)
    {
        (await Run(Pdf(sample), "--date", "2026-03-10")).ShouldBe(ExitCodes.ValidationErrors);

        Directory.Exists(OutputFolder).ShouldBeFalse();
        _error.ToString().ShouldContain("Nicht exportiert");
        _out.ToString().ShouldContain("INV");
    }

    [Fact]
    public async Task InvalidDateIsAUsageError()
    {
        (await Run(Pdf("standard-single-invoice"), "--date", "10.03.2026")).ShouldBe(ExitCodes.Usage);

        Directory.Exists(OutputFolder).ShouldBeFalse();
        _error.ToString().ShouldContain("ungültig");
    }

    [Fact]
    public async Task RelativeOutputFolderIsRefused()
    {
        var tenantFile = Path.Combine(_config, "tenants", "MUSTER", "tenant.json");
        File.WriteAllText(tenantFile, File.ReadAllText(tenantFile).Replace(OutputFolder.Replace("\\", "\\\\", StringComparison.Ordinal), "relative", StringComparison.Ordinal));

        (await Run(Pdf("standard-single-invoice"), "--date", "2026-03-10")).ShouldBe(ExitCodes.ValidationErrors);

        _error.ToString().ShouldContain("Ausgabeordner");
        Directory.Exists("relative").ShouldBeFalse();
    }

    private static string Pdf(string sample) => Path.Combine(AppContext.BaseDirectory, "samples", "invoices", sample + ".pdf");

    private Task<int> Run(string pdf, params string[] options) =>
        CliApplication.RunAsync(
            ["declaration", "export", pdf, "--tenant", "MUSTER", .. options, "--config", _config],
            new CliConsole(_out, _error, _ => null),
            CancellationToken.None);
}
