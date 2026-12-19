using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Tests.Extraction;
using ZollAusfuhr.Domain.Tenants;
using static ZollAusfuhr.Application.Tests.Validation.ValidationFixtures;

namespace ZollAusfuhr.Application.Tests.Corrections;

public sealed class CorrectionPlannerTests
{
    private const string Printed = "The exporter declares preferential origin.";

    private static readonly CorrectionInput Nothing = new();

    private static readonly Domain.Configuration.GlobalSettings EuGlobal = TestLayout.Settings.Global with { EuMemberStates = ["DE", "AT"] };

    [Fact]
    public void CompleteInvoiceNeedsNoCorrection()
    {
        var plan = Plan(Invoice().Totals(240), PreferenceTenant(Printed), Nothing);

        plan.Steps.ShouldBeEmpty();
        plan.Issues.ShouldBeEmpty();
    }

    [Fact]
    public void TotalsPrintedAsZeroAreReplacedByTheSumOfTheLines()
    {
        var text = Invoice()
            .Add(40, 240, "Gross: 0,00 kg")
            .Add(40, 252, "Net: 0,00 kg")
            .Add(40, 264, "Pallets: 24,00")
            .Add(40, 276, "Packages: 2");

        var plan = Plan(text, Tenant(), Nothing);

        plan.Steps.Select(step => step.Kind).ShouldBe([CorrectionKind.TotalGrossMass, CorrectionKind.TotalNetMass]);
        var gross = plan.Steps[0];
        gross.Removals.Select(removal => removal.Text).ShouldBe(["0,00", "kg"]);
        gross.Insertions.ShouldHaveSingleItem().Text.ShouldBe("4,00 kg");
        gross.Insertions[0].Left.ShouldBe(gross.Removals[0].Left);
        gross.Insertions[0].Baseline.ShouldBe(240);
        plan.Steps[1].Insertions.ShouldHaveSingleItem().Text.ShouldBe("3,00 kg");
    }

    [Fact]
    public void ATotalThatIsNotZeroStaysAsPrinted()
    {
        var text = Invoice().Add(40, 240, "Gross: 9,00 kg").Add(40, 252, "Pallets: 24,00").Add(40, 264, "Packages: 2");

        Plan(text, Tenant(), Nothing).Steps.ShouldBeEmpty();
    }

    [Fact]
    public void LoadCarrierBlankIsFilledIntoItsLine()
    {
        var text = Invoice()
            .Add(40, 240, "Net: 3,00 kg")
            .Add(40, 252, "Bruttogewicht inkl. Ladungsträger:")
            .Add(210, 252, "__________")
            .Add(40, 264, "Packages: 2");
        var tenant = Tenant(t => t with { Rules = t.Rules with { LoadCarrierWeightKg = 25m } });

        var plan = Plan(text, tenant, new CorrectionInput { LoadCarriers = 2 });

        var step = plan.Steps.ShouldHaveSingleItem();
        step.Kind.ShouldBe(CorrectionKind.GrossMassWithLoadCarriers);
        step.Removals.ShouldBeEmpty();
        var insertion = step.Insertions.ShouldHaveSingleItem();
        insertion.Text.ShouldBe("54,00 kg");
        insertion.Left.ShouldBe(212);
        insertion.Baseline.ShouldBe(250.5);
    }

    [Fact]
    public void LoadCarrierValueIsWrittenOnTheBaselineOfItsLabelNotOfAWordOfAnotherColumn()
    {
        // A printed statement at the right stands 2 points higher, so the line's top is its top; the label keeps its own baseline.
        var text = Invoice()
            .Add(240, 40, 240, "Net: 3,00 kg")
            .Add(250, 40, 252, "Bruttogewicht inkl. Ladungsträger:")
            .Add(250, 210, 252, "__________")
            .Add(250, 330, 250, "Statement of the exporter")
            .Add(264, 40, 264, "Packages: 2");
        var tenant = Tenant(t => t with { Rules = t.Rules with { LoadCarrierWeightKg = 25m } });

        var plan = Plan(text, tenant, new CorrectionInput { LoadCarriers = 2 });

        var insertion = plan.Steps.ShouldHaveSingleItem().Insertions.ShouldHaveSingleItem();
        insertion.Baseline.ShouldBe(250.5);
        insertion.Left.ShouldBe(212);
    }

