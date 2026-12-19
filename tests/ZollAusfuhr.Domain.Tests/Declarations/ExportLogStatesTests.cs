using Shouldly;
using Xunit;
using ZollAusfuhr.Domain.Declarations;

namespace ZollAusfuhr.Domain.Tests.Declarations;

public sealed class ExportLogStatesTests
{
    [Fact]
    public void TheLastLineOfADeclarationIsItsState()
    {
        ExportLogEntry[] lines =
        [
            Entry("R-1", "A", "x1.xml", ExportLogStatus.Started),
            Entry("R-2", "B", "x2.xml", ExportLogStatus.Started),
            Entry("R-1", "A", "x1.xml", ExportLogStatus.Published),
            Entry("R-2", "B", "x2.xml", ExportLogStatus.RolledBack),
        ];

        var current = ExportLogStates.Current(lines);

        current.Select(entry => (entry.InvoiceNumbers[0], entry.Status)).ShouldBe([("R-1", ExportLogStatus.Published), ("R-2", ExportLogStatus.RolledBack)]);
    }

    [Fact]
    public void TheDeclarationsOfOneExportAreToldApartByTheirFileName()
    {
        ExportLogEntry[] lines =
        [
            Entry("R-1", "A", "x1.xml", ExportLogStatus.Started),
            Entry("R-2", "A", "x2.xml", ExportLogStatus.Started),
            Entry("R-1", "A", "x1.xml", ExportLogStatus.Published),
        ];

        ExportLogStates.Current(lines).Select(entry => entry.Status).ShouldBe([ExportLogStatus.Published, ExportLogStatus.Started]);
    }

    [Fact]
    public void LinesWithoutAnIdentifierAreDeclarationsOfTheirOwnAndCountAsPublished()
    {
        ExportLogEntry[] lines = [Entry("R-1", string.Empty, "x.xml", ExportLogStatus.Published), Entry("R-1", string.Empty, "x.xml", ExportLogStatus.Published)];

        var current = ExportLogStates.Current(lines);

        current.Count.ShouldBe(2);
        current.ShouldAllBe(entry => ExportLogStates.CountsAsExported(entry.Status));
    }

    [Theory]
    [InlineData(ExportLogStatus.Published, true)]
    [InlineData(ExportLogStatus.ResolvedImported, true)]
    [InlineData(ExportLogStatus.Started, false)]
    [InlineData(ExportLogStatus.RolledBack, false)]
    [InlineData(ExportLogStatus.ResolvedNotImported, false)]
    public void OnlyAPublishedOrImportedDeclarationCountsAsExported(ExportLogStatus status, bool exported) =>
        ExportLogStates.CountsAsExported(status).ShouldBe(exported);

    [Fact]
    public void InvoiceNumbersAreComparedWithoutCase() =>
        ExportLogStates.Names(Entry("r-1", "A", "x.xml", ExportLogStatus.Started), ["R-1"]).ShouldBeTrue();

    private static ExportLogEntry Entry(string invoice, string operation, string file, ExportLogStatus status) => new()
    {
        Timestamp = new DateTimeOffset(2026, 3, 9, 10, 0, 0, TimeSpan.FromHours(1)),
        User = "user",
        Machine = "PC-01",
        ApplicationVersion = "0.1.0",
        InvoiceNumbers = [invoice],
        Destination = "CH",
        Value = 1m,
        Currency = "EUR",
        GrossMassKilograms = 1m,
        PreferenceMode = "Rex",
        FileName = file,
        Status = status,
        OperationId = operation,
    };
}
