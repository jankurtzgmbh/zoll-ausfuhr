using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Currency;
using ZollAusfuhr.Domain.Declarations;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;
using static ZollAusfuhr.Application.Tests.Validation.ValidationFixtures;

namespace ZollAusfuhr.Application.Tests.Declarations;

public sealed class DeclarationBuilderTests
{
    private static readonly ExportInput Input = new() { PresentationDate = new DateOnly(2027, 1, 5) };

    [Fact]
    public void CompleteInvoiceBecomesADeclaration()
    {
        var result = Build([Invoice()]);

        result.Issues.ShouldBeEmpty();
        var declaration = result.Declaration.ShouldNotBeNull();
        declaration.Reference.ShouldBe("1001");
        declaration.InvoiceNumbers.ShouldBe(["1001"]);
        declaration.DeliveryNoteReference.ShouldBe("DN-1");
        declaration.Destination.Value.ShouldBe("CH");
        declaration.Consignee.Name.ShouldBe("Muster AG");
        declaration.Incoterm.Value.ShouldBe("DAP");
        declaration.IncotermPlace.ShouldBe("Basel");
        declaration.ExportCustomsOffice.Value.ShouldBe("DE000000");
        declaration.ExitCustomsOffice.Value.ShouldBe("DE004055");
        declaration.TransportMode.ShouldBe("3");
        declaration.InvoiceValue.ShouldBe(Money.Euro(100m));
        declaration.GrossMass.Kilograms.ShouldBe(20m);
        declaration.Packages.ShouldBe(1);
        declaration.PresentationFrom.ShouldBe(new DateTime(2027, 1, 5, 8, 0, 0));
        declaration.PresentationTo.ShouldBe(new DateTime(2027, 1, 5, 10, 0, 0));
        declaration.Declarant.Customs.CompanyNumber.ShouldBe("999");
        declaration.Items.Count.ShouldBe(1);
    }

    [Fact]
    public void LinesWithTheSameCodeOriginAndStateAreOneItemSortedByCodeAndOrigin()
    {
        var invoice = Invoice() with
        {
            GrossMassIncludingLoadCarriers = Mass.TryCreate(100m).Value,
            Items =
            [
                Item("1", 100m),
                Item("2", 50m) with { HsCode = Hs("94016900") },
                Item("3", 25.5m) with { Description = "Stuhl" },
            ],
        };

        var items = Built(invoice).Items;

        items.Select(item => item.HsCode.Value).ShouldBe(["94016900", "94036090"]);
        items.Select(item => item.Number).ShouldBe([1, 2]);
        items[1].Value.Amount.ShouldBe(125.5m);
        items[1].NetMass.Kilograms.ShouldBe(20m);
        items[1].Description.ShouldBe("Tisch, Stuhl");
        items[1].SourcePositions.ShouldBe(["1", "3"]);
    }

    [Fact]
    public void LinesWithDifferentOriginOrStateStaySeparate()
    {
        var invoice = Invoice() with
        {
            GrossMassIncludingLoadCarriers = Mass.TryCreate(100m).Value,
            Items =
            [
                Item("1"),
                Item("2") with { FederalStateOfOrigin = FederalStateCode.TryCreate("09").Value },
                Item("3") with { Origin = CountryCode.TryCreate("CN").Value, FederalStateOfOrigin = null },
            ],
        };

        var items = Built(invoice).Items;

        items.Select(item => (item.Origin.Value, item.FederalState)).ShouldBe([("CN", "99"), ("DE", "08"), ("DE", "09")]);
    }

    [Fact]
    public void ItemsOfTheSameCodeAndOriginAreSortedByFederalStateNotByTheOrderOfTheLines()
    {
        var invoice = Invoice() with
        {
            GrossMassIncludingLoadCarriers = Mass.TryCreate(100m).Value,
            Items =
            [
                Item("1") with { FederalStateOfOrigin = FederalStateCode.TryCreate("09").Value },
                Item("2") with { FederalStateOfOrigin = FederalStateCode.TryCreate("08").Value },
            ],
        };

        var items = Built(invoice).Items;

        items.Select(item => (item.Number, item.FederalState)).ShouldBe([(1, "08"), (2, "09")]);
        items.Select(item => item.SourcePositions[0]).ShouldBe(["2", "1"]);
    }