    [Fact]
    public void ATotalIsReplacedOnTheBaselineOfTheWordsItRemoves()
    {
        // The unit stands 1,5 points higher than the number; each removal is at the position of the word it removes.
        var text = Invoice()
            .Add(240, 40, 240, "Gross: 0,00")
            .Add(240, 96, 238.5, "kg")
            .Add(252, 40, 252, "Net: 3,00 kg")
            .Add(264, 40, 264, "Pallets: 24,00")
            .Add(276, 40, 276, "Packages: 2");

        var plan = Plan(text, Tenant(), Nothing);

        var gross = plan.Steps.First(step => step.Kind == CorrectionKind.TotalGrossMass);
        gross.Removals.Select(removal => removal.Baseline).ShouldBe([240, 238.5]);
        gross.Insertions.ShouldHaveSingleItem().Baseline.ShouldBe(240);
    }

    [Fact]
    public void ABlankJoinedToItsLabelIsFilledWhereTheUnderscoresStart()
    {
        var text = Invoice()
            .Add(40, 240, "Net: 3,00 kg")
            .Add(40, 252, "Bruttogewicht inkl. Ladungsträger:__________")
            .Add(40, 264, "Packages: 2");
        var tenant = Tenant(t => t with { Rules = t.Rules with { LoadCarrierWeightKg = 25m } });

        var plan = Plan(text, tenant, new CorrectionInput { LoadCarriers = 2 });

        // The word starts at 136 (two words and spaces in front); "Ladungsträger:" is 14 characters of 5 points.
        plan.Steps.ShouldHaveSingleItem().Insertions.ShouldHaveSingleItem().Left.ShouldBe(136 + 70 + 2);
    }

    [Fact]
    public void MissingLineAndPackagesAreWrittenBelowTheLowestTotal()
    {
        var text = Invoice().Add(40, 240, "Gross: 4,00 kg").Add(40, 252, "Net: 3,00 kg");
        var tenant = Tenant(t => t with { Rules = t.Rules with { LoadCarrierWeightKg = 25m } });

        var plan = Plan(text, tenant, new CorrectionInput { LoadCarriers = 1, Packages = 3, Repacked = true });

        plan.Steps.Select(step => step.Kind).ShouldBe([CorrectionKind.GrossMassWithLoadCarriers, CorrectionKind.Packages]);
        var mass = plan.Steps[0].Insertions.ShouldHaveSingleItem();
        mass.Text.ShouldBe("Bruttogewicht inkl. Ladungsträger: 29,00 kg");
        mass.Left.ShouldBe(40);
        mass.Baseline.ShouldBe(252 + (9 * 1.25));
        var packages = plan.Steps[1].Insertions.ShouldHaveSingleItem();
        packages.Text.ShouldBe("Colli: umverpackt in 3 Col.");
        packages.Baseline.ShouldBe(252 + (2 * 9 * 1.25));
        packages.FontSize.ShouldBe(9);
    }

    [Fact]
    public void PrintedPackagesAndLoadCarriersAreLeftAlone()
    {
        var text = Invoice().Add(40, 240, "Net: 3,00 kg").Add(40, 252, "Pallets: 24,00").Add(40, 264, "Packages: 2");

        Plan(text, Tenant(), new CorrectionInput { Packages = 9, LoadCarriers = 3 }).Steps.ShouldBeEmpty();
    }

    [Fact]
    public void WithoutAnyTotalThereIsNoPlaceForNewLines()
    {
        var plan = Plan(Invoice(), Tenant(), new CorrectionInput { LoadCarriers = 1, Packages = 3 });

        plan.Steps.ShouldBeEmpty();
        plan.Issues.Select(issue => (issue.Code, issue.Field)).ShouldBe([("COR001", "grossMassIncludingLoadCarriers"), ("COR001", "packages")]);
    }

    [Fact]
    public void ADifferentStatementReplacesThePrintedLines()
    {
        var plan = Plan(Invoice().Totals(240), PreferenceTenant("The exporter confirms EU origin."), Nothing);

        var step = plan.Steps.ShouldHaveSingleItem();
        step.Kind.ShouldBe(CorrectionKind.ReplaceStatement);
        step.Removals.Select(removal => removal.Text).ShouldBe(["The exporter declares", "preferential origin."]);
        step.Insertions.Select(insertion => insertion.Text).ShouldBe(["The exporter", "confirms EU origin."]);
        step.Insertions.ShouldAllBe(insertion => insertion.Left == 300 && insertion.FontSize == 9);
        step.Insertions.Select(insertion => insertion.Baseline).ShouldBe([264, 276]);
    }

