using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Tenants;
using ZollAusfuhr.Application.Tests.Fakes;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Tests.Tenants;

public sealed class SettingsComparerTests
{
    private static readonly DestinationCountry Switzerland = new() { Country = "CH", ExitCustomsOffice = "DE004055", TransportMode = "3" };
    private static readonly Tenant Before = Samples.Tenant("MUSTER") with { DestinationCountries = [Switzerland] };

    [Fact]
    public void TheSameSettingsHaveNoChanges() =>
        SettingsComparer.Compare(Before, Before with { GoodsLocations = [.. Before.GoodsLocations] }).ShouldBeEmpty();

    [Fact]
    public void AChangedValueIsNamedWithItsEntryAndBothValues()
    {
        var after = Before with
        {
            DestinationCountries = [Switzerland with { ExitCustomsOffice = "DE004056", Preference = new DestinationPreference(PreferenceMode.MovementCertificate, "de") }],
        };

        SettingsComparer.Compare(Before, after).ShouldBe(
        [
            new SettingsChange(SettingsChangeKind.Changed, "destinationCountries", "CH", "exitCustomsOffice", "DE004055", "DE004056"),
            new SettingsChange(SettingsChangeKind.Changed, "destinationCountries", "CH", "preference.mode", "", "MovementCertificate"),
            new SettingsChange(SettingsChangeKind.Changed, "destinationCountries", "CH", "preference.language", "", "de"),
        ]);
    }

    [Fact]
    public void ARenamedEntryIsOneChangeAndNotARemovalAndANewEntry()
    {
        var after = Before with { GoodsLocations = [Samples.Location() with { Name = "Lager Nord" }] };

        SettingsComparer.Compare(Before, after)
            .ShouldBe([new SettingsChange(SettingsChangeKind.Changed, "goodsLocations", "Hauptlager", "name", "Hauptlager", "Lager Nord")]);
    }

    [Fact]
    public void AnotherEntryInThePlaceOfARemovedOneIsARemovalAndANewEntry()
    {
        var norway = new DestinationCountry { Country = "NO", ExitCustomsOffice = "SE060340", Transit = ["DK", "SE"], TransportMode = "3" };

        var changes = SettingsComparer.Compare(Before, Before with { DestinationCountries = [norway] });

        changes.Where(c => c.Kind == SettingsChangeKind.Added).Select(c => (c.Entry, c.Field, c.Old, c.New)).ShouldBe(
            [("NO", "country", null, "NO"), ("NO", "exitCustomsOffice", null, "SE060340"), ("NO", "transit", null, "DK, SE"), ("NO", "transportMode", null, "3")]);
        changes.Where(c => c.Kind == SettingsChangeKind.Removed).Select(c => (c.Entry, c.Field, c.Old, c.New)).ShouldBe(
            [("CH", "country", "CH", null), ("CH", "exitCustomsOffice", "DE004055", null), ("CH", "transportMode", "3", null)]);
    }

    [Fact]
    public void RemovingTheFirstEntryLeavesTheOthersUnchanged()
    {
        var norway = new DestinationCountry { Country = "NO", ExitCustomsOffice = "SE060340", TransportMode = "3" };

        SettingsComparer.Compare(Before with { DestinationCountries = [Switzerland, norway] }, Before with { DestinationCountries = [norway] })
            .ShouldAllBe(c => c.Kind == SettingsChangeKind.Removed && c.Entry == "CH");
    }

    [Fact]
    public void SingleValuesAndStatementTextsAreNamed()
    {
        var after = Before with
        {
            Rules = Before.Rules with { ValueToleranceEur = 0.5m },
            Preference = Before.Preference with { Statements = new Dictionary<string, string> { ["ApprovedExporter.de"] = "Neu" } },
        };

        var changes = SettingsComparer.Compare(Before, after);

        changes.ShouldContain(new SettingsChange(
            SettingsChangeKind.Changed, "rules", string.Empty, "valueToleranceEur", SettingsText.Number(Before.Rules.ValueToleranceEur), "0,5"));
        changes.ShouldContain(c => c.Section == "preference" && c.Field == "statements[ApprovedExporter.de]" && c.New == "Neu");
    }

    [Theory]
    [InlineData("0,05", true, "0,05")]
    [InlineData("6.000", true, "6000")]
    [InlineData("1.234.567,5", true, "1234567,5")]
    [InlineData("0.05", false, "0")]
    [InlineData("0.500", false, "0")]
    [InlineData("12,", false, "0")]
    [InlineData("zwölf", false, "0")]
    public void ANumberWithAPointIsOnlyReadAsThousands(string text, bool readable, string expected)
    {
        SettingsText.TryNumber(text, out var value).ShouldBe(readable);
        SettingsText.Number(value).ShouldBe(expected);
    }
}
