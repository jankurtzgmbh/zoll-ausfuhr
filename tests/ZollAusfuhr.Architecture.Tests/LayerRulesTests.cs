using System.Reflection;
using NetArchTest.Rules;
using Shouldly;
using Xunit;

namespace ZollAusfuhr.Architecture.Tests;

/// <summary>Enforces the dependency direction of the clean architecture (coding guidelines section 2).</summary>
public sealed class LayerRulesTests
{
    private const string Prefix = "ZollAusfuhr.";

    private static readonly Assembly Domain = ZollAusfuhr.Domain.AssemblyReference.Assembly;
    private static readonly Assembly Application = ZollAusfuhr.Application.AssemblyReference.Assembly;
    private static readonly Assembly Pdf = ZollAusfuhr.Pdf.AssemblyReference.Assembly;
    private static readonly Assembly Export = ZollAusfuhr.Export.ZAtlas.AssemblyReference.Assembly;
    private static readonly Assembly Rates = ZollAusfuhr.Rates.Zoll.AssemblyReference.Assembly;
    private static readonly Assembly Storage = ZollAusfuhr.Storage.Json.AssemblyReference.Assembly;
    private static readonly Assembly Desktop = ZollAusfuhr.Desktop.AssemblyReference.Assembly;
    private static readonly Assembly Cli = ZollAusfuhr.Cli.AssemblyReference.Assembly;

    public static TheoryData<Assembly, string[]> AllowedProjectReferences => new()
    {
        { Domain, [] },
        { Application, ["ZollAusfuhr.Domain"] },
        { Pdf, ["ZollAusfuhr.Application", "ZollAusfuhr.Domain"] },
        { Export, ["ZollAusfuhr.Application", "ZollAusfuhr.Domain"] },
        { Storage, ["ZollAusfuhr.Application", "ZollAusfuhr.Domain"] },
        { Rates, ["ZollAusfuhr.Application", "ZollAusfuhr.Domain"] },
        {
            Desktop,
            [
                "ZollAusfuhr.Application", "ZollAusfuhr.Domain", "ZollAusfuhr.Pdf",
                "ZollAusfuhr.Export.ZAtlas", "ZollAusfuhr.Storage.Json", "ZollAusfuhr.Rates.Zoll",
            ]
        },
        {
            Cli,
            [
                "ZollAusfuhr.Application", "ZollAusfuhr.Domain", "ZollAusfuhr.Pdf",
                "ZollAusfuhr.Export.ZAtlas", "ZollAusfuhr.Storage.Json", "ZollAusfuhr.Rates.Zoll",
            ]
        },
    };

    [Theory]
    [MemberData(nameof(AllowedProjectReferences))]
    public void AssemblyReferencesOnlyAllowedProjects(Assembly assembly, string[] allowed)
    {
        var referenced = assembly.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(n => n.StartsWith(Prefix, StringComparison.Ordinal))
            .ToList();

        referenced.ShouldBeSubsetOf(allowed);
    }

    [Fact]
    public void DomainReferencesOnlyTheFrameworkLibrary()
    {
        var foreign = Domain.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(n => !n.StartsWith("System", StringComparison.Ordinal) && n != "netstandard" && n != "mscorlib")
            .ToList();

        foreign.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("System.IO")]
    [InlineData("System.Text.Json")]
    [InlineData("System.Xml")]
    [InlineData("System.Net")]
    [InlineData("System.Windows.Forms")]
    [InlineData("Microsoft.Extensions")]
    public void DomainDoesNotUseInfrastructureNamespaces(string forbiddenNamespace)
    {
        var result = Types.InAssembly(Domain).ShouldNot().HaveDependencyOn(forbiddenNamespace).GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Theory]
    [InlineData("System.IO")]
    [InlineData("System.Text.Json")]
    [InlineData("System.Xml")]
    [InlineData("System.Net")]
    [InlineData("System.Windows.Forms")]
    public void ApplicationDoesNotUseInfrastructureNamespaces(string forbiddenNamespace)
    {
        var result = Types.InAssembly(Application).ShouldNot().HaveDependencyOn(forbiddenNamespace).GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }
}
