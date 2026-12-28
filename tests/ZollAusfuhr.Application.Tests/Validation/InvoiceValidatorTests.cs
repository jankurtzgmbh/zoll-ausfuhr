using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Currency;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.Items;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;
using static ZollAusfuhr.Application.Tests.Validation.ValidationFixtures;

namespace ZollAusfuhr.Application.Tests.Validation;

public sealed class InvoiceValidatorTests
{
    [Fact]
    public void CompleteInvoiceIsReady()
    {
        var result = Check(Invoice());

        result.Issues.ShouldBeEmpty();
        result.Statuses.ShouldNotContain(InvoiceStatus.DataMissing);
    }

    [Theory]
    [InlineData(ShipmentDeclarationMode.OneDeclaration)]
    [InlineData(ShipmentDeclarationMode.OneDeclarationPerInvoice)]
    public void DocumentWithoutReadableInvoicesKeepsOnlyTheFindingsOfTheExtraction(ShipmentDeclarationMode mode)
    {
        var finding = Domain.Layouts.ExtractionIssues.InvoiceNumberMissing.For("invoices[0].number", 1);

        var result = Check(new Application.Extraction.ExtractedDocument([], [finding]), Tenant(tenant => tenant with { Rules = tenant.Rules with { ShipmentDeclaration = mode } }));

        result.Issues.ShouldBe([finding]);
        result.Statuses.ShouldBeEmpty();
    }

    [Fact]
    public void EveryCodeHasATest()
    {
        var codes = typeof(InvoiceIssues).GetFields().Select(field => ((IssueDefinition)field.GetValue(null)!).Code).ToList();
        var tested = typeof(InvoiceValidatorTests).GetMethods().Select(method => method.Name).ToList();

        codes.Count.ShouldBe(50);
        codes.Distinct().Count().ShouldBe(50);
        foreach (var code in codes)
        {
            tested.ShouldContain(name => name.StartsWith(code, StringComparison.Ordinal), code);
        }
    }

    [Fact] public void INV001DeliveryNoteMissing() => Raises("INV001", Invoice() with { DeliveryNoteNumber = null });

    [Fact]
    public void INV002InvoiceNumberTooLong()
    {
        var result = Check(Invoice("1234567890123456789012345"));

        Issue(result, "INV002").Suggestion.ShouldBe("1234567890123456789012");
    }

    [Fact] public void INV003ConsigneeNameMissing() => Raises("INV003", Invoice() with { DeliveryAddress = Address() with { Name = " " } });

    [Fact] public void INV004ConsigneeStreetMissing() => Raises("INV004", Invoice() with { DeliveryAddress = Address() with { Street = string.Empty } });

    [Fact] public void INV005ConsigneePostalCodeMissing() => Raises("INV005", Invoice() with { DeliveryAddress = Address() with { PostalCode = string.Empty } });

    [Fact] public void INV006ConsigneeCityMissing() => Raises("INV006", Invoice() with { DeliveryAddress = Address() with { City = string.Empty }, IncotermPlace = "Basel" });

    [Fact] public void INV007DestinationMissing() => Raises("INV007", Invoice() with { DeliveryAddress = Address() with { Country = null } });

    [Fact] public void INV008DestinationIsEuMember() => Raises("INV008", Invoice() with { DeliveryAddress = Address("FR") });

    [Fact] public void INV009ExitCustomsOfficeMissing() => Raises("INV009", Invoice() with { DeliveryAddress = Address("JP") });

    [Fact] public void INV010IncotermFallbackUsed() => Raises("INV010", Invoice() with { Incoterm = null }, Severity.Info);

    [Fact]
    public void INV011IncotermPlaceMissing()
    {
        var noAddress = Invoice() with { IncotermPlace = null, DeliveryAddress = null, Importer = Address() with { City = string.Empty } };

        Raises("INV011", noAddress);
    }

    [Fact]
    public void IncotermPlaceFallsBackToTheCityOfTheDeliveryAddress()
    {
        Check(Invoice() with { IncotermPlace = null }).Issues.ShouldBeEmpty();
    }

    [Fact] public void INV012NoItems() => Raises("INV012", Invoice() with { Items = [], TotalValue = null });

    [Fact] public void INV013GrossMassWithLoadCarriersMissing() => Raises("INV013", Invoice() with { GrossMassIncludingLoadCarriers = null });

    [Fact] public void INV014GrossMassWithLoadCarriersTooSmall() => Raises("INV014", Invoice() with { GrossMassIncludingLoadCarriers = Mass.TryCreate(5m).Value });

    [Fact] public void INV015PackagesMissing() => Raises("INV015", Invoice() with { Packages = null });

    [Fact] public void INV016FreightNegative() => Raises("INV016", Invoice() with { Freight = Money.Euro(-1m), TotalValue = Money.Euro(99m) });

    [Fact] public void INV017HsCodeMissing() => Raises("INV017", WithItem(Item() with { HsCode = null }));

    [Fact] public void INV018OriginMissing() => Raises("INV018", WithItem(Item() with { Origin = null }));

    [Fact]
    public void INV019FederalStateMissingProposesTheTenantDefault()
    {
        var result = Check(WithItem(Item() with { FederalStateOfOrigin = null }));

        Issue(result, "INV019").Suggestion.ShouldBe("08");
    }

    [Fact] public void INV020QuantityMissing() => Raises("INV020", WithItem(Item() with { Quantity = null }));

    [Fact] public void INV021NetMassMissing() => Raises("INV021", WithItem(Item() with { NetMass = Mass.Zero }, netTotal: 0m));

    [Fact] public void INV022DescriptionMissing() => Raises("INV022", WithItem(Item() with { Description = string.Empty }));

