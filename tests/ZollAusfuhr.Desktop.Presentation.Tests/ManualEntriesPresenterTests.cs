using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Entries;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

public sealed class ManualEntriesPresenterTests
{
    private static DocumentCheck Check(bool packagesMissing = true, bool carriersMissing = false, bool officeMissing = false) => new()
    {
        Hints = new ManualEntryHints
        {
            GoodsLocations = ["Lager Nord", "Lager Süd"],
            PackagesMissing = packagesMissing,
            LoadCarriersMissing = carriersMissing,
            ExitCustomsOfficeMissing = officeMissing,
            Invoices =
            [
                new InvoiceHints("1001", "CH", "Der Ausführer erklärt …", [new ItemHints("1", "Schraube", true), new ItemHints("2", "Mutter", false)]),
            ],
        },
    };

    private static ManualEntriesDraft Draft(ManualEntriesLayout layout) => new()
    {
        Statements = [.. layout.Statements.Select(row => row.Text)],
        NetMasses = [.. layout.NetMasses.Select(row => row.Text)],
    };

    [Fact]
    public void TheLayoutAsksForWhatTheCheckLacksAndStartsAtTheFirstMissingValue()
    {
        var layout = ManualEntriesPresenter.Layout("a.pdf", Check(packagesMissing: false, carriersMissing: true, officeMissing: true), ManualInput.None);

        layout.Title.ShouldBe("Angaben ergänzen – a.pdf");
        layout.LoadCarriersMissing.ShouldBeTrue();
        layout.PackagesMissing.ShouldBeFalse();
        layout.FirstFocus.ShouldBe(EntryField.LoadCarriers);
        layout.GoodsLocations.ShouldBe(["Standard des Mandanten", "Lager Nord", "Lager Süd"]);
        layout.Statements.ShouldHaveSingleItem().Invoice.ShouldBe("1001");
        layout.NetMasses.ShouldHaveSingleItem().Position.ShouldBe("2");
    }

    [Fact]
    public void PackagesComeFirstBecauseTheLogisticsGivesThemOnTheSecondDay()
    {
        ManualEntriesPresenter.Layout("a.pdf", Check(carriersMissing: true, officeMissing: true), ManualInput.None).FirstFocus.ShouldBe(EntryField.Packages);
        // Without anything flagged the cursor starts at the packages; a row that lacks its net mass is asked for before the optional values.
        ManualEntriesPresenter.Layout("a.pdf", Check(packagesMissing: false) with { Hints = new ManualEntryHints() }, ManualInput.None).FirstFocus.ShouldBe(EntryField.Packages);
        ManualEntriesPresenter.Layout("a.pdf", Check(packagesMissing: false), ManualInput.None).FirstFocus.ShouldBe(EntryField.NetMass);
    }

    [Fact]
    public void WhatWasGivenBeforeIsShownAgainAndNoLongerCountsAsMissing()
    {
        var given = new ManualInput
        {
            Packages = 3,
            LoadCarriers = 0,
            Freight = 12.5m,
            ExitCustomsOffice = "DE004055",
            GoodsLocation = "Lager Süd",
            PreferenceStatements = [new PreferenceStatementEntry("1001", "Mein Text")],
            NetMasses = [new ItemNetMassEntry("1001", "2", 3.5m)],
        };

        var layout = ManualEntriesPresenter.Layout("a.pdf", Check(carriersMissing: true, officeMissing: true), given);

        (layout.Packages, layout.LoadCarriers, layout.Freight, layout.ExitCustomsOffice).ShouldBe(("3", "0", "12,5", "DE004055"));
        (layout.PackagesMissing, layout.LoadCarriersMissing, layout.ExitCustomsOfficeMissing).ShouldBe((false, false, false));
        layout.GoodsLocationIndex.ShouldBe(2);
        layout.Statements[0].Text.ShouldBe("Mein Text");
        layout.NetMasses.ShouldHaveSingleItem().Text.ShouldBe("3,5");
    }