    [Fact]
    public void ALongStatementShrinksTheFontUntilItFits()
    {
        var wanted = "The exporter declares the goods of EU origin.";

        var plan = Plan(Invoice().Totals(240), PreferenceTenant(wanted), Nothing);

        var step = plan.Steps.ShouldHaveSingleItem();
        step.Insertions.Count.ShouldBe(2);
        step.Insertions[0].FontSize.ShouldBeLessThan(9);
        step.Insertions[0].FontSize.ShouldBeGreaterThanOrEqualTo(7);
        step.Insertions[1].Baseline.ShouldBeLessThan(276);
        plan.Issues.ShouldBeEmpty();
    }

    [Fact]
    public void AStatementThatNeverFitsIsWrittenInMoreLinesWithAWarningIfThereIsRoom()
    {
        var wanted = string.Join(' ', Enumerable.Repeat("preferential", 12));

        var plan = Plan(FreeBelowTheStatement(), PreferenceTenant(wanted), Nothing);

        var step = plan.Steps.ShouldHaveSingleItem();
        step.Insertions.Count.ShouldBeGreaterThan(2);
        step.Insertions.ShouldAllBe(insertion => insertion.FontSize == 7);
        plan.Issues.ShouldHaveSingleItem().Code.ShouldBe("COR002");
    }

    [Fact]
    public void AStatementThatNeverFitsIsNotWrittenOverPrintedTextBelowIt()
    {
        var wanted = string.Join(' ', Enumerable.Repeat("preferential", 12));

        // "Sample City, 05.02.2027" stands in the same column below the statement.
        var plan = Plan(Invoice().Totals(240), PreferenceTenant(wanted), Nothing);

        plan.Steps.ShouldBeEmpty();
        plan.Issues.ShouldHaveSingleItem().Code.ShouldBe("COR005");
    }

    [Fact]
    public void ALineThatFollowsTheStatementDirectlyIsNotRemovedWithIt()
    {
        var text = FreeBelowTheStatement().Add(300, 288, "Bank: Sample Bank, IBAN XX00");

        var plan = Plan(text, PreferenceTenant("The exporter confirms EU origin."), Nothing);

        var step = plan.Steps.ShouldHaveSingleItem();
        step.Kind.ShouldBe(CorrectionKind.ReplaceStatement);
        step.Removals.Select(removal => removal.Text).ShouldBe(["The exporter declares", "preferential origin."]);
        plan.Issues.ShouldBeEmpty();
    }

    [Fact]
    public void AStatementWithoutAClearEndIsNeitherReplacedNorRemoved()
    {
        // No full stop, no closing pattern: the third line may or may not belong to the statement.
        var text = Invoice().Add(40, 240, "Gross: 4,00 kg").Add(40, 252, "Net: 3,00 kg").Add(40, 264, "Pallets: 24,00").Add(40, 276, "Packages: 2")
            .Add(300, 264, "The exporter declares").Add(300, 276, "preferential origin of").Add(300, 288, "the goods");

        var replaced = Plan(text, PreferenceTenant("The exporter confirms EU origin."), Nothing);
        var removed = Plan(text, PreferenceTenant(Printed, threshold: 1000m), Nothing);

        replaced.Steps.ShouldBeEmpty();
        replaced.Issues.ShouldHaveSingleItem().Code.ShouldBe("COR004");
        removed.Steps.ShouldBeEmpty();
        removed.Issues.ShouldHaveSingleItem().Code.ShouldBe("COR004");
    }

    [Fact]
    public void AMissingStatementIsNotAddedOverPrintedTextOrBeyondThePage()
    {
        var below = Invoice().Add(40, 240, "Net: 3,00 kg").Add(40, 252, "Pallets: 24,00").Add(40, 264, "Packages: 2").Add(40, 276, "Sample City, 05.02.2027");
        var bottom = Invoice().Add(40, 810, "Net: 3,00 kg").Add(40, 822, "Pallets: 24,00").Add(40, 834, "Packages: 2");

        foreach (var text in new[] { below, bottom })
        {
            var plan = Plan(text, PreferenceTenant("The exporter declares origin."), Nothing);

            plan.Steps.ShouldBeEmpty();
            plan.Issues.ShouldHaveSingleItem().Code.ShouldBe("COR005");
        }
    }