    [Fact] public void INV023ValueMissing() => Raises("INV023", WithItem(Item() with { Value = null }, valueTotal: 0m));

    [Fact]
    public void INV045ValueNegative()
    {
        var invoice = Invoice() with { Items = [Item("1"), Item("1-1", -20m)], TotalValue = Money.Euro(80m) };

        var result = Check(invoice);

        Issue(result, "INV045").Severity.ShouldBe(Severity.Error);
        result.Issues.ShouldNotContain(issue => issue.Code == "INV024");
    }

    [Fact]
    public void INV024ZeroValueLineBelongsToTheMainItem()
    {
        var invoice = Invoice() with { Items = [Item("1"), Item("1-1", 0m)] };

        var result = Check(invoice);

        Issue(result, "INV024").Severity.ShouldBe(Severity.Info);
        result.Issues.ShouldNotContain(issue => issue.Code == "INV023");
    }

    [Fact]
    public void AZeroValueLineWithoutMainItemIsMissingData()
    {
        Raises("INV023", Invoice() with { Items = [Item("1"), Item("2", 0m)] });
    }

    [Fact] public void INV025NetMassAboveGross() => Raises("INV025", WithItem(Item() with { GrossMass = Mass.TryCreate(8m).Value }, grossTotal: 8m));

    [Fact] public void INV026ValueSumDiffers() => Raises("INV026", Invoice() with { TotalValue = Money.Euro(150m) });

    [Fact]
    public void ValueSumWithinTheToleranceIsFine()
    {
        Check(Invoice() with { TotalValue = Money.Euro(100.5m) }).Issues.ShouldBeEmpty();
    }

    [Fact]
    public void FreightCountsTowardsTheTotalValue()
    {
        Check(Invoice() with { Freight = Money.Euro(20m), TotalValue = Money.Euro(120m) }).Issues.ShouldBeEmpty();
    }

    [Fact] public void INV027NetMassSumDiffers() => Raises("INV027", Invoice() with { TotalNetMass = Mass.TryCreate(20m).Value });

    [Fact] public void INV028GrossMassSumDiffers() => Raises("INV028", Invoice() with { TotalGrossMass = Mass.TryCreate(30m).Value });

    [Fact]
    public void INV029CurrenciesMixed()
    {
        var dollar = Item() with { Value = Money.TryCreate(100m, "USD").Value };

        Raises("INV029", Invoice() with { Items = [dollar], TotalValue = Money.Euro(100m) });
    }

    [Fact]
    public void INV030GrossMassTotalComputed()
    {
        var result = Check(Invoice() with { TotalGrossMass = Mass.Zero });

        Issue(result, "INV030").Arguments.ShouldBe([12m]);
        result.Statuses.ShouldNotContain(InvoiceStatus.DataMissing);
    }

    [Fact] public void INV031NetMassTotalComputed() => Raises("INV031", Invoice() with { TotalNetMass = null }, Severity.Info);

    [Fact]
    public void INV032NonEuOriginWithoutMark()
    {
        Raises("INV032", WithItem(Item() with { Origin = CountryCode.TryCreate("ID").Value, FederalStateOfOrigin = null, PreferenceMark = PreferenceMark.Unspecified }), tenant: WithPreference());
    }

    [Fact]
    public void INV033PreferentialMarkWithNonEuOrigin()
    {
        var item = Item() with { Origin = CountryCode.TryCreate("ID").Value, FederalStateOfOrigin = null, PreferenceMark = PreferenceMark.Preferential };

        var result = Check(WithItem(item), WithPreference());

        Issue(result, "INV033");
        result.Issues.ShouldNotContain(issue => issue.Code == "INV032");
    }

    [Fact]
    public void NonEuOriginMarkedAsNonPreferentialIsFine()
    {
        var item = Item() with { Origin = CountryCode.TryCreate("ID").Value, FederalStateOfOrigin = null, PreferenceMark = PreferenceMark.NonPreferential };

        Check(WithItem(item), WithPreference()).Issues.ShouldNotContain(issue => issue.Code == "INV032" || issue.Code == "INV033");
    }

    [Fact]
    public void WithoutAPreferenceStatementNonEuOriginIsNotWarnedAbout()
    {
        var item = Item() with { Origin = CountryCode.TryCreate("ID").Value, FederalStateOfOrigin = null, PreferenceMark = PreferenceMark.Preferential };

        Check(WithItem(item)).Issues.ShouldBeEmpty();
    }

    [Fact]
    public void APrintedStatementMakesThePreferenceWarningsApplyEvenWithoutConfiguredMode()
    {
        var item = Item() with { Origin = CountryCode.TryCreate("ID").Value, FederalStateOfOrigin = null, PreferenceMark = PreferenceMark.Unspecified };

        var result = Check(Document(Extracted(WithItem(item), "statement")), Tenant());

        Issue(result, "INV032");
    }

    [Fact] public void INV034PreferenceStatementNotPrinted() => Raises("INV034", Invoice(), Severity.Info, WithPreference());

    [Fact]
    public void APrintedStatementIsNotReportedMissing()
    {
        Check(Document(Extracted(Invoice(), "statement")), WithPreference()).Issues.ShouldBeEmpty();
    }