    [Fact]
    public void LineWithoutValueAddsItsNetMassToTheMainItem()
    {
        var invoice = Invoice() with
        {
            GrossMassIncludingLoadCarriers = Mass.TryCreate(100m).Value,
            Items =
            [
                Item("10", 100m),
                Item("10-1", 0m) with { NetMass = Mass.TryCreate(2.5m).Value, HsCode = Hs("94016900") },
                Item("20", 40m) with { HsCode = Hs("94016900") },
            ],
        };

        var items = Built(invoice).Items;

        items.Single(item => item.HsCode.Value == "94036090").NetMass.Kilograms.ShouldBe(12.5m);
        items.Single(item => item.HsCode.Value == "94016900").NetMass.Kilograms.ShouldBe(10m);
    }

    [Fact]
    public void EXP009LineWithoutValueAndWithoutMainItemWarnsAndIsLeftOut()
    {
        var invoice = Invoice() with { Items = [Item("10", 100m), Item("30-1", 0m)] };

        var result = Build([invoice]);

        result.Issues.Select(issue => (issue.Code, issue.Severity)).ShouldBe([("EXP009", Severity.Warning)]);
        result.Declaration.ShouldNotBeNull().Items.Single().NetMass.Kilograms.ShouldBe(10m);
    }

    [Fact]
    public void MainPositionIsLookedUpWithinTheSameInvoice()
    {
        var first = Invoice("1001") with { Items = [Item("10", 100m)] };
        var second = Invoice("1002") with { Items = [Item("10-1", 0m)] };

        var result = Build([first, second]);

        result.Issues.Select(issue => issue.Code).ShouldBe(["EXP009"]);
    }

    [Theory]
    [InlineData("DE", "00")]
    [InlineData("FR", "00")]
    [InlineData("CN", "40")]
    public void PreviousProcedureIs00ForEuOriginAndOtherwise40(string origin, string expected)
    {
        var item = Item("1") with { Origin = CountryCode.TryCreate(origin).Value, FederalStateOfOrigin = null };
        var invoice = Invoice() with { Items = [item] };

        var result = origin == "DE" ? Built(Invoice()) : Built(invoice);

        result.Items.Single().PreviousProcedure.ShouldBe(expected);
    }

    [Theory]
    [InlineData("100.49", 100)]
    [InlineData("100.50", 101)]
    [InlineData("0.40", 0)]
    public void StatisticalValueIsRoundedToWholeEuros(string value, int expected)
    {
        var invoice = Invoice() with { Items = [Item("1", decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture))] };