    [Fact]
    public void ANewPackagesLineIsNotWrittenOverPrintedText()
    {
        var text = Invoice().Add(40, 240, "Net: 3,00 kg").Add(40, 252, "Pallets: 24,00").Add(40, 263, "Sample City, 05.02.2027");

        var plan = Plan(text, Tenant(), new CorrectionInput { Packages = 3 });

        plan.Steps.ShouldBeEmpty();
        plan.Issues.ShouldHaveSingleItem().Code.ShouldBe("COR005");
    }

    [Fact]
    public void AnEqualStatementIsNotTouchedEvenIfSpacingAndCaseDiffer()
    {
        var plan = Plan(Invoice().Totals(240), PreferenceTenant("the  EXPORTER declares\npreferential origin."), Nothing);

        plan.Steps.ShouldBeEmpty();
    }

    [Fact]
    public void TheStatementOfTheInvoiceReplacesTheDefault()
    {
        var text = Invoice().Totals(240);
        var plan = Plan(text, PreferenceTenant(Printed), Nothing, invoice => invoice with { PreferenceStatementOverride = "Own text." });

        var step = plan.Steps.ShouldHaveSingleItem();
        step.Insertions.ShouldHaveSingleItem().Text.ShouldBe("Own text.");
    }

    [Fact]
    public void AMissingStatementIsAddedBelowTheTotals()
    {
        var text = Invoice().Add(40, 240, "Net: 3,00 kg").Add(40, 252, "Pallets: 24,00").Add(40, 264, "Packages: 2");

        var plan = Plan(text, PreferenceTenant("The exporter declares origin."), Nothing);

        var step = plan.Steps.ShouldHaveSingleItem();
        step.Kind.ShouldBe(CorrectionKind.AddStatement);
        step.Removals.ShouldBeEmpty();
        step.Insertions.ShouldNotBeEmpty();
        step.Insertions.ShouldAllBe(insertion => insertion.Left == 40);
        step.Insertions[0].Baseline.ShouldBeGreaterThan(264);
        string.Join(' ', step.Insertions.Select(insertion => insertion.Text)).ShouldBe("The exporter declares origin.");
    }

    [Fact]
    public void AboveTheThresholdThePrintedStatementIsRemoved()
    {
        var tenant = PreferenceTenant(Printed, threshold: 1000m);

        var plan = Plan(Invoice().Totals(240), tenant, Nothing);

        var step = plan.Steps.ShouldHaveSingleItem();
        step.Kind.ShouldBe(CorrectionKind.RemoveStatement);
        step.Removals.Count.ShouldBe(2);
        step.Insertions.ShouldBeEmpty();
    }

    [Fact]
    public void AFixedMovementCertificateRemovesAPrintedStatement()
    {
        var tenant = WithPreference(PreferenceMode.MovementCertificate);

        var plan = Plan(Invoice().Totals(240), tenant, Nothing);

        var step = plan.Steps.ShouldHaveSingleItem();
        step.Kind.ShouldBe(CorrectionKind.RemoveStatement);
        step.Removals.Count.ShouldBe(2);
    }

    [Fact]
    public void AboveTheLimitTheRegisteredExporterStatementReplacesThePrintedOneIfConfigured()
    {
        var tenant = RexAboveTheLimit(PreferenceTenant(Printed, threshold: 1000m), "The registered exporter declares origin.");

        var step = Plan(Invoice().Totals(240), tenant, Nothing).Steps.ShouldHaveSingleItem();

        step.Kind.ShouldBe(CorrectionKind.ReplaceStatement);
        string.Join(' ', step.Insertions.Select(insertion => insertion.Text)).ShouldBe("The registered exporter declares origin.");
    }

    [Fact]
    public void WhatHappensAboveTheLimitIsConfiguredPerDestination()
    {
        var tenant = PreferenceTenant(Printed, threshold: 1000m);
        tenant = RexAboveTheLimit(tenant, "The registered exporter declares origin.") with
        {
            Preference = tenant.Preference with
            {
                AboveThresholdMode = PreferenceMode.MovementCertificate,
                Statements = new Dictionary<string, string>(tenant.Preference.Statements) { ["RegisteredExporter.de"] = "The registered exporter declares origin." },
            },
        };
        var swiss = tenant.DestinationCountries[0];

        // The tenant says EUR.1, the destination says REX.
        var withRex = tenant with { DestinationCountries = [swiss with { Preference = swiss.Preference! with { AboveThresholdMode = PreferenceMode.RegisteredExporter } }] };
        var withoutOwn = tenant with { DestinationCountries = [swiss with { Preference = swiss.Preference! with { AboveThresholdMode = null } }] };

        Plan(Invoice().Totals(240), withRex, Nothing).Steps.ShouldHaveSingleItem().Kind.ShouldBe(CorrectionKind.ReplaceStatement);
        Plan(Invoice().Totals(240), withoutOwn, Nothing).Steps.ShouldHaveSingleItem().Kind.ShouldBe(CorrectionKind.RemoveStatement);
    }

