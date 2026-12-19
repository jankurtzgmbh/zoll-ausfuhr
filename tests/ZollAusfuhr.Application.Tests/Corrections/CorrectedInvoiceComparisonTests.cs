using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Application.Tests.Extraction;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Tests.Corrections;

public sealed class CorrectedInvoiceComparisonTests
{
    private const string Statement = "The exporter declares origin.";

    [Fact]
    public void AnUntouchedInvoiceThatReadsTheSameHasNoFindings()
    {
        var document = Read(Invoice());

        CorrectedInvoiceComparison.Compare(document, document, [Planned(document)]).ShouldBeEmpty();
    }

    [Fact]
    public void ATotalThatWasWrittenHasToReadAsTheSumOfTheLines()
    {
        var before = Read(Invoice(gross: "0,00"));
        var plan = Step(CorrectionKind.TotalGrossMass);

        CorrectedInvoiceComparison.Compare(before, Read(Invoice(gross: "4,00")), [Planned(before, plan)]).ShouldBeEmpty();
        CorrectedInvoiceComparison.Compare(before, Read(Invoice(gross: "5,00")), [Planned(before, plan)])
            .ShouldHaveSingleItem().ShouldContain("total gross mass");
    }

    [Fact]
    public void ATotalNetMassCountsTheNetMassesGivenByHandForRowsThatPrintNone()
    {
        // The row prints no net mass: the same rows in both files, as a file with a corrected total reads them.
        var before = WithoutRowNetMass(Read(Invoice(net: "0,00")));
        var row = before.Invoices[0].Invoice.Items[0];
        var plan = Step(CorrectionKind.TotalNetMass);
        var manual = new ManualEntries { ItemNetMasses = [new ItemNetMassEntry(null, row.Position, 2m)] };

        // The corrected file prints the total the plan wrote, 2,00; the file itself never prints the entry.
        CorrectedInvoiceComparison.Compare(before, WithoutRowNetMass(Read(Invoice(net: "2,00"))), [Planned(before, plan)], manual).ShouldBeEmpty();
        CorrectedInvoiceComparison.Compare(before, WithoutRowNetMass(Read(Invoice(net: "2,00"))), [Planned(before, plan)])
            .ShouldHaveSingleItem().ShouldContain("total net mass");
    }

    [Fact]
    public void AValueThatChangedWithoutAStepIsReported()
    {
        var before = Read(Invoice());

        CorrectedInvoiceComparison.Compare(before, Read(Invoice(net: "5,00")), [Planned(before)])
            .ShouldHaveSingleItem().ShouldContain("total net mass");
    }

    [Fact]
    public void PackagesThatWereWrittenHaveToReadAsTheNumberOfTheUser()
    {
        var before = Read(Invoice(packages: "0"));
        var plan = Step(CorrectionKind.Packages);
        var input = new CorrectionInput { Packages = 3 };

        CorrectedInvoiceComparison.Compare(before, Read(Invoice(packages: "3")), [Planned(before, plan, input)]).ShouldBeEmpty();
        CorrectedInvoiceComparison.Compare(before, Read(Invoice(packages: "2")), [Planned(before, plan, input)])
            .ShouldHaveSingleItem().ShouldContain("packages");
    }

    [Fact]
    public void ADifferentItemLineIsReported()
    {
        var before = Read(Invoice());
        var after = Read(new TextBuilder().Header().Item(160, "2").Totals(240));

        CorrectedInvoiceComparison.Compare(before, after, [Planned(before)]).ShouldContain(finding => finding.Contains("item lines", StringComparison.Ordinal));
    }

    [Fact]
    public void ANewStatementHasToReadAsPlannedIgnoringWhiteSpaceAndCase()
    {
        var before = Read(Invoice());
        var step = new CorrectionStep(CorrectionKind.ReplaceStatement, [], [new TextInsertion(1, 300, 264, "The  EXPORTER declares", 9, 300, 264), new TextInsertion(1, 300, 276, "origin.", 9, 300, 276)]);
        var plan = new CorrectionPlan([step], []);

        CorrectedInvoiceComparison.Compare(before, Read(Invoice(statement: Statement)), [Planned(before, plan)]).ShouldBeEmpty();
        CorrectedInvoiceComparison.Compare(before, Read(Invoice(statement: "Another text.")), [Planned(before, plan)])
            .ShouldHaveSingleItem().ShouldContain("preference statement");
    }

    [Fact]
    public void ADifferentNumberOfInvoicesIsReported()
    {
        var one = Read(Invoice());
        var two = new ExtractedDocument([one.Invoices[0], one.Invoices[0]], []);

        CorrectedInvoiceComparison.Compare(one, two, []).ShouldHaveSingleItem().ShouldContain("2 invoices");
    }

    private static ExtractedDocument WithoutRowNetMass(ExtractedDocument document)
    {
        var extracted = document.Invoices[0];
        var items = extracted.Invoice.Items.Select(item => item with { NetMass = Mass.Zero }).ToList();
        return new ExtractedDocument([extracted with { Invoice = extracted.Invoice with { Items = items } }], []);
    }

    private static CorrectionPlan Step(CorrectionKind kind) => new([new CorrectionStep(kind, [], [])], []);

    private static PlannedInvoice Planned(ExtractedDocument document, CorrectionPlan? plan = null, CorrectionInput? input = null) =>
        new(0, 0m, plan ?? new CorrectionPlan([], []), input ?? new CorrectionInput(), [0]);

    private static TextBuilder Invoice(string gross = "4,00", string net = "3,00", string packages = "2", string? statement = null)
    {
        var text = new TextBuilder().Header().Item(160, "1")
            .Add(40, 240, "Terms: DAP")
            .Add(40, 252, "Total: 1.234,50")
            .Add(40, 264, $"Gross: {gross}")
            .Add(40, 276, $"Net: {net}")
            .Add(40, 288, "Pallets: 24,00")
            .Add(40, 300, $"Packages: {packages}");
        return statement is null ? text : text.Add(300, 264, statement);
    }

    private static ExtractedDocument Read(TextBuilder text)
    {
        var read = InvoiceExtractor.Extract(text.Build(), TestLayout.Profile, TestLayout.Settings);
        read.IsSuccess.ShouldBeTrue();
        return read.Value;
    }
}
