using Shouldly;
using Xunit;

namespace ZollAusfuhr.Cli.Tests;

/// <summary>Runs the item memory commands against a copy of the sample configuration.</summary>
public sealed class ItemMemoryCommandTests : IDisposable
{
    private const string Sample = "standard-single-invoice";

    private readonly StringWriter _out = new();
    private readonly StringWriter _error = new();
    private readonly string _config;

    public ItemMemoryCommandTests()
    {
        _config = Path.Combine(Path.GetTempPath(), "zollausfuhr-tests", Guid.NewGuid().ToString("N"));
        var source = Path.Combine(AppContext.BaseDirectory, "samples", "config");
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(_config, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    private static string Pdf => Path.Combine(AppContext.BaseDirectory, "samples", "invoices", Sample + ".pdf");

    public void Dispose()
    {
        _out.Dispose();
        _error.Dispose();
        Directory.Delete(_config, recursive: true);
    }

    [Fact]
    public async Task ListOfAnEmptyMemoryTellsSo()
    {
        (await Run("items", "list", "--tenant", "MUSTER")).ShouldBe(ExitCodes.Ok);

        _out.ToString().ShouldContain("Es sind keine Artikel gemerkt.");
    }

    [Fact]
    public async Task LearnRemembersTheItemsOfAnInvoiceAndRepeatingChangesNothing()
    {
        (await Run("invoice", "learn", Pdf, "--tenant", "MUSTER")).ShouldBe(ExitCodes.Ok);
        var first = _out.ToString();
        first.ShouldContain("Artikelgedächtnis: ");
        first.ShouldNotContain("0 neu");
        var written = File.ReadAllText(MemoryFile);

        _out.GetStringBuilder().Clear();
        (await Run("invoice", "learn", Pdf, "--tenant", "MUSTER")).ShouldBe(ExitCodes.Ok);

        _out.ToString().ShouldContain("0 neu, 0 geändert");
        File.ReadAllText(MemoryFile).ShouldBe(written);
    }

    [Fact]
    public async Task ListShowsTheLearnedItems()
    {
        await Run("invoice", "learn", Pdf, "--tenant", "MUSTER");
        _out.GetStringBuilder().Clear();

        (await Run("items", "list", "--tenant", "MUSTER")).ShouldBe(ExitCodes.Ok);

        _out.ToString().ShouldNotContain("Es sind keine Artikel gemerkt.");
        _out.ToString().ShouldMatch(@"\d{8}");
    }

    [Fact]
    public async Task SetAndForgetChangeTheMemory()
    {
        (await Run("items", "set", "X-100", "--tenant", "MUSTER", "--hs", "94036090", "--origin", "DE", "--state", "08")).ShouldBe(ExitCodes.Ok);
        _out.ToString().ShouldContain("Artikel „X-100“ gemerkt.");
        _out.GetStringBuilder().Clear();

        await Run("items", "list", "--tenant", "MUSTER");
        _out.ToString().ShouldContain("X-100");
        _out.ToString().ShouldContain("DE/08");
        _out.GetStringBuilder().Clear();

        (await Run("items", "forget", "x-100", "--tenant", "MUSTER")).ShouldBe(ExitCodes.Ok);
        (await Run("items", "forget", "x-100", "--tenant", "MUSTER")).ShouldBe(ExitCodes.ValidationErrors);
        _error.ToString().ShouldContain("ist nichts gemerkt");
    }

    [Fact]
    public async Task InvalidInputIsAUsageError()
    {
        (await Run("items", "set", "X", "--tenant", "MUSTER", "--hs", "123", "--origin", "DE")).ShouldBe(ExitCodes.Usage);
        (await Run("items", "set", "X", "--tenant", "MUSTER", "--hs", "94036090", "--origin", "Deutschland")).ShouldBe(ExitCodes.Usage);
        (await Run("items", "set", "X", "--tenant", "MUSTER", "--hs", "94036090", "--origin", "DE", "--state", "99")).ShouldBe(ExitCodes.Usage);
        (await Run("items", "list", "--tenant", "../x")).ShouldBe(ExitCodes.Usage);
        File.Exists(MemoryFile).ShouldBeFalse();
    }

    [Fact]
    public async Task UnknownTenantCreatesNothing()
    {
        (await Run("items", "set", "X", "--tenant", "NOPE", "--hs", "94036090", "--origin", "DE")).ShouldBe(ExitCodes.ValidationErrors);

        Directory.Exists(Path.Combine(_config, "tenants", "NOPE")).ShouldBeFalse();
    }

    [Fact]
    public async Task CheckMentionsAChangedCommodityCode()
    {
        await Run("invoice", "learn", Pdf, "--tenant", "MUSTER");
        var json = File.ReadAllText(MemoryFile);
        File.WriteAllText(MemoryFile, System.Text.RegularExpressions.Regex.Replace(json, "\"hsCode\": \"\\d{8}\"", "\"hsCode\": \"12345678\""));
        _out.GetStringBuilder().Clear();

        await Run("invoice", "check", Pdf, "--tenant", "MUSTER");

        _out.ToString().ShouldContain("INV041");
    }

    private string MemoryFile => Path.Combine(_config, "tenants", "MUSTER", "data", "item-customs-data.json");

    private Task<int> Run(params string[] args) =>
        CliApplication.RunAsync([.. args, "--config", _config], new CliConsole(_out, _error, _ => null), CancellationToken.None);
}
