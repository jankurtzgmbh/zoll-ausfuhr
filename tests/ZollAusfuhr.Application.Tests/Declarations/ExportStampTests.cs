using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Currency;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Tests.Declarations;

/// <summary>The stamp of an export (Prüfstand): it changes with everything the export writes or the user decides on, and with nothing else.</summary>
public sealed class ExportStampTests
{
    private static readonly SerializedDeclaration File = new("E_EXP_DAT_R-1_20270110090000.xml", [1, 2, 3], "R-1");
    private static readonly byte[] Invoice = [9, 8, 7];
    private static readonly EuroConverter Rates = new([new ExchangeRate("CHF", 0.95m, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31))], new DateOnly(2027, 1, 10));

    private static readonly string[] Targets = [@"\\server\in", @"\\server\hr", string.Empty, "R-1_HR.pdf"];

    private static readonly PreferenceMode[] Preferences = [PreferenceMode.None];

    private static ValidationIssue Warning(string code, string field, params object[] arguments) => new(Severity.Warning, code, "Key_" + code, field, arguments);

    private static string Stamp(
        SerializedDeclaration? file = null, byte[]? invoice = null, EuroConverter? rates = null, params ValidationIssue[] issues) =>
        ExportStamp.Of([file ?? File], invoice ?? Invoice, rates ?? Rates, issues, Targets, Preferences);

    [Fact]
    public void TheSameExportGivesTheSameStampWhateverTheOrderOfTheWarningsAndTheTimeInTheFileName()
    {
        var first = Stamp(null, null, null, Warning("EXP013", "declaration.invoiceNumbers", "R-1", new DateOnly(2027, 1, 9), "a"), Warning("VAL020", "invoices[0].items[1]"));
        var second = Stamp(File with { FileName = "E_EXP_DAT_R-1_20270110093000.xml" }, null, null, Warning("VAL020", "invoices[0].items[1]"), Warning("EXP013", "declaration.invoiceNumbers", "R-1", new DateOnly(2027, 1, 9), "a"));

        second.ShouldBe(first);
        first.Length.ShouldBe(64);
    }

    [Fact]
    public void ANewWarningOrAnotherFieldOrArgumentOfAWarningChangesTheStamp()
    {
        var seen = Stamp(null, null, null, Warning("VAL020", "invoices[0].items[1]", 12.5m));

        Stamp(null, null, null, Warning("VAL020", "invoices[0].items[1]", 12.5m), Warning("EXP013", "declaration.invoiceNumbers")).ShouldNotBe(seen);
        Stamp(null, null, null, Warning("VAL020", "invoices[0].items[2]", 12.5m)).ShouldNotBe(seen);
        Stamp(null, null, null, Warning("VAL020", "invoices[0].items[1]", 13.5m)).ShouldNotBe(seen);
    }

    [Fact]
    public void AnotherFolderOrInvoiceFileNameChangesTheStamp()
    {
        var seen = Stamp();

        for (var index = 0; index < Targets.Length; index++)
        {
            var changed = Targets.ToArray();
            changed[index] = "anders";
            ExportStamp.Of([File], Invoice, Rates, [], changed, Preferences).ShouldNotBe(seen);
        }
    }

    // „Keine Präferenz“ and EUR.1 write the same files if the invoice prints no statement, but the user released only one of them.
    [Fact]
    public void AnotherPreferenceChangesTheStamp() =>
        ExportStamp.Of([File], Invoice, Rates, [], Targets, [PreferenceMode.MovementCertificate]).ShouldNotBe(Stamp());

    [Fact]
    public void ErrorsAndNotesDoNotCountOnlyWarningsNeedADecision()
    {
        var seen = Stamp();

        Stamp(null, null, null, new ValidationIssue(Severity.Info, "EXP019", "Key", "declaration.rateDay", [])).ShouldBe(seen);
    }

    [Fact]
    public void AnotherDeclarationFileCorrectedInvoiceOrRateChangesTheStamp()
    {
        var seen = Stamp();

        Stamp(File with { Content = [1, 2, 4] }).ShouldNotBe(seen);
        Stamp(null, [9, 8, 6]).ShouldNotBe(seen);
        ExportStamp.Of([File], null, Rates, [], Targets, Preferences).ShouldNotBe(seen);
        Stamp(null, null, new EuroConverter([new ExchangeRate("CHF", 0.96m, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31))], new DateOnly(2027, 1, 10))).ShouldNotBe(seen);
        Stamp(null, null, new EuroConverter(Rates.Rates, new DateOnly(2027, 2, 1))).ShouldNotBe(seen);
    }
}