    // Invented customs rate: 1.2 USD per euro, valid on the reference day.
    private static readonly EuroConverter UsdAt12 = new([new ExchangeRate("USD", 1.2m, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31))], new DateOnly(2026, 12, 18));

    private static Invoice UsdInvoice(decimal value) => Invoice() with
    {
        Items = [Item() with { Value = Money.TryCreate(value, "USD").Value }],
        TotalValue = Money.TryCreate(value, "USD").Value,
    };

    [Fact]
    public void INV044ExchangeRateMissing()
    {
        var result = InvoiceValidator.Validate(Document(Extracted(UsdInvoice(100m))), Tenant(), Global, ItemMemory.Empty, ManualEntries.None, EuroConverter.EuroOnly);

        var issue = Issue(result, "INV044");
        issue.Severity.ShouldBe(Severity.Error);
        issue.Arguments[0].ShouldBe("USD");
        result.Statuses.ShouldBe([InvoiceStatus.DataMissing]);
    }

    [Fact]
    public void ThresholdOfThePreferenceStatementCountsInEuros()
    {
        // 7,000 USD are 5,833.33 EUR: below the limit of 6,000 EUR. Compared unconverted it would exceed it.
        var below = InvoiceValidator.Validate(Document(Extracted(UsdInvoice(7000m))), WithPreference(), Global, ItemMemory.Empty, ManualEntries.None, UsdAt12);
        var above = InvoiceValidator.Validate(Document(Extracted(UsdInvoice(7300m))), WithPreference(), Global, ItemMemory.Empty, ManualEntries.None, UsdAt12);

        below.Issues.ShouldNotContain(issue => issue.Code == "INV035");
        Issue(above, "INV035").Arguments[0].ShouldBe(7300m / 1.2m);
    }

    [Fact]
    public void ToleranceOfTheValueSumCountsInEuros()
    {
        // The printed total is 1.00 USD off: 0.83 EUR. The tolerance (EUR) decides, not the amount in USD.
        var tenant = Tenant() with { Rules = Tenant().Rules with { ValueToleranceEur = 0.9m } };
        var invoice = UsdInvoice(100m) with { TotalValue = Money.TryCreate(101m, "USD").Value };

        InvoiceValidator.Validate(Document(Extracted(invoice)), tenant, Global, ItemMemory.Empty, ManualEntries.None, UsdAt12)
            .Issues.ShouldNotContain(issue => issue.Code == "INV026");
        InvoiceValidator.Validate(Document(Extracted(invoice)), tenant with { Rules = tenant.Rules with { ValueToleranceEur = 0.5m } }, Global, ItemMemory.Empty, ManualEntries.None, UsdAt12)
            .Issues.ShouldContain(issue => issue.Code == "INV026");
    }

    [Fact]
    public void INV035PreferenceAboveThreshold()
    {
        var invoice = Invoice() with { Items = [Item(value: 7000m)], TotalValue = Money.Euro(7000m) };

        var result = Check(invoice, WithPreference());

        Issue(result, "INV035").Arguments.ShouldBe([7000m, 6000m, "ein Präferenznachweis (EUR.1)"]);
        result.Issues.ShouldNotContain(issue => issue.Code == "INV034");
        result.Statuses.ShouldBe([InvoiceStatus.Review]);
    }

    [Fact]
    public void INV035NamesTheRegisteredExporterStatementIfThatIsConfiguredAboveTheLimit()
    {
        var invoice = Invoice() with { Items = [Item(value: 7000m)], TotalValue = Money.Euro(7000m) };
        var tenant = WithPreference();
        tenant = tenant with
        {
            Preference = tenant.Preference with
            {
                AboveThresholdMode = PreferenceMode.RegisteredExporter,
                Statements = new Dictionary<string, string>(tenant.Preference.Statements) { ["RegisteredExporter.de"] = "Der Ausführer (REX) erklärt ..." },
            },
        };

        var result = Check(Document(Extracted(invoice, "statement")), tenant);

        Issue(result, "INV035").Arguments[2].ShouldBe("die Erklärung des registrierten Ausführers (REX)");
        result.Issues.ShouldNotContain(issue => issue.Code == "INV034" || issue.Code == "INV036");
    }

    [Fact]
    public void INV035IgnoresGoodsThatAreNotOriginatingAndTheFreight()
    {
        var invoice = Invoice() with
        {
            Items = [Item(value: 7000m) with { PreferenceMark = PreferenceMark.NonPreferential }, Item("2", 5000m)],
            Freight = Money.Euro(3000m),
            TotalValue = Money.Euro(15000m),
        };

        Check(Document(Extracted(invoice, "statement")), WithPreference()).Issues.ShouldNotContain(issue => issue.Code == "INV035" || issue.Code == "INV036");
    }

    [Fact]
    public void INV036AFixedMovementCertificateAlsoRemovesAPrintedStatement()
    {
        var result = Check(Document(Extracted(Invoice(), "statement")), WithPreference(PreferenceMode.MovementCertificate));

        Issue(result, "INV036").Severity.ShouldBe(Severity.Info);
        result.Issues.ShouldNotContain(issue => issue.Code == "INV035");
    }

    [Fact]
    public void INV036PreferenceStatementWillBeRemoved()
    {
        var invoice = Invoice() with { Items = [Item(value: 7000m)], TotalValue = Money.Euro(7000m) };

        var result = Check(Document(Extracted(invoice, "statement")), WithPreference());

        Issue(result, "INV036").Severity.ShouldBe(Severity.Info);
    }

    [Fact]
    public void INV037CountriesDiffer()
    {
        Raises("INV037", Invoice() with { Importer = Address("DE") });
    }

    [Fact]
    public void INV038SimplifiedProcedurePossible()
    {
        var result = InvoiceValidator.Validate(Document(Extracted(Invoice())), Tenant(), Fakes.Samples.Global());

        Issue(result, "INV038").Severity.ShouldBe(Severity.Info);
    }

    [Fact]
    public void LargeShipmentsGetNoHintAboutTheSimplifiedProcedure()
    {
        var invoice = Invoice() with { Items = [Item(value: 2000m)], TotalValue = Money.Euro(2000m) };

        InvoiceValidator.Validate(Document(Extracted(invoice)), Tenant(), Fakes.Samples.Global()).Issues
            .ShouldNotContain(issue => issue.Code == "INV038");
    }

    [Fact]
    public void INV039DuplicateInvoiceNumber()
    {
        var result = Check(Document(Extracted(Invoice()), Extracted(Invoice())), Tenant());

        Issue(result, "INV039").Field.ShouldBe("invoices[1].number");
    }

    [Fact]
    public void INV040TooManyItems()
    {
        var global = Global with { Limits = Global.Limits with { MaxDeclarationItems = 1 } };
        var invoice = Invoice() with
        {
            Items = [Item("1"), Item("2") with { HsCode = HsCode.TryCreate("94016900").Value }],
            TotalValue = Money.Euro(200m),
            TotalNetMass = Mass.TryCreate(20m).Value,
            TotalGrossMass = Mass.TryCreate(24m).Value,
        };

        var result = InvoiceValidator.Validate(Document(Extracted(invoice)), Tenant(), global);

        Issue(result, "INV040");
    }

    [Fact]
    public void LinesThatBecomeOneCustomsItemCountOnceForTheItemLimit()
    {
        // Two lines with the same commodity code, origin and federal state are one item of the declaration.
        var global = Global with { Limits = Global.Limits with { MaxDeclarationItems = 1 } };
        var invoice = Invoice() with { Items = [Item("1"), Item("2")], TotalValue = Money.Euro(200m), TotalNetMass = Mass.TryCreate(20m).Value, TotalGrossMass = Mass.TryCreate(24m).Value };

        var result = InvoiceValidator.Validate(Document(Extracted(invoice)), Tenant(), global);

        result.Issues.ShouldNotContain(issue => issue.Code == "INV040");
    }

    [Fact]
    public void INV043TotalValueMissing()
    {
        var invoice = Invoice() with { TotalValue = null };

        var result = Check(invoice);

        Issue(result, "INV043").Severity.ShouldBe(Severity.Warning);
        result.Issues.ShouldNotContain(issue => issue.Code == "INV026");
        result.Statuses.ShouldBe([InvoiceStatus.Review]);
    }

    [Fact]
    public void INV043TotalValueOfZeroIsTreatedAsMissing() => Raises("INV043", Invoice() with { TotalValue = Money.Euro(0m) });

    [Fact]
    public void MixedCurrenciesAreStillReportedWithoutATotalValue()
    {
        var dollar = Item("1") with { Value = Money.TryCreate(100m, "USD").Value };
        var invoice = Invoice() with { Items = [dollar, Item("2")], TotalValue = null };

        var result = Check(invoice);

        Issue(result, "INV029");
        Issue(result, "INV043");
    }

    [Fact]
    public void INV041HsCodeDiffersFromMemory()
    {
        var memory = Remembered("A-1", "94036010", "DE", "08");

        var result = Check(WithItem(Item()), memory);

        var issue = Issue(result, "INV041");
        issue.Severity.ShouldBe(Severity.Info);
        issue.Arguments.ShouldBe(["1", "94036090", "94036010"]);
        result.Statuses.ShouldNotContain(InvoiceStatus.DataMissing);
    }

    [Fact]
    public void INV042OriginDiffersFromMemory()
    {
        var memory = Remembered("a-1", "94036090", "PL", null);

        var result = Check(WithItem(Item()), memory);

        var issue = Issue(result, "INV042");
        issue.Severity.ShouldBe(Severity.Info);
        issue.Arguments.ShouldBe(["1", "DE/08", "PL"]);
    }

    [Fact]
    public void MemoryProposesTheMissingHsCodeAndOrigin()
    {
        var memory = Remembered("A-1", "94036010", "DE", "05");

        var result = Check(WithItem(Item() with { HsCode = null, Origin = null, FederalStateOfOrigin = null }), memory);

        Issue(result, "INV017").Suggestion.ShouldBe("94036010");
        Issue(result, "INV018").Suggestion.ShouldBe("DE/05");
        result.Statuses.ShouldBe([InvoiceStatus.DataMissing]);
    }

    [Fact]
    public void MemoryDecidesTheProposedFederalStateBeforeTheTenantDefault()
    {
        var memory = Remembered("A-1", "94036090", "DE", "05");

        var result = Check(WithItem(Item() with { FederalStateOfOrigin = null }), memory);

        Issue(result, "INV019").Suggestion.ShouldBe("05");
        result.Issues.ShouldNotContain(issue => issue.Code == "INV042");
    }

    [Fact]
    public void MemoryWithTheSameDataAddsNothing()
    {
        Check(WithItem(Item()), Remembered("A-1", "94036090", "DE", "08")).Issues.ShouldBeEmpty();
    }

    [Fact]
    public void ItemsWithoutMemoryAreCheckedAsBefore()
    {
        var result = Check(WithItem(Item() with { HsCode = null }), Remembered("OTHER", "94036010", "DE", null));

        Issue(result, "INV017").Suggestion.ShouldBeNull();
    }

    [Fact]
    public void ErrorsGiveDataMissingAndWarningsGiveReview()
    {
        Check(Invoice() with { Packages = null }).Statuses.ShouldBe([InvoiceStatus.DataMissing]);
        Check(Invoice() with { DeliveryNoteNumber = null }).Statuses.ShouldBe([InvoiceStatus.Review]);
    }

    [Fact]
    public void ExtractionFindingsCountTowardsTheStatus()
    {
        var warning = ZollAusfuhr.Domain.Layouts.ExtractionIssues.OriginUnknown.For("invoices[0].items[0].origin", "Atlantis");
        var document = new Application.Extraction.ExtractedDocument([Extracted(Invoice())], [warning]);

        var result = InvoiceValidator.Validate(document, Tenant(), Global);

        result.Statuses.ShouldBe([InvoiceStatus.Review]);
        result.Issues.ShouldContain(warning);
    }

    [Fact]
    public void TotalsOfAConsolidatedShipmentAreCheckedOnceAndReportedAtTheLastInvoice()
    {
        var first = Invoice("1001") with { TotalValue = null, TotalNetMass = null, TotalGrossMass = null, GrossMassIncludingLoadCarriers = null, Packages = null };
        var second = Invoice("1002") with
        {
            Items = [Item("1", 50m)],
            TotalValue = Money.Euro(150m),
            TotalNetMass = Mass.TryCreate(20m).Value,
            TotalGrossMass = Mass.TryCreate(24m).Value,
            GrossMassIncludingLoadCarriers = Mass.TryCreate(30m).Value,
        };

        var result = Check(Document(Extracted(first), Extracted(second)), Tenant());

        result.Issues.ShouldBeEmpty();
        result.Statuses.ShouldBe([InvoiceStatus.Ready, InvoiceStatus.Ready]);
    }

    [Fact]
    public void ADifferingSumOfAConsolidatedShipmentIsReportedAtTheLastInvoice()
    {
        var first = Invoice("1001") with { TotalValue = null, TotalNetMass = null, TotalGrossMass = null, GrossMassIncludingLoadCarriers = null, Packages = null };
        var second = Invoice("1002") with { TotalValue = Money.Euro(500m), TotalNetMass = null, TotalGrossMass = null, GrossMassIncludingLoadCarriers = Mass.TryCreate(30m).Value };

        var result = Check(Document(Extracted(first), Extracted(second)), Tenant());

        Issue(result, "INV026").Field.ShouldBe("invoices[1].totalValue");
        result.Statuses.ShouldBe([InvoiceStatus.Ready, InvoiceStatus.Review]);
    }

    [Fact]
    public void EachInvoiceNeedsItsOwnTotalsWhenDeclaredSeparately()
    {
        var tenant = Tenant(t => t with { Rules = t.Rules with { ShipmentDeclaration = ShipmentDeclarationMode.OneDeclarationPerInvoice } });
        var first = Invoice("1001") with { Packages = null };

        var result = Check(Document(Extracted(first), Extracted(Invoice("1002"))), tenant);

        Issue(result, "INV015").Field.ShouldBe("invoices[0].packages");
        result.Statuses.ShouldBe([InvoiceStatus.DataMissing, InvoiceStatus.Ready]);
    }

    private static Invoice WithItem(LineItem item, decimal valueTotal = 100m, decimal netTotal = 10m, decimal grossTotal = 12m) =>
        Invoice() with
        {
            Items = [item],
            TotalValue = Money.Euro(valueTotal),
            TotalNetMass = Mass.TryCreate(netTotal).Value,
            TotalGrossMass = Mass.TryCreate(grossTotal).Value,
        };

    [Fact]
    public void ManualEntriesCoverWhatTheInvoiceLacks()
    {
        var invoice = Invoice() with { DeliveryAddress = Address("JP"), GrossMassIncludingLoadCarriers = null, Packages = null };
        var manual = new ManualEntries { ExitCustomsOffice = "DE004055", Packages = 3, LoadCarriers = 1 };

        Check(invoice).Issues.Select(issue => issue.Code).ShouldBeSubsetOf(["INV009", "INV013", "INV015", "INV037"]);
        Check(invoice).Issues.Where(issue => issue.Severity == Severity.Error).Select(issue => issue.Code).ShouldBe(["INV009", "INV013", "INV015"], ignoreOrder: true);
        var result = InvoiceValidator.Validate(Document(Extracted(invoice)), Tenant(), Global, ItemMemory.Empty, manual);

        result.Issues.Where(issue => issue.Severity == Severity.Error).ShouldBeEmpty();
        result.Statuses.ShouldNotContain(InvoiceStatus.DataMissing);
    }

    [Fact]
    public void ManualEntriesThatAreEmptyCoverNothing()
    {
        var invoice = Invoice() with { DeliveryAddress = Address("JP"), GrossMassIncludingLoadCarriers = null, Packages = null };
        var manual = new ManualEntries { ExitCustomsOffice = " ", Packages = 0, LoadCarriers = null };

        var result = InvoiceValidator.Validate(Document(Extracted(invoice)), Tenant(), Global, ItemMemory.Empty, manual);

        result.Issues.Where(issue => issue.Severity == Severity.Error).Select(issue => issue.Code).ShouldBe(["INV009", "INV013", "INV015"], ignoreOrder: true);
    }

    [Fact]
    public void ZeroLoadCarriersGivenByHandMeanLoosePackages()
    {
        // "Colli lose": 0 load carriers is an answer, not a missing one; the gross mass of the goods counts.
        var invoice = Invoice() with { GrossMassIncludingLoadCarriers = null };
        var manual = new ManualEntries { LoadCarriers = 0 };

        var result = InvoiceValidator.Validate(Document(Extracted(invoice)), Tenant(), Global, ItemMemory.Empty, manual);

        result.Issues.ShouldNotContain(issue => issue.Code == "INV013");
    }

    [Fact]
    public void INV046FreightDiffersFromEntry()
    {
        var invoice = Invoice() with { Freight = Money.Euro(15m), TotalValue = Money.Euro(115m) };

        var differing = InvoiceValidator.Validate(Document(Extracted(invoice)), Tenant(), Global, ItemMemory.Empty, new ManualEntries { Freight = 20m });
        var agreeing = InvoiceValidator.Validate(Document(Extracted(invoice)), Tenant(), Global, ItemMemory.Empty, new ManualEntries { Freight = 15m });

        Issue(differing, "INV046").Severity.ShouldBe(Severity.Error);
        agreeing.Issues.ShouldNotContain(issue => issue.Code == "INV046");
    }

    [Fact]
    public void INV047NetMassDiffersFromEntry()
    {
        var document = Document(Extracted(Invoice()));

        var differing = InvoiceValidator.Validate(document, Tenant(), Global, ItemMemory.Empty, new ManualEntries { ItemNetMasses = [new ItemNetMassEntry(null, "1", 3m)] });
        var agreeing = InvoiceValidator.Validate(document, Tenant(), Global, ItemMemory.Empty, new ManualEntries { ItemNetMasses = [new ItemNetMassEntry(null, "1", 10m)] });

        Issue(differing, "INV047").Severity.ShouldBe(Severity.Error);
        agreeing.Issues.ShouldNotContain(issue => issue.Code == "INV047");
    }

    [Fact]
    public void INV048NetMassEntryWithoutItem()
    {
        var document = Document(Extracted(Invoice()), Extracted(Invoice("1002")));

        var unknownPosition = InvoiceValidator.Validate(document, Tenant(), Global, ItemMemory.Empty, new ManualEntries { ItemNetMasses = [new ItemNetMassEntry("1002", "7", 3m)] });
        var unknownInvoice = InvoiceValidator.Validate(document, Tenant(), Global, ItemMemory.Empty, new ManualEntries { ItemNetMasses = [new ItemNetMassEntry("9999", "1", 3m)] });
        // Without an invoice number the entry is ambiguous for a document of several invoices.
        var ambiguous = InvoiceValidator.Validate(document, Tenant(), Global, ItemMemory.Empty, new ManualEntries { ItemNetMasses = [new ItemNetMassEntry(null, "1", 10m)] });

        Issue(unknownPosition, "INV048").Severity.ShouldBe(Severity.Error);
        Issue(unknownInvoice, "INV048").Severity.ShouldBe(Severity.Error);
        Issue(ambiguous, "INV048").Severity.ShouldBe(Severity.Error);
    }

    [Fact]
    public void PreferenceStatementGivenByHandGoesOnTheInvoiceOfItsNumberOrOnEveryInvoiceWithoutAnEntryOfItsOwn()
    {
        var document = Document(Extracted(Invoice("1001")), Extracted(Invoice("1002")));
        var manual = new ManualEntries
        {
            PreferenceStatements = [new PreferenceStatementEntry(null, "  Allgemeiner   Text "), new PreferenceStatementEntry("1002", "Eigener Text")],
        };

        var applied = ManualPreferenceStatement.Apply(document, manual);

        applied.Invoices[0].Invoice.PreferenceStatementOverride.ShouldBe("Allgemeiner Text");
        applied.Invoices[1].Invoice.PreferenceStatementOverride.ShouldBe("Eigener Text");
        ManualPreferenceStatement.Apply(document, ManualEntries.None).ShouldBeSameAs(document);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("   ", false)]
    [InlineData("Zeile 1\nZeile 2", false)]
    [InlineData("Text", true)]
    public void PreferenceStatementGivenByHandMustBePrintable(string? text, bool usable)
    {
        ManualPreferenceStatement.IsUsable(text).ShouldBe(usable);
        ManualPreferenceStatement.IsUsable(new string('x', ManualPreferenceStatement.MaxLength + 1)).ShouldBeFalse();
        var document = Document(Extracted(Invoice()));
        ManualPreferenceStatement.Apply(document, new ManualEntries { PreferenceStatements = [new PreferenceStatementEntry(null, text!)] })
            .Invoices[0].Invoice.PreferenceStatementOverride.ShouldBe(usable ? text : null);
    }

    [Fact]
    public void NetMassGivenByHandMakesUpForARowThatPrintsNoneAndNeverReplacesAPrintedOne()
    {
        var document = Document(
            Extracted(Invoice("1001")),
            Extracted(Invoice("1002") with { Items = [Item("1"), Item("2") with { NetMass = Mass.Zero }] }));
        var manual = new ManualEntries { ItemNetMasses = [new ItemNetMassEntry("1002", "2", 3m), new ItemNetMassEntry("1001", "1", 99m)] };

        var applied = ManualItemNetMass.Apply(document, manual);

        applied.Invoices[1].Invoice.Items[1].NetMass.ShouldBe(Mass.TryCreate(3m).Value);
        applied.Invoices[1].Invoice.Items[0].NetMass.ShouldBe(Mass.TryCreate(10m).Value);
        applied.Invoices[0].Invoice.Items[0].NetMass.ShouldBe(Mass.TryCreate(10m).Value);
        ManualItemNetMass.Apply(document, ManualEntries.None).ShouldBeSameAs(document);
        // The row without a net mass is an error without the entry and none with it.
        InvoiceValidator.Validate(document, Tenant(), Global).Issues.ShouldContain(issue => issue.Code == "INV021");
        InvoiceValidator.Validate(applied, Tenant(), Global, ItemMemory.Empty, manual).Issues.ShouldNotContain(issue => issue.Code == "INV021");
    }

    [Fact]
    public void FreightGivenByHandIsOnTheInvoiceBeforeItIsChecked()
    {
        var manual = new ManualEntries { Freight = 15m };
        var document = Document(Extracted(Invoice() with { TotalValue = Money.Euro(115m) }));

        var without = InvoiceValidator.Validate(document, Tenant(), Global, ItemMemory.Empty, manual);
        var applied = ManualFreight.Apply(document, manual, ShipmentDeclarationMode.OneDeclaration);
        var with = InvoiceValidator.Validate(applied, Tenant(), Global, ItemMemory.Empty, manual);

        // Without the freight on the invoice the entry contradicts the (empty) printed freight and the sum misses the printed total.
        without.Issues.ShouldContain(issue => issue.Code == "INV046");
        with.Issues.ShouldNotContain(issue => issue.Code == "INV026" || issue.Code == "INV046");
        applied.Invoices[0].Invoice.Freight.ShouldBe(Money.Euro(15m));
    }

    [Fact]
    public void FreightGivenByHandNeverReplacesPrintedFreightNorSpansSeveralDeclarations()
    {
        var printed = Document(Extracted(Invoice() with { Freight = Money.Euro(15m) }));
        var manual = new ManualEntries { Freight = 20m };

        ManualFreight.Apply(printed, manual, ShipmentDeclarationMode.OneDeclaration).ShouldBeSameAs(printed);
        ManualFreight.Apply(printed, ManualEntries.None, ShipmentDeclarationMode.OneDeclaration).ShouldBeSameAs(printed);

        var two = Document(Extracted(Invoice()), Extracted(Invoice("900102-11012027")));
        ManualFreight.Apply(two, manual, ShipmentDeclarationMode.OneDeclarationPerInvoice).ShouldBeSameAs(two);
        ManualFreight.Apply(two, manual, ShipmentDeclarationMode.OneDeclaration).Invoices[0].Invoice.Freight.ShouldBe(Money.Euro(20m));
    }

    [Fact]
    public void ManualPackagesAndLoadCarriersDoNotCoverSeveralDeclarations()
    {
        var invoice = Invoice() with { GrossMassIncludingLoadCarriers = null, Packages = null };
        var tenant = Tenant(t => t with { Rules = t.Rules with { ShipmentDeclaration = ShipmentDeclarationMode.OneDeclarationPerInvoice } });
        var other = Invoice("900102-11012027") with { GrossMassIncludingLoadCarriers = null, Packages = null };
        var document = Document(Extracted(invoice), Extracted(other));

        var result = InvoiceValidator.Validate(document, tenant, Global, ItemMemory.Empty, new ManualEntries { Packages = 3, LoadCarriers = 1 });

        result.Issues.Count(issue => issue.Code == "INV015").ShouldBe(2);
        result.Issues.Count(issue => issue.Code == "INV013").ShouldBe(2);
    }

    [Fact]
    public void PackagesAndLoadCarriersGivenForAnInvoiceCoverOnlyItsOwnDeclaration()
    {
        var first = Invoice() with { GrossMassIncludingLoadCarriers = null, Packages = null };
        var tenant = Tenant(t => t with { Rules = t.Rules with { ShipmentDeclaration = ShipmentDeclarationMode.OneDeclarationPerInvoice } });
        var second = Invoice("900102-11012027") with { GrossMassIncludingLoadCarriers = null, Packages = null };
        var document = Document(Extracted(first), Extracted(second));
        var manual = new ManualEntries { PerInvoice = [new InvoiceEntry(first.Number.Value, Packages: 3, LoadCarriers: 1)] };

        var result = InvoiceValidator.Validate(document, tenant, Global, ItemMemory.Empty, manual);

        result.Issues.Where(issue => issue.Code is "INV015" or "INV013").Select(issue => issue.Field).ShouldAllBe(field => field.StartsWith("invoices[1]", StringComparison.Ordinal));
        result.Statuses[0].ShouldNotBe(InvoiceStatus.DataMissing);
        result.Statuses[1].ShouldBe(InvoiceStatus.DataMissing);
    }

    [Fact]
    public void FreightGivenForAnInvoiceGoesOnThatInvoiceOnlyAndNeverReplacesPrintedFreight()
    {
        var printed = Invoice("900103-12012027") with { Freight = Money.Euro(7m) };
        var document = Document(Extracted(Invoice()), Extracted(Invoice("900102-11012027")), Extracted(printed));
        var manual = new ManualEntries
        {
            PerInvoice =
            [
                new InvoiceEntry("900102-11012027", Freight: 12m),
                new InvoiceEntry("900103-12012027", Freight: 99m),
                new InvoiceEntry("unknown", Freight: 1m),
            ],
        };

        var applied = ManualFreight.Apply(document, manual, ShipmentDeclarationMode.OneDeclarationPerInvoice);

        applied.Invoices[0].Invoice.Freight.ShouldBeNull();
        applied.Invoices[1].Invoice.Freight.ShouldBe(Money.Euro(12m));
        applied.Invoices[2].Invoice.Freight.ShouldBe(Money.Euro(7m));
    }

    [Fact]
    public void TheEntriesOfADeclarationAreThoseOfItsInvoiceAndNothingElseForSeveralDeclarations()
    {
        var manual = new ManualEntries
        {
            ExitCustomsOffice = "DE004055",
            Packages = 9,
            PerInvoice = [new InvoiceEntry("A", Packages: 3), new InvoiceEntry("B", LoadCarriers: 2, Freight: 5m)],
        };

        var several = manual.ForDeclaration("A", onlyDeclaration: false);
        var only = manual.ForDeclaration("B", onlyDeclaration: true);

        several.Packages.ShouldBe(3);
        several.LoadCarriers.ShouldBeNull();
        several.ExitCustomsOffice.ShouldBeNull();
        manual.ForDeclaration("C", onlyDeclaration: false).ShouldBeSameAs(ManualEntries.None);
        only.Packages.ShouldBe(9);
        only.LoadCarriers.ShouldBe(2);
        only.Freight.ShouldBe(5m);
        only.ExitCustomsOffice.ShouldBe("DE004055");
    }

    [Theory]
    [InlineData("Andere GmbH, Musterstadt", true)]
    [InlineData("Muster Möbel, Musterstadt", true)]
    [InlineData("Muster Möbel GmbH, Musterstadt", false)]
    [InlineData("MUSTER MÖBEL GMBH", false)]
    [InlineData("MusterMöbelGmbH", false)]
    [InlineData("Absender: Muster Mo\u0308bel GmbH", false)]
    [InlineData("Fuß Steuernummer-0815 Seite", false)]
    public void INV049TenantMarkerNotFound(string printed, bool warned)
    {
        var tenant = Tenant(tenant => tenant with { MarkerTexts = [" ", "Muster Möbel GmbH", "Steuernummer-0815"] });

        var result = InvoiceValidator.Validate(
            Document(Extracted(Invoice("1001")), Extracted(Invoice("1002"))), tenant, Global, ItemMemory.Empty, ManualEntries.None, EuroConverter.EuroOnly, Text(printed));

        var found = result.Issues.Where(issue => issue.Code == "INV049").ToList();
        found.Select(issue => issue.Field).ShouldBe(warned ? ["invoices[0].number", "invoices[1].number"] : []);
        found.ShouldAllBe(issue => issue.Severity == Severity.Warning && Equals(issue.Arguments[0], tenant.DisplayName));
        result.Statuses.ShouldAllBe(status => status == (warned ? InvoiceStatus.Review : InvoiceStatus.Ready));
    }

    [Theory]
    [InlineData("0123456789ABCDEF", false)]
    [InlineData("FEDCBA9876543210", false)]
    [InlineData("1111111111111111", true)]
    [InlineData(null, true)]
    public void INV049ALetterheadOfTheTenantIsEnough(string? letterhead, bool warned)
    {
        var tenant = Tenant(tenant => tenant with { MarkerTexts = [], Letterheads = ["0123456789abcdef Alt.pdf", "FEDCBA9876543210 Neu.pdf"] });
        var text = Text("Kein Name") with { Letterhead = letterhead };

        InvoiceValidator.Validate(Document(Extracted(Invoice())), tenant, Global, ItemMemory.Empty, ManualEntries.None, EuroConverter.EuroOnly, text)
            .Issues.Any(issue => issue.Code == "INV049").ShouldBe(warned);

        // A marker text in the document is enough, too, whatever the letterhead.
        InvoiceValidator.Validate(
                Document(Extracted(Invoice())), tenant with { MarkerTexts = ["Kein Name"] }, Global, ItemMemory.Empty, ManualEntries.None, EuroConverter.EuroOnly, text)
            .Issues.ShouldBeEmpty();
    }

    [Fact]
    public void WithoutMarkerTextsTheDocumentIsNotCheckedForTheTenant()
    {
        var tenant = Tenant(tenant => tenant with { MarkerTexts = [" "] });

        InvoiceValidator.Validate(Document(Extracted(Invoice())), tenant, Global, ItemMemory.Empty, ManualEntries.None, EuroConverter.EuroOnly, Text("Andere GmbH"))
            .Issues.ShouldBeEmpty();
    }

    [Fact]
    public void INV050PrintedStatementWithoutPreference()
    {
        var result = Check(Document(Extracted(Invoice(), "statement")), WithPreference(PreferenceMode.None));

        Issue(result, "INV050").Severity.ShouldBe(Severity.Warning);
        result.Issues.ShouldNotContain(issue => issue.Code == "INV036");
        result.Statuses.ShouldBe([InvoiceStatus.Review]);
        Check(Invoice(), WithPreference(PreferenceMode.None)).Issues.ShouldBeEmpty();
    }

    [Fact]
    public void INV050AlsoAppliesIfThereIsNoPreferenceAboveTheLimit()
    {
        var tenant = WithPreference();
        tenant = tenant with { Preference = tenant.Preference with { AboveThresholdMode = PreferenceMode.None } };

        var result = Check(Document(Extracted(Invoice() with { Items = [Item(value: 7000m)], TotalValue = Money.Euro(7000m) }, "statement")), tenant);

        Issue(result, "INV035");
        Issue(result, "INV050");
    }

    // One page; the words stand in two lines, as a letterhead may be broken anywhere.
    private static DocumentText Text(string printed)
    {
        var words = printed.Split(' ').Select((word, position) => new TextWord(word, position * 50, (position * 50) + 40, 20, 9)).ToList();
        return new DocumentText([new TextPage(1, 595, 842, [new TextLine(20, words.Take(2).ToList()), new TextLine(32, words.Skip(2).ToList())])]);
    }

    private static InvoiceCheckResult Check(Invoice invoice, Tenant? tenant = null) =>
        Check(Document(Extracted(invoice)), tenant ?? Tenant());

    private static InvoiceCheckResult Check(Invoice invoice, ItemMemory memory) =>
        InvoiceValidator.Validate(Document(Extracted(invoice)), Tenant(), Global, memory);

    private static ItemMemory Remembered(string itemNumber, string hs, string origin, string? state) =>
        ItemMemory.Empty.Remember(new ItemMemoryEntry
        {
            ItemNumber = itemNumber,
            HsCode = HsCode.TryCreate(hs).Value,
            Origin = CountryCode.TryCreate(origin).Value,
            FederalStateOfOrigin = state is null ? null : FederalStateCode.TryCreate(state).Value,
            LearnedOn = new DateOnly(2026, 12, 1),
        }).Value;

    private static InvoiceCheckResult Check(Application.Extraction.ExtractedDocument document, Tenant? tenant = null) =>
        InvoiceValidator.Validate(document, tenant ?? Tenant(), Global);

    private static ValidationIssue Issue(InvoiceCheckResult result, string code) =>
        result.Issues.FirstOrDefault(issue => issue.Code == code) ?? throw new Xunit.Sdk.XunitException($"{code} not raised; got: {string.Join(", ", result.Issues.Select(i => i.Code))}");

    private static void Raises(string code, Invoice invoice, Severity? severity = null, Tenant? tenant = null)
    {
        var issue = Issue(Check(invoice, tenant), code);
        if (severity is { } expected)
        {
            issue.Severity.ShouldBe(expected);
        }
    }
}
