using Shouldly;
using Xunit;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Domain.Tests.Tenants;

public sealed class PreferenceStatementDefaultsTests
{
    [Fact]
    public void DestinationWithoutOwnTextUsesTheTenantTextForItsModeAndLanguage()
    {
        var (mode, language, statement) = PreferenceStatementDefaults.For(TenantSamples.Valid(), "NO");

        mode.ShouldBe(PreferenceMode.WithoutAuthorisation);
        language.ShouldBe("en");
        statement.ShouldBe("The exporter declares ...");
    }

    [Fact]
    public void DestinationTextIsTheDefaultForThatCountry()
    {
        var tenant = WithSwissStatement("Eigener Text für die Schweiz");

        PreferenceStatementDefaults.For(tenant, "ch").Statement.ShouldBe("Eigener Text für die Schweiz");
    }

    [Fact]
    public void UnknownDestinationFallsBackToTheTenantDefault()
    {
        var (mode, language, statement) = PreferenceStatementDefaults.For(TenantSamples.Valid(), "US");

        mode.ShouldBe(PreferenceMode.WithoutAuthorisation);
        language.ShouldBe("de");
        statement.ShouldBe("Der Ausführer erklärt ...");
    }

    [Fact]
    public void ModeWithoutStatementReturnsNoText()
    {
        var tenant = TenantSamples.Valid();
        tenant = tenant with
        {
            DestinationCountries = [tenant.DestinationCountries[0] with
            {
                Preference = new DestinationPreference(PreferenceMode.MovementCertificate, "de") { Statement = "ignored" },
            }],
        };

        PreferenceStatementDefaults.For(tenant, "CH").Statement.ShouldBeNull();
    }

    [Fact]
    public void DestinationTextMakesTheTenantTextOptional()
    {
        var tenant = WithSwissStatement("Eigener Text") with
        {
            Preference = TenantSamples.Valid().Preference with
            {
                Statements = new Dictionary<string, string> { ["WithoutAuthorisation.en"] = "The exporter declares ..." },
                DefaultLanguage = "en",
            },
        };

        TenantValidator.Validate(tenant, TenantSamples.Global()).ShouldBeEmpty();
    }

    [Fact]
    public void DestinationTextWithControlCharactersIsRejected()
    {
        var issues = TenantValidator.Validate(WithSwissStatement("Zeile 1\u001b[2J"), TenantSamples.Global());

        var issue = issues.ShouldHaveSingleItem();
        issue.Code.ShouldBe("TEN039");
        issue.Field.ShouldBe("destinationCountries[0].preference.statement");
    }

    [Fact]
    public void AboveTheLimitTheModeOfTheTenantApplies()
    {
        var tenant = TenantSamples.Valid();

        var (mode, language, statement) = PreferenceStatementDefaults.AboveThreshold(tenant, "CH");

        mode.ShouldBe(PreferenceMode.MovementCertificate);
        language.ShouldBe("de");
        statement.ShouldBeNull();
    }

    [Fact]
    public void AboveTheLimitTheModeOfTheDestinationWinsAndPrintsTheRegisteredExporterText()
    {
        var tenant = TenantSamples.Valid();
        var swiss = tenant.DestinationCountries[0];
        tenant = tenant with
        {
            DestinationCountries = [swiss with { Preference = swiss.Preference! with { AboveThresholdMode = PreferenceMode.RegisteredExporter } }, tenant.DestinationCountries[1]],
            Preference = tenant.Preference with
            {
                Statements = new Dictionary<string, string>(tenant.Preference.Statements) { ["RegisteredExporter.de"] = "Der Ausführer (REX) erklärt ..." },
            },
        };

        var (mode, language, statement) = PreferenceStatementDefaults.AboveThreshold(tenant, "CH");

        mode.ShouldBe(PreferenceMode.RegisteredExporter);
        language.ShouldBe("de");
        statement.ShouldBe("Der Ausführer (REX) erklärt ...");
    }

    private static Tenant WithSwissStatement(string statement)
    {
        var tenant = TenantSamples.Valid();
        var swiss = tenant.DestinationCountries[0];
        return tenant with
        {
            DestinationCountries =
            [
                swiss with { Preference = swiss.Preference! with { Statement = statement } },
                tenant.DestinationCountries[1],
            ],
        };
    }
}
