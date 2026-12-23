using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Composition;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.Export;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

/// <summary>A document of two invoices that the tenant declares one by one: Colli, load carriers and freight are given per declaration.</summary>
public sealed class SampleDeclarationEntriesTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "zollausfuhr-tests", Guid.NewGuid().ToString("N"));
    private readonly ServiceProvider services;

    public SampleDeclarationEntriesTests()
    {
        var config = Path.Combine(root, "config");
        var source = Path.Combine(AppContext.BaseDirectory, "samples", "config");
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(config, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }

        var tenantFile = Path.Combine(config, "tenants", "MUSTER", "tenant.json");
        var json = File.ReadAllText(tenantFile)
            .Replace("%DOCUMENTS%\\\\Zoll\\\\%TENANT%\\\\XML", OutputFolder.Replace("\\", "\\\\", StringComparison.Ordinal), StringComparison.Ordinal)
            .Replace("%DOCUMENTS%\\\\Zoll\\\\%TENANT%\\\\HR", InvoiceFolder.Replace("\\", "\\\\", StringComparison.Ordinal), StringComparison.Ordinal);
        json.ShouldContain("OneDeclaration\"");
        File.WriteAllText(tenantFile, json.Replace("OneDeclaration\"", "OneDeclarationPerInvoice\"", StringComparison.Ordinal));
        services = new ServiceCollection().AddZollAusfuhr(config).BuildServiceProvider();
        Directory.CreateDirectory(OutputFolder);
    }

    private string OutputFolder => Path.Combine(root, "xml");

    private string InvoiceFolder => Path.Combine(root, "invoices");

    public void Dispose()
    {
        services.Dispose();
        Directory.Delete(root, recursive: true);
    }

    private static string Pdf(string sample) => Path.Combine(AppContext.BaseDirectory, "samples", "invoices", sample + ".pdf");

    private DocumentExporter Exporter() => new(services.GetRequiredService<DeclarationExportService>(), services.GetRequiredService<MessageCatalog>());

    private async Task<List<string>> NumbersAsync()
    {
        var report = await services.GetRequiredService<InvoiceCheckService>().CheckAsync(
            TenantId.TryCreate("MUSTER").Value, Pdf("consolidated-two-invoices"), ManualEntries.None, TestContext.Current.CancellationToken);
        var numbers = report.Value.Read.Document.Invoices.Select(extracted => extracted.Invoice.Number.Value).ToList();
        numbers.Count.ShouldBe(2);
        return numbers;
    }

    // Two invoices of one document with the same number: a replay of "the" invoice cannot tell which one is meant.
    [Fact]
    public async Task AReferenceThatTwoInvoicesOfTheDocumentCarryIsAmbiguous()
    {
        var numbers = await NumbersAsync();
        await using var same = new ServiceCollection()
            .AddZollAusfuhr(Path.Combine(root, "config"))
            .AddSingleton<IDocumentTextReader>(new SameNumberReader(services.GetRequiredService<IDocumentTextReader>(), numbers[1], numbers[0]))
            .BuildServiceProvider();

        var prepared = await same.GetRequiredService<DeclarationExportService>().PrepareAsync(
            TenantId.TryCreate("MUSTER").Value, Pdf("consolidated-two-invoices"), new ExportInput { OnlyDeclaration = numbers[0] }, TestContext.Current.CancellationToken);

        prepared.IsSuccess.ShouldBeFalse();
        prepared.Error!.MessageKey.ShouldBe(ExportMessageKeys.ReplayReferenceAmbiguous);
        same.GetRequiredService<MessageCatalog>().Format(prepared.Error).ShouldContain(numbers[0]);
    }

    // Reads the document as if the second invoice had the number of the first.
    private sealed class SameNumberReader(IDocumentTextReader inner, string from, string to) : IDocumentTextReader
    {
        public async Task<Result<DocumentText>> ReadAsync(string path, CancellationToken cancellationToken)
        {
            var read = await inner.ReadAsync(path, cancellationToken);
            return read.Value with { Pages = [.. read.Value.Pages.Select(page => page with { Lines = [.. page.Lines.Select(Renamed)] })] };
        }

        private TextLine Renamed(TextLine line) =>
            new(line.Top, [.. line.Words.Select(word => word with { Text = word.Text.Replace(from, to, StringComparison.Ordinal) })]);
    }

    [Fact]
    public async Task TheValuesOfOneDeclarationAreNotTheValuesOfTheOther()
    {
        var numbers = await NumbersAsync();
        var manual = new ManualInput
        {
            PerInvoice = [new InvoiceEntry(numbers[0], Packages: 3, LoadCarriers: 1), new InvoiceEntry(numbers[1], Packages: 7, LoadCarriers: 2)],
        };

        var review = await Exporter().ReviewAsync("MUSTER", Pdf("consolidated-two-invoices"), manual, null, TestContext.Current.CancellationToken);

        review.IsBlocked.ShouldBeFalse(string.Join(" | ", review.Findings.Select(finding => finding.Code + " " + finding.Text)));
        string Value(int declaration, string label) => review.Declarations[declaration].Lines.Single(line => line.Label == label).Value;
        Value(0, "Colli").ShouldBe("3");
        Value(1, "Colli").ShouldBe("7");
        Value(0, "Ladungsträger").ShouldBe("1");
        Value(1, "Ladungsträger").ShouldBe("2");
    }

    [Fact]
    public async Task TheGeneralValuesStayRefusedForSeveralDeclarations()
    {
        var result = await Exporter().ReviewAsync("MUSTER", Pdf("consolidated-two-invoices"), new ManualInput { Packages = 5 }, null, TestContext.Current.CancellationToken);

        result.Problem.ShouldNotBeNull().ShouldContain("Anmeldung");
    }

    [Fact]
    public async Task AnInvoiceThatStartsNoDeclarationIsRefusedInsteadOfIgnored()
    {
        var manual = new ManualInput { PerInvoice = [new InvoiceEntry("not-there", Packages: 2)] };

        var result = await Exporter().ReviewAsync("MUSTER", Pdf("consolidated-two-invoices"), manual, null, TestContext.Current.CancellationToken);

        result.Problem.ShouldNotBeNull().ShouldContain("not-there");
    }

    [Fact]
    public async Task EveryDeclarationOfTheExportCarriesItsOwnValues()
    {
        var numbers = await NumbersAsync();
        var manual = new ManualInput
        {
            PerInvoice = [new InvoiceEntry(numbers[0], Packages: 3, LoadCarriers: 1), new InvoiceEntry(numbers[1], Packages: 7, LoadCarriers: 2)],
        };

        var review = await Exporter().ReviewAsync("MUSTER", Pdf("consolidated-two-invoices"), manual, null, TestContext.Current.CancellationToken);
        var result = await Exporter().ExportAsync("MUSTER", Pdf("consolidated-two-invoices"), manual, null, review.Stamp, TestContext.Current.CancellationToken);

        result.Kind.ShouldBe(ExportResultKind.Created, string.Join(" ", result.Details));
        var declarations = result.Files.Where(file => file.Path.StartsWith(OutputFolder, StringComparison.Ordinal) && file.Name.EndsWith(".xml", StringComparison.Ordinal)).ToList();
        declarations.Count.ShouldBeGreaterThanOrEqualTo(2);
    }
}