    [Fact]
    public void ValidInputBecomesAManualInputInTheFormatOfTheExport()
    {
        var layout = ManualEntriesPresenter.Layout("a.pdf", Check(), ManualInput.None);
        var draft = Draft(layout) with
        {
            Packages = " 4 ",
            Repacked = true,
            LoadCarriers = "2",
            Freight = "1.250,50",
            ExitCustomsOffice = "de004055",
            GoodsLocationIndex = 1,
            Statements = ["  Eigener   Text "],
            NetMasses = ["3,5"],
        };

        var result = ManualEntriesPresenter.Validate(layout, draft);

        result.Problems.ShouldBeEmpty();
        var input = result.Input.ShouldNotBeNull();
        (input.Packages, input.Repacked, input.LoadCarriers, input.Freight, input.ExitCustomsOffice, input.GoodsLocation)
            .ShouldBe((4, true, 2, 1250.5m, "DE004055", "Lager Nord"));
        input.PreferenceStatements.ShouldBe([new PreferenceStatementEntry("1001", "Eigener Text")]);
        input.NetMasses.ShouldBe([new ItemNetMassEntry("1001", "2", 3.5m)]);
        var export = input.ToExportInput();
        (export.Packages, export.LoadCarriers, export.Freight, export.ExitCustomsOffice, export.GoodsLocation).ShouldBe((4, 2, 1250.5m, "DE004055", "Lager Nord"));
        export.Manual.PreferenceStatements.ShouldBe(input.PreferenceStatements);
        input.ToEntries().HasPackages.ShouldBeTrue();
    }

    [Fact]
    public void EmptyFieldsGiveAnEmptyInputAndTheDefaultTextIsNoEntry()
    {
        var layout = ManualEntriesPresenter.Layout("a.pdf", Check(), ManualInput.None);

        ManualEntriesPresenter.Validate(layout, Draft(layout)).Input!.IsEmpty.ShouldBeTrue();
        ManualEntriesPresenter.Validate(layout, Draft(layout) with { Statements = ["Der  Ausführer erklärt …"] }).Input!.PreferenceStatements.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(EntryField.Packages, "0")]
    [InlineData(EntryField.Packages, "abc")]
    [InlineData(EntryField.Packages, "-2")]
    [InlineData(EntryField.LoadCarriers, "-1")]
    [InlineData(EntryField.LoadCarriers, "1,5")]
    [InlineData(EntryField.Freight, "-5")]
    [InlineData(EntryField.Freight, "1.234")]
    [InlineData(EntryField.ExitCustomsOffice, "DE00405")]
    [InlineData(EntryField.NetMass, "0")]
    [InlineData(EntryField.NetMass, "1.234")]
    [InlineData(EntryField.Statement, "Zeile 1\nZeile 2")]
    public void ValuesInTheWrongFormatAreProblemsAtTheirField(EntryField field, string text)
    {
        var layout = ManualEntriesPresenter.Layout("a.pdf", Check(), ManualInput.None);
        var draft = field switch
        {
            EntryField.Packages => Draft(layout) with { Packages = text },
            EntryField.LoadCarriers => Draft(layout) with { LoadCarriers = text },
            EntryField.Freight => Draft(layout) with { Freight = text },
            EntryField.ExitCustomsOffice => Draft(layout) with { ExitCustomsOffice = text },
            EntryField.NetMass => Draft(layout) with { NetMasses = [text] },
            _ => Draft(layout) with { Statements = [text] },
        };

        var result = ManualEntriesPresenter.Validate(layout, draft);

        result.Input.ShouldBeNull();
        result.Problems.ShouldHaveSingleItem().Field.ShouldBe(field);
    }

    [Theory]
    [InlineData("3,5", 3.5)]
    [InlineData("3.5", 3.5)]
    [InlineData("0,25", 0.25)]
    [InlineData("12", 12)]
    public void MassesTakeACommaOrAnUnambiguousPoint(string text, double kilograms)
    {
        var layout = ManualEntriesPresenter.Layout("a.pdf", Check(), ManualInput.None);

        var result = ManualEntriesPresenter.Validate(layout, Draft(layout) with { NetMasses = [text] });

        result.Input!.NetMasses.ShouldHaveSingleItem().Kilograms.ShouldBe((decimal)kilograms);
    }