    [Fact]
    public void TheValueLimitCountsOriginatingGoodsOnly()
    {
        var tenant = PreferenceTenant(Printed, threshold: 1000m);
        ZollAusfuhr.Domain.Invoices.Invoice Marked(ZollAusfuhr.Domain.Invoices.Invoice invoice, ZollAusfuhr.Domain.Invoices.PreferenceMark mark, string origin) => invoice with
        {
            Items = [.. invoice.Items.Select(item => item with { PreferenceMark = mark, Origin = Domain.ValueObjects.CountryCode.TryCreate(origin).Value })],
        };

        // The only item (1.234,50 EUR) is above the limit of 1.000 EUR while it is an originating good ...
        Plan(Invoice().Totals(240), tenant, Nothing, invoice => Marked(invoice, ZollAusfuhr.Domain.Invoices.PreferenceMark.Preferential, "DE"))
            .Steps.ShouldHaveSingleItem().Kind.ShouldBe(CorrectionKind.RemoveStatement);

        // ... but not if it is marked non-preferential, has no mark or comes from outside the EU: the statement stays.
        Plan(Invoice().Totals(240), tenant, Nothing, invoice => Marked(invoice, ZollAusfuhr.Domain.Invoices.PreferenceMark.Unspecified, "DE")).Steps.ShouldBeEmpty();
        Plan(Invoice().Totals(240), tenant, Nothing, invoice => Marked(invoice, ZollAusfuhr.Domain.Invoices.PreferenceMark.NonPreferential, "DE")).Steps.ShouldBeEmpty();
        Plan(Invoice().Totals(240), tenant, Nothing, invoice => Marked(invoice, ZollAusfuhr.Domain.Invoices.PreferenceMark.Preferential, "CN")).Steps.ShouldBeEmpty();
    }

    [Fact]
    public void FreightDoesNotCountForTheValueLimit()
    {
        var tenant = PreferenceTenant(Printed, threshold: 1500m);

        var plan = Plan(Invoice().Totals(240), tenant, Nothing, invoice => invoice with { Freight = Domain.ValueObjects.Money.Euro(5000m) });

        plan.Steps.ShouldBeEmpty();
    }

    [Fact]
    public void TheValueLimitIsCheckedInEuroForAForeignCurrencyInvoice()
    {
        var converter = new Domain.Currency.EuroConverter(
            [new Domain.Currency.ExchangeRate("USD", 1.2m, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31))], new DateOnly(2026, 12, 18));
        var input = new CorrectionInput { Converter = converter };
        ZollAusfuhr.Domain.Invoices.Invoice InDollars(ZollAusfuhr.Domain.Invoices.Invoice invoice) => invoice with
        {
            Items = [.. invoice.Items.Select(item => item with { Value = item.Value is null ? null : Domain.ValueObjects.Money.TryCreate(item.Value.Amount, "USD").Value })],
        };

        // 1.234,50 USD are 1.028,75 EUR: below 1.100 EUR, the statement stays (in dollars the limit would have been exceeded).
        Plan(Invoice().Totals(240), PreferenceTenant(Printed, threshold: 1100m), input, InDollars).Steps.ShouldBeEmpty();