        Built(invoice).Items.Single().StatisticalValue.ShouldBe(expected);
    }

    [Fact]
    public void SpecialUnitQuantityIsSetForConfiguredCodePrefixes()
    {
        var tenant = Tenant(t => t with { Rules = t.Rules with { SpecialUnitHsPrefixes = ["6601"] } });
        var umbrella = Item("1") with { HsCode = Hs("66019100"), Quantity = Quantity.TryCreate(3m, "Stk").Value };
        var table = Item("2") with { Quantity = Quantity.TryCreate(7m, "Stk").Value };
        var invoice = Invoice() with { Items = [umbrella, table] };

        var items = Build([invoice], tenant).Declaration.ShouldNotBeNull().Items;

        items.Single(item => item.HsCode.Value == "66019100").SpecialUnitQuantity.ShouldBe(3);
        items.Single(item => item.HsCode.Value == "94036090").SpecialUnitQuantity.ShouldBeNull();
    }

    [Fact]
    public void GrossMassAndPackagesAreDeclaredAtItemOneOnly()
    {
        var invoice = Invoice() with { Items = [Item("1"), Item("2") with { HsCode = Hs("94016900") }], Packages = 4 };

        var items = Built(invoice).Items;

        items.Select(item => item.GrossMass.Kilograms).ShouldBe([20m, 0m]);
        items.Select(item => item.Packages).ShouldBe([4, 0]);
    }

    [Fact]
    public void GrossMassWithoutPrintedLoadCarrierMassAddsTheLoadCarriers()
    {
        var tenant = Tenant(t => t with { Rules = t.Rules with { LoadCarrierWeightKg = 20m } });
        var invoice = Invoice() with { GrossMassIncludingLoadCarriers = null };

        var declaration = Build([invoice], tenant, Input with { LoadCarriers = 2 }).Declaration.ShouldNotBeNull();

        declaration.GrossMass.Kilograms.ShouldBe(52m);
        declaration.LoadCarriers.ShouldBe(2);
    }

    [Fact]
    public void GrossMassFallsBackToTheSumOfTheLinesWithoutPrintedTotal()
    {
        var invoice = Invoice() with { GrossMassIncludingLoadCarriers = null, TotalGrossMass = null };

        Built(invoice).GrossMass.Kilograms.ShouldBe(12m);
    }

    [Fact]
    public void PackagesFromTheUserCountWhenTheInvoicePrintsNone()
    {
        var declaration = Build([Invoice() with { Packages = null }], input: Input with { Packages = 7, Repacked = true }).Declaration.ShouldNotBeNull();

        declaration.Packages.ShouldBe(7);
        declaration.Repacked.ShouldBeTrue();
    }

    [Fact]
    public void RouteRunsFromGermanyThroughTransitCountriesToTheDestination()
    {
        var tenant = Tenant(t => t with
        {
            DestinationCountries = [new DestinationCountry { Country = "NO", ExitCustomsOffice = "SE060340", Transit = ["dk", "SE", "xx1"], TransportMode = "4" }],
        });
        var invoice = Invoice() with { DeliveryAddress = Address("NO"), Importer = Address("NO") };

        var declaration = Build([invoice], tenant).Declaration.ShouldNotBeNull();

        declaration.Route.Select(stop => (stop.Sequence, stop.Country.Value)).ShouldBe([(1, "DE"), (20, "DK"), (30, "SE"), (99, "NO")]);
        declaration.TransportMode.ShouldBe("4");
    }

    [Fact]
    public void InvoicesOfOneDeclarationShareItemsFreightAndReferences()
    {
        var first = Invoice("1001") with { Freight = Money.Euro(15m), Packages = 2, GrossMassIncludingLoadCarriers = null, TotalGrossMass = Mass.TryCreate(12m).Value };
        var second = Invoice("1002") with
        {
            DeliveryNoteNumber = "DN-2",
            Packages = 3,
            TotalGrossMass = Mass.TryCreate(12m).Value,
            GrossMassIncludingLoadCarriers = Mass.TryCreate(30m).Value,
        };

        var declaration = Build([first, second]).Declaration.ShouldNotBeNull();

        declaration.Reference.ShouldBe("1001");
        declaration.InvoiceNumbers.ShouldBe(["1001", "1002"]);
        declaration.DeliveryNoteReference.ShouldBe("DN-1");
        declaration.Items.Single().Value.Amount.ShouldBe(200m);
        declaration.InvoiceValue.Amount.ShouldBe(215m);
        declaration.Packages.ShouldBe(5);
        declaration.GrossMass.Kilograms.ShouldBe(30m);
    }

    [Fact]
    public void GoodsLocationIsFoundByNameOrDefaulted()
    {
        var other = new GoodsLocation { Name = "Halle 2", Street = "Weg 2", PostalCode = "70000", City = "Musterstadt", ExportCustomsOffice = "DE111111" };
        var tenant = Tenant(t => t with { GoodsLocations = [.. t.GoodsLocations, other] });

        var named = Build([Invoice()], tenant, Input with { GoodsLocation = "halle 2" }).Declaration.ShouldNotBeNull();
        var defaulted = Build([Invoice()], tenant).Declaration.ShouldNotBeNull();

        named.ExportCustomsOffice.Value.ShouldBe("DE111111");
        defaulted.GoodsLocation.Name.ShouldBe("Hauptlager");
    }

    [Fact]
    public void ExitCustomsOfficeOfTheUserWorksForACountryWithoutSettings()
    {
        var invoice = Invoice() with { DeliveryAddress = Address("US"), Importer = Address("US") };

        var declaration = Build([invoice], input: Input with { ExitCustomsOffice = "DE005555" }).Declaration.ShouldNotBeNull();

        declaration.ExitCustomsOffice.Value.ShouldBe("DE005555");
        declaration.TransportMode.ShouldBe("3");
        declaration.Route.Select(stop => stop.Country.Value).ShouldBe(["DE", "US"]);
    }

    [Fact]
    public void EXP001NothingToDeclare()
    {
        AssertOnly("EXP001", Build([]));
        AssertOnly("EXP001", Build([Invoice() with { Items = [Item("1", 0m)] }]));
    }

    [Fact]
    public void EXP002DestinationCountriesDiffer()
    {
        var other = Invoice("1002") with { DeliveryAddress = Address("NO"), Importer = Address("NO") };

        AssertOnly("EXP002", Build([Invoice(), other]));
    }

    [Fact]
    public void EXP012ConsigneesDiffer()
    {
        var other = Invoice("1002") with { DeliveryAddress = Address() with { Name = "Meier AG" } };

        var result = Build([Invoice(), other]);

        AssertOnly("EXP012", result);
        result.Issues.Single().Field.ShouldBe("invoices[1].deliveryAddress");
    }

    [Fact]
    public void EXP012IncotermsDiffer()
    {
        var result = Build([Invoice(), Invoice("1002") with { Incoterm = Incoterm.TryCreate("EXW").Value }]);

        AssertOnly("EXP012", result);
        result.Issues.Single().Field.ShouldBe("invoices[1].incoterm");
    }

    [Fact]
    public void EXP012PlacesOfDeliveryDiffer()
    {
        var result = Build([Invoice(), Invoice("1002") with { IncotermPlace = "Zürich" }]);

        AssertOnly("EXP012", result);
        result.Issues.Single().Field.ShouldBe("invoices[1].incotermPlace");
    }

    [Fact]
    public void BlanksAndCaseDoNotMakeADifferentConsignee()
    {
        var first = Address();
        var other = Invoice("1002") with { DeliveryAddress = first with { Name = $"  {first.Name.ToUpperInvariant()} ", City = first.City + " " } };

        var result = Build([Invoice(), other]);

        result.Issues.Where(issue => issue.Severity == Severity.Error).ShouldBeEmpty();
        result.Declaration.ShouldNotBeNull();
    }

    [Fact]
    public void EXP002ConsigneeWithoutCountry()
    {
        var invoice = Invoice() with { DeliveryAddress = Address() with { Country = null }, Importer = null };

        var result = Build([invoice]);

        result.Issues.Select(issue => issue.Code).ShouldBe(["EXP002"]);
        result.Declaration.ShouldBeNull();
    }

    [Theory]
    [InlineData("FR")]
    [InlineData("US")]
    public void EXP003ExitCustomsOfficeUnavailable(string country)
    {
        var invoice = Invoice() with { DeliveryAddress = Address(country), Importer = Address(country) };

        AssertOnly("EXP003", Build([invoice]));
    }

    [Fact]
    public void EXP004GoodsLocationUnavailable()
    {
        AssertOnly("EXP004", Build([Invoice()], input: Input with { GoodsLocation = "Nirgends" }));
        AssertOnly("EXP004", Build([Invoice()], Tenant(t => t with { GoodsLocations = [] })));
    }

    [Fact]
    public void EXP005ItemIncomplete()
    {
        var items = new[]
        {
            Item("1") with { HsCode = null },
            Item("2") with { Origin = null },
            Item("3") with { FederalStateOfOrigin = null },
        };

        var result = Build([Invoice() with { Items = items }]);

        result.Issues.Select(issue => issue.Code).ShouldBe(["EXP005", "EXP005", "EXP005"]);
        result.Issues.Select(issue => issue.Field).ShouldBe(["invoices[0].items[0].hsCode", "invoices[0].items[1].hsCode", "invoices[0].items[2].hsCode"]);
        result.Declaration.ShouldBeNull();
    }

    [Fact]
    public void EXP006PackagesMissing()
    {
        AssertOnly("EXP006", Build([Invoice() with { Packages = null }]));
        AssertOnly("EXP006", Build([Invoice()], input: Input with { Packages = 0 }));
    }

    [Fact]
    public void EXP007GrossMassUnknown()
    {
        var items = new[] { Item("1") with { GrossMass = null } };

        AssertOnly("EXP007", Build([Invoice() with { Items = items, TotalGrossMass = null, GrossMassIncludingLoadCarriers = null }]));
    }

    [Fact]
    public void EXP008TooManyItems()
    {
        var items = Enumerable.Range(1, 3).Select(number => Item(number.ToString(System.Globalization.CultureInfo.InvariantCulture)) with { HsCode = Hs($"9403609{number}") }).ToList();
        var global = Global with { Limits = Global.Limits with { MaxDeclarationItems = 2 } };

        AssertOnly("EXP008", DeclarationBuilder.Build([Invoice() with { Items = items, GrossMassIncludingLoadCarriers = Mass.TryCreate(100m).Value }], Tenant(), global, Input));
    }

    [Fact]
    public void EXP015NegativeValue()
    {
        var discount = Item("1-1", -20m);

        AssertOnly("EXP015", Build([Invoice() with { Items = [Item("1"), discount] }]));
    }

    [Fact]
    public void EXP016GrossMassBelowNetMass()
    {
        // 10 kg net per line, three lines; the invoice prints 20 kg including load carriers.
        var invoice = Invoice() with { Items = [Item("1"), Item("2"), Item("3")] };

        AssertOnly("EXP016", Build([invoice]));
    }

    [Fact]
    public void EXP017PackagesDiffer()
    {
        AssertOnly("EXP017", Build([Invoice() with { Packages = 2 }], input: Input with { Packages = 7 }));
    }

    [Fact]
    public void PackagesGivenByHandThatMatchThePrintedOnesAreAccepted()
    {
        Build([Invoice() with { Packages = 2 }], input: Input with { Packages = 2 }).Declaration.ShouldNotBeNull().Packages.ShouldBe(2);
    }

    [Fact]
    public void GrossMassEqualToNetMassIsAccepted()
    {
        var invoice = Invoice() with { Items = [Item("1"), Item("2")], GrossMassIncludingLoadCarriers = Mass.TryCreate(20m).Value };

        Build([invoice]).Issues.ShouldNotContain(issue => issue.Code == "EXP016");
    }

    [Fact]
    public void ZeroLoadCarriersMeanLoosePackagesAndTheGoodsGrossMassCounts()
    {
        // "Colli lose" (e.g. parcels): no load carriers, so the gross mass of the goods is the gross mass of the declaration.
        var invoice = Invoice() with { GrossMassIncludingLoadCarriers = null };

        var declaration = Build([invoice], input: Input with { LoadCarriers = 0 }).Declaration.ShouldNotBeNull();

        declaration.GrossMass.Kilograms.ShouldBe(12m);
        declaration.LoadCarriers.ShouldBe(0);
    }

    [Fact]
    public void EXP010CurrenciesMixed()
    {
        var other = Item("2") with { Value = Money.TryCreate(10m, "CHF").Value };

        AssertOnly("EXP010", Build([Invoice() with { Items = [Item("1"), other] }]));
    }

    private static readonly EuroConverter UsdAt12 = new([new ExchangeRate("USD", 1.2m, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31))], new DateOnly(2027, 1, 5));

    private static Invoice UsdInvoice(decimal value) => Invoice() with
    {
        Items = [Item("1") with { Value = Money.TryCreate(value, "USD").Value }],
    };

    [Fact]
    public void EXP014ExchangeRateMissing()
    {
        AssertOnly("EXP014", Build([UsdInvoice(100m)]));
    }

    [Fact]
    public void StatisticalValueIsTheValueInWholeEuros()
    {
        var result = DeclarationBuilder.Build([UsdInvoice(100m)], Tenant(), Global, Input, UsdAt12);

        var declaration = result.Declaration.ShouldNotBeNull();
        declaration.Items.Single().StatisticalValue.ShouldBe(83);
        declaration.Items.Single().Value.Amount.ShouldBe(100m);
        declaration.Items.Single().Value.Currency.ShouldBe("USD");
    }

    [Fact]
    public void EXP011HeaderIncomplete()
    {
        AssertOnly("EXP011", Build([Invoice() with { DeliveryAddress = Address() with { Street = string.Empty } }]));
        AssertOnly("EXP011", Build([Invoice() with { IncotermPlace = null, DeliveryAddress = Address() with { City = string.Empty } }]));
        AssertOnly("EXP011", Build([Invoice() with { Incoterm = null }], Tenant(t => t with { Rules = t.Rules with { IncotermFallback = string.Empty } })));
    }

    [Fact]
    public void IncotermFallbackOfTheTenantIsUsed()
    {
        var tenant = Tenant(t => t with { Rules = t.Rules with { IncotermFallback = "EXW" } });

        Build([Invoice() with { Incoterm = null }], tenant).Declaration.ShouldNotBeNull().Incoterm.Value.ShouldBe("EXW");
    }

    [Fact]
    public void DescriptionIsCutAtTheLimitOfTheFormat()
    {
        var items = new[] { Item("1") with { Description = new string('a', 300) } };

        Built(Invoice() with { Items = items }).Items.Single().Description.Length.ShouldBe(280);
    }

    [Fact]
    public void EveryCodeHasATest()
    {
        var codes = typeof(DeclarationIssues).GetFields().Select(field => ((IssueDefinition)field.GetValue(null)!).Code).ToList();
        var tested = typeof(DeclarationBuilderTests).GetMethods().Select(method => method.Name).ToList();

        codes.Count.ShouldBe(16);
        foreach (var code in codes)
        {
            tested.ShouldContain(name => name.StartsWith(code, StringComparison.Ordinal), code);
        }
    }

    private static DeclarationBuildResult Build(IReadOnlyList<Invoice> invoices, Tenant? tenant = null, ExportInput? input = null) =>
        DeclarationBuilder.Build(invoices, tenant ?? Tenant(), Global, input ?? Input);

    private static ExportDeclaration Built(Invoice invoice)
    {
        var result = Build([invoice]);
        result.Issues.Where(issue => issue.Severity == Severity.Error).ShouldBeEmpty();
        return result.Declaration.ShouldNotBeNull();
    }

    private static void AssertOnly(string code, DeclarationBuildResult result)
    {
        result.Issues.Select(issue => issue.Code).ShouldBe([code]);
        result.Declaration.ShouldBeNull();
    }

    private static HsCode Hs(string value) => HsCode.TryCreate(value).Value;
}
