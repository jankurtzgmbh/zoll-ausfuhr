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
    private static readonly Assembly Composition = ZollAusfuhr.Composition.AssemblyReference.Assembly;
    private static readonly Assembly Presentation = ZollAusfuhr.Desktop.Presentation.AssemblyReference.Assembly;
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
            Composition,
            [
                "ZollAusfuhr.Application", "ZollAusfuhr.Domain", "ZollAusfuhr.Pdf",
                "ZollAusfuhr.Export.ZAtlas", "ZollAusfuhr.Storage.Json", "ZollAusfuhr.Rates.Zoll",
            ]
        },
        { Presentation, ["ZollAusfuhr.Application", "ZollAusfuhr.Domain"] },

        // The desktop reaches the adapters only through the shared composition, never directly.
        { Desktop, ["ZollAusfuhr.Desktop.Presentation", "ZollAusfuhr.Composition", "ZollAusfuhr.Application", "ZollAusfuhr.Domain"] },
        { Cli, ["ZollAusfuhr.Composition", "ZollAusfuhr.Application", "ZollAusfuhr.Domain", "ZollAusfuhr.Export.ZAtlas"] },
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

    [Theory]
    [InlineData("System.Windows.Forms")]
    [InlineData("System.Drawing")]
    [InlineData("System.IO")]
    [InlineData("System.Net")]
    public void DesktopPresentationDoesNotUseUserInterfaceOrInfrastructureNamespaces(string forbiddenNamespace)
    {
        var result = Types.InAssembly(Presentation).ShouldNot().HaveDependencyOn(forbiddenNamespace).GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Theory]
    [InlineData("ZollAusfuhr.Domain")]
    [InlineData("ZollAusfuhr.Pdf")]
    [InlineData("ZollAusfuhr.Storage.Json")]
    [InlineData("ZollAusfuhr.Export.ZAtlas")]
    [InlineData("ZollAusfuhr.Rates.Zoll")]
    public void DesktopFormsHoldNoBusinessLogic(string forbiddenNamespace)
    {
        // Forms only lay out what the presenters compute (docs/ui-guidelines.md 7); domain rules and adapters stay out.
        var result = Types.InAssembly(Desktop).ShouldNot().HaveDependencyOn(forbiddenNamespace).GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void OnlyThePdfRendererUsesTheWindowsApi()
    {
        // ADR 0008: the pages are drawn by Windows.Data.Pdf behind IPdfRenderer, so that another renderer can replace it in one place.
        var users = Types.InAssembly(Desktop).That().HaveDependencyOnAny("Windows.Data", "Windows.Storage", "Windows.Foundation").GetTypes()
            .Select(type => type.FullName!)
            .ToList();

        users.ShouldNotBeEmpty();
        users.ShouldAllBe(name => name.StartsWith("ZollAusfuhr.Desktop.PdfView.WindowsPdfRenderer", StringComparison.Ordinal));
    }
}