    [Fact]
    public void EveryOptionOfTheExportIsReachableThroughTheEntriesOrIsSetElsewhere()
    {
        // Plan D6: every option of `declaration export` can be set in the window. The options that are no entries by hand come from other
        // parts of the window: the presentation date and the rate day from the toolbar (D8), the warnings from the export dialog (D8),
        // the checks of date and log from the program itself, and the one declaration is for the replay only.
        string[] elsewhere = ["PresentationDate", "CheckPresentationDate", "CheckExportLog", "RateDay", "AcceptWarnings", "ReviewStamp", "OnlyDeclaration"];
        var asEntries = new HashSet<string>(typeof(ManualInput).GetProperties().Select(property => property.Name));
        asEntries.Add("ItemNetMasses");
        asEntries.Remove("NetMasses");
        var exportOptions = typeof(ExportInput).GetProperties().Where(property => property.CanWrite || property.GetSetMethod(nonPublic: true) is not null)
            .Select(property => property.Name).Where(name => name != "Manual");

        exportOptions.Where(name => !elsewhere.Contains(name) && !asEntries.Contains(name)).ShouldBeEmpty();

        // And the values really arrive in the export input.
        var full = new ManualInput
        {
            Packages = 1,
            Repacked = true,
            LoadCarriers = 1,
            Freight = 1m,
            NetMasses = [new ItemNetMassEntry(null, "1", 1m)],
            ExitCustomsOffice = "DE004055",
            GoodsLocation = "X",
            PreferenceStatements = [new PreferenceStatementEntry(null, "T")],
        }.ToExportInput();
        (full.Packages, full.Repacked, full.LoadCarriers, full.Freight, full.ExitCustomsOffice, full.GoodsLocation)
            .ShouldBe((1, true, 1, 1m, "DE004055", "X"));
        full.ItemNetMasses.Count.ShouldBe(1);
        full.PreferenceStatements.Count.ShouldBe(1);
    }

    private static DocumentCheck TwoDeclarations() => new()
    {
        Hints = new ManualEntryHints
        {
            DeclarationPerInvoice = true,
            PackagesMissing = true,
            LoadCarriersMissing = true,
            Invoices =
            [
                new InvoiceHints("1001", "CH", null, []) { PackagesMissing = true, LoadCarriersMissing = true },
                new InvoiceHints("1002", "CH", null, []) { LoadCarriersMissing = true },
            ],
        },
    };

    [Fact]
    public void ADocumentOfSeveralDeclarationsAsksForPackagesLoadCarriersAndFreightPerInvoice()
    {
        var layout = ManualEntriesPresenter.Layout("a.pdf", TwoDeclarations(), ManualInput.None);

        layout.Declarations.Select(row => row.Invoice).ShouldBe(["1001", "1002"]);
        layout.Declarations.Select(row => row.PackagesMissing).ShouldBe([true, false]);
        layout.Declarations.Select(row => row.LoadCarriersMissing).ShouldBe([true, true]);
        layout.PackagesMissing.ShouldBeFalse();
        layout.LoadCarriersMissing.ShouldBeFalse();
        layout.FirstFocus.ShouldBe(EntryField.DeclarationPackages);
    }

    [Fact]
    public void TheValuesTypedPerDeclarationBecomeEntriesOfThatInvoiceAndAnEmptyRowIsNoEntry()
    {
        var layout = ManualEntriesPresenter.Layout("a.pdf", TwoDeclarations(), ManualInput.None);
        var draft = Draft(layout) with
        {
            Declarations = [new DeclarationDraft("3", "1", "12,50"), new DeclarationDraft(string.Empty, string.Empty, string.Empty)],
        };

        var result = ManualEntriesPresenter.Validate(layout, draft);

        result.Problems.ShouldBeEmpty();
        var input = result.Input.ShouldNotBeNull();
        input.PerInvoice.ShouldBe([new InvoiceEntry("1001", 3, 1, 12.5m)]);
        input.Packages.ShouldBeNull();
        input.ToExportInput().PerInvoice.ShouldBe(input.PerInvoice);
        ManualEntriesPresenter.Layout("a.pdf", TwoDeclarations(), input).Declarations[0].Packages.ShouldBe("3");
    }

    [Fact]
    public void AWrongValueOfADeclarationNamesItsRow()
    {
        var layout = ManualEntriesPresenter.Layout("a.pdf", TwoDeclarations(), ManualInput.None);
        var draft = Draft(layout) with
        {
            Declarations = [new DeclarationDraft("0", string.Empty, string.Empty), new DeclarationDraft("2", "x", "-1")],
        };

        var problems = ManualEntriesPresenter.Validate(layout, draft).Problems;

        problems.Select(problem => (problem.Field, problem.Index)).ShouldBe(
            [(EntryField.DeclarationPackages, 0), (EntryField.DeclarationLoadCarriers, 1), (EntryField.DeclarationFreight, 1)]);
    }
}
