using Shouldly;
using Xunit;
using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.Tests.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Domain.Tests.Configuration;

public sealed class GlobalSettingsTests
{
    [Fact]
    public void SampleSettingsAreValid()
    {
        GlobalSettingsValidator.Validate(TenantSamples.Global()).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Schweiz", "CH")]
    [InlineData("  SCHWEIZ ", "CH")]
    [InlineData("Oesterreich", "AT")]
    [InlineData("österreich", "AT")]
    [InlineData("Narnia", null)]
    [InlineData(null, null)]
    public void ResolveCountryNameNormalisesUmlautsAndCase(string? name, string? expected)
    {
        TenantSamples.Global().ResolveCountryName(name).ShouldBe(expected);
    }

    [Theory]
    [InlineData("Groß  Britannien", "GROSS BRITANNIEN")]
    [InlineData("Türkei", "TUERKEI")]
    [InlineData("", "")]
    public void NormalizeFoldsSharpSAndWhiteSpace(string name, string expected)
    {
        CountryNames.Normalize(name).ShouldBe(expected);
    }

    [Fact]
    public void CopyWithNewCountryNamesDoesNotChangeTheOriginal()
    {
        var original = TenantSamples.Global();

        var copy = original with { CountryNames = new Dictionary<string, string> { ["Norwegen"] = "NO" } };

        original.ResolveCountryName("Schweiz").ShouldBe("CH");
        original.ResolveCountryName("Norwegen").ShouldBeNull();
        copy.ResolveCountryName("Norwegen").ShouldBe("NO");
    }

    [Fact]
    public void IsEuMemberUsesTheConfiguredList()
    {
        var global = TenantSamples.Global();

        global.IsEuMember(CountryCode.TryCreate("fr").Value).ShouldBeTrue();
        global.IsEuMember(CountryCode.TryCreate("CH").Value).ShouldBeFalse();
    }

    [Fact]
    public void InvalidEntriesAreReported()
    {
        var settings = new GlobalSettings
        {
            EuMemberStates = ["de"],
            CountryNames = new Dictionary<string, string> { ["Schweiz"] = "CHE" },
            FederalStates = new Dictionary<string, string> { ["17"] = "Nirgendwo", ["08"] = "" },
            CustomsOffices = new Dictionary<string, string> { ["de004055"] = "x" },
            Limits = new FormatLimits { InvoiceNumberMaxLength = 0, SimplifiedProcedureMaxGrossKg = -1m },
        };

        GlobalSettingsValidator.Validate(settings).Select(i => i.Code).ShouldBe(
            ["GLB001", "GLB002", "GLB003", "GLB003", "GLB004", "GLB005", "GLB005"]);
    }

    [Fact]
    public void MoreItemsThanTheFormatAllowsAreReported()
    {
        var settings = new GlobalSettings { EuMemberStates = ["DE"], Limits = new FormatLimits { MaxDeclarationItems = 1000 } };

        GlobalSettingsValidator.Validate(settings).Select(i => i.Code).ShouldBe(["GLB007"]);
    }

    [Fact]
    public void EmptyEuListIsReported()
    {
        GlobalSettingsValidator.Validate(new GlobalSettings()).Select(i => i.Code).ShouldBe(["GLB006"]);
    }

    [Fact]
    public void DefaultLimitsMatchTheTargetFormat()
    {
        var limits = new FormatLimits();

        limits.InvoiceNumberMaxLength.ShouldBe(22);
        limits.DescriptionMaxLength.ShouldBe(280);
        limits.MaxDeclarationItems.ShouldBe(999);
    }
}