        // Above the limit in euros the statement is removed.
        Plan(Invoice().Totals(240), PreferenceTenant(Printed, threshold: 1000m), input, InDollars).Steps
            .ShouldHaveSingleItem().Kind.ShouldBe(CorrectionKind.RemoveStatement);
    }

    [Fact]
    public void AboveTheThresholdWithoutAStatementNothingHappens()
    {
        var text = Invoice().Add(40, 240, "Net: 3,00 kg").Add(40, 252, "Pallets: 24,00").Add(40, 264, "Packages: 2");

        Plan(text, PreferenceTenant(Printed, threshold: 1000m), Nothing).Steps.ShouldBeEmpty();
    }

    [Fact]
    public void ANeededStatementWithoutAnyTextIsReported()
    {
        var tenant = PreferenceTenant(null);

        var plan = Plan(Invoice().Totals(240), tenant, Nothing);

        plan.Steps.ShouldBeEmpty();
        plan.Issues.ShouldHaveSingleItem().Code.ShouldBe("COR003");
    }

    [Fact]
    public void ATenantWithoutPreferenceLeavesAPrintedStatementAlone()
    {
        Plan(Invoice().Totals(240), Tenant(), Nothing).Steps.ShouldBeEmpty();
    }

    [Fact]
    public void OtherTextOnTheLineOfATotalIsNeitherRemovedNorMoved()
    {
        // The statement stands in a column to the right of the totals, on the same baseline.
        var text = Invoice()
            .Add(40, 240, "Gross: 0,00 kg")
            .Add(300, 240, "The exporter declares")
            .Add(40, 252, "Net: 3,00 kg")
            .Add(40, 264, "Pallets: 24,00")
            .Add(40, 276, "Packages: 2");

        var plan = Plan(text, Tenant(), Nothing);

        var step = plan.Steps.ShouldHaveSingleItem();
        step.Removals.Select(removal => removal.Text).ShouldBe(["0,00", "kg"]);
        step.Insertions.ShouldHaveSingleItem().Text.ShouldBe("4,00 kg");
    }

    [Fact]
    public void WhatBelongsToTheWholeDeclarationIsLeftToTheInvoiceThatCarriesIt()
    {
        var text = Invoice().Add(40, 240, "Net: 3,00 kg").Add(40, 252, "Packages: 0");
        var tenant = PreferenceTenant("The exporter declares origin.", threshold: 6000m);
        var input = new CorrectionInput { LoadCarriers = 2, Packages = 3, WriteDeclarationTotals = false };

        Plan(text, tenant, input).Steps.ShouldBeEmpty();
        Plan(text, tenant, input with { WriteDeclarationTotals = true }).Steps.Select(step => step.Kind)
            .ShouldBe([CorrectionKind.GrossMassWithLoadCarriers, CorrectionKind.Packages, CorrectionKind.AddStatement]);
    }

    /// <summary>Totals on the left, the statement in a column at the right, and nothing below the statement.</summary>
    private static TextBuilder FreeBelowTheStatement() => Invoice()
        .Add(40, 240, "Gross: 4,00 kg").Add(40, 252, "Net: 3,00 kg").Add(40, 264, "Pallets: 24,00").Add(40, 276, "Packages: 2")
        .Add(300, 264, "The exporter declares").Add(300, 276, "preferential origin.");

    private static TextBuilder Invoice() => new TextBuilder().Header().Item(160, "1");

    private static Tenant RexAboveTheLimit(Tenant tenant, string statement) => tenant with
    {
        Preference = tenant.Preference with
        {
            AboveThresholdMode = PreferenceMode.RegisteredExporter,
            Statements = new Dictionary<string, string>(tenant.Preference.Statements) { ["RegisteredExporter.de"] = statement },
        },
    };

    private static Tenant PreferenceTenant(string? statement, decimal threshold = 6000m) => WithPreference() with
    {
        Preference = new PreferenceSettings
        {
            ValueThresholdEur = threshold,
            Statements = statement is null ? new Dictionary<string, string>() : new Dictionary<string, string> { ["WithoutAuthorisation.de"] = statement },
        },
    };

    private static CorrectionPlan Plan(
        TextBuilder text,
        Tenant tenant,
        CorrectionInput input,
        Func<ZollAusfuhr.Domain.Invoices.Invoice, ZollAusfuhr.Domain.Invoices.Invoice>? change = null)
    {
        var document = text.Build();
        var read = InvoiceExtractor.Extract(document, TestLayout.Profile, TestLayout.Settings);
        read.IsSuccess.ShouldBeTrue();
        var extracted = read.Value.Invoices.ShouldHaveSingleItem();
        if (change is not null)
        {
            extracted = extracted with { Invoice = change(extracted.Invoice) };
        }

        return new CorrectionPlanner(new FixedWidthMeasurer()).Plan(extracted, [extracted], document.Pages, tenant, TestLayout.Profile, input with { Global = EuGlobal });
    }

    /// <summary>Every character is 5 points wide at font size 9, as in the text builder.</summary>
    private sealed class FixedWidthMeasurer : ITextMeasurer
    {
        public double Width(int page, double left, double baseline, string text, double fontSize) =>
            text.Length * 5 * fontSize / 9;
    }
}
