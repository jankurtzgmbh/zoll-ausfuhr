using Shouldly;
using Xunit;

namespace ZollAusfuhr.Cli.Tests;

public sealed class CliApplicationTests : IDisposable
{
    private readonly string _config;
    private readonly StringWriter _out = new();
    private readonly StringWriter _error = new();
    private readonly Dictionary<string, string> _environment = [];

    public CliApplicationTests()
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

    public void Dispose()
    {
        _out.Dispose();
        _error.Dispose();
        Directory.Delete(_config, recursive: true);
    }

    [Fact]
    public async Task ValidateSampleConfigurationSucceeds()
    {
        var exitCode = await Run("tenants", "validate", "--config", _config);

        exitCode.ShouldBe(ExitCodes.Ok);
        _out.ToString().ShouldContain("MUSTER");
        _out.ToString().ShouldContain("bereit");
        _out.ToString().ShouldContain("Geprüfte Mandanten: 1, davon verwendbar: 1.");
    }

    [Fact]
    public async Task ConfigurationRootCanComeFromEnvironment()
    {
        _environment[CliApplication.ConfigVariable] = _config;

        (await Run("tenants", "list")).ShouldBe(ExitCodes.Ok);
        _out.ToString().ShouldContain("Muster Möbel GmbH");
    }

    [Fact]
    public async Task TenantWithWarningsOnlyIsShownAsToCheckAndUsable()
    {
        var file = Path.Combine(_config, "tenants", "MUSTER", "tenant.json");
        var json = System.Text.Json.Nodes.JsonNode.Parse(await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken))!;
        json["layouts"] = new System.Text.Json.Nodes.JsonArray();
        await File.WriteAllTextAsync(file, json.ToJsonString(), TestContext.Current.CancellationToken);

        var exitCode = await Run("tenants", "list", "--config", _config);

        exitCode.ShouldBe(ExitCodes.Ok);
        _out.ToString().ShouldContain("prüfen");
    }

    [Fact]
    public async Task InvalidTenantReturnsValidationErrorsWithGermanMessages()
    {
        var file = Path.Combine(_config, "tenants", "MUSTER", "tenant.json");
        await File.WriteAllTextAsync(file, (await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken)).Replace("DE0000000", "TODO", StringComparison.Ordinal), TestContext.Current.CancellationToken);

        var exitCode = await Run("tenants", "validate", "MUSTER", "--config", _config);

        exitCode.ShouldBe(ExitCodes.ValidationErrors);
        _out.ToString().ShouldContain("[Fehler] TEN002 customsSoftware.eori: Der Wert ist noch ein Platzhalter.");
        _out.ToString().ShouldContain("Daten fehlen");
    }

    [Fact]
    public async Task UnreadableTenantIsReported()
    {
        await File.WriteAllTextAsync(Path.Combine(_config, "tenants", "MUSTER", "tenant.json"), "{", TestContext.Current.CancellationToken);

        (await Run("tenants", "validate", "--config", _config)).ShouldBe(ExitCodes.ValidationErrors);
        _out.ToString().ShouldContain("nicht lesbar");
        _out.ToString().ShouldContain("enthält in Zeile");
    }

    [Fact]
    public async Task MissingGlobalSettingsIsAnError()
    {
        File.Delete(Path.Combine(_config, "global.json"));

        (await Run("tenants", "list", "--config", _config)).ShouldBe(ExitCodes.ValidationErrors);
        _error.ToString().ShouldContain("„global.json“ wurde nicht gefunden.");
    }

    [Fact]
    public async Task EmptyConfigurationListsNoTenants()
    {
        Directory.Delete(Path.Combine(_config, "tenants"), recursive: true);

        (await Run("tenants", "list", "--config", _config)).ShouldBe(ExitCodes.Ok);
        _out.ToString().ShouldContain("Es sind keine Mandanten angelegt.");
    }

    [Theory]
    [InlineData("tenants", "list")]
    [InlineData("tenants", "validate", "--config", "Z:\\does\\not\\exist")]
    [InlineData("tenants", "validate", "CON", "--config", "{config}")]
    [InlineData("tenants", "frobnicate")]
    [InlineData("invoice", "read", "a.pdf")]
    public async Task UsageErrorsReturnTwo(params string[] args)
    {
        var resolved = args.Select(a => a == "{config}" ? _config : a).ToArray();

        (await Run(resolved)).ShouldBe(ExitCodes.Usage);
        _error.ToString().ShouldNotBeEmpty();
    }

    [Fact]
    public async Task InvoiceReadIsNotImplementedYet()
    {
        (await Run("invoice", "read", "a.pdf", "--tenant", "MUSTER")).ShouldBe(ExitCodes.NotImplemented);
        _error.ToString().ShouldContain("noch nicht umgesetzt");
    }

    private Task<int> Run(params string[] args) =>
        CliApplication.RunAsync(args, new CliConsole(_out, _error, name => _environment.GetValueOrDefault(name)), CancellationToken.None);
}
