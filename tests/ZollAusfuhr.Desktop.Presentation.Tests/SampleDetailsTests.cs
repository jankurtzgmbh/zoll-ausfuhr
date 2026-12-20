using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Composition;
using ZollAusfuhr.Desktop.Presentation.Details;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

/// <summary>
/// Acceptance of plan D5: every <c>INV</c>/<c>EXT</c> finding of the eight sample invoices has a value in the data panel, or stands in the list
/// expressly without one (the item table as a whole, the document). The findings are the ones of <c>invoice check</c>.
/// </summary>
public sealed class SampleDetailsTests : IDisposable
{
    // Findings that belong to no single value, by code: nothing of the samples is expected here; a new one has to be looked at.
    private static readonly HashSet<string> WithoutValue = [];

    private readonly string config = Path.Combine(Path.GetTempPath(), "zollausfuhr-tests", Guid.NewGuid().ToString("N"));
    private readonly ServiceProvider services;

    public SampleDetailsTests()
    {
        var source = Path.Combine(AppContext.BaseDirectory, "samples", "config");
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(config, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }

        services = new ServiceCollection().AddZollAusfuhr(config).BuildServiceProvider();
    }

    public static TheoryData<string> Samples() => SampleMarkTests.Samples();

    public void Dispose()
    {
        services.Dispose();
        Directory.Delete(config, recursive: true);
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public async Task EveryFindingOfTheCheckIsListedAndSitsAtAValueOrIsExpresslyWithoutOne(string sample)
    {
        var report = await Report(sample);
        var (invoices, documentFindings) = InvoiceDetailsBuilder.Build(report, services.GetRequiredService<MessageCatalog>());

        var all = invoices.SelectMany(invoice => invoice.Findings).Concat(documentFindings).ToList();
        all.Count.ShouldBe(report.Check.Issues.Count);
        all.Select(finding => finding.Code).Order().ShouldBe(report.Check.Issues.Select(issue => issue.Code).Order());

        var problems = new List<string>();
        foreach (var finding in all)
        {
            if (finding.Target == FindingTarget.Field)
            {
                var invoice = invoices.Single(invoice => finding.FieldPath.StartsWith($"invoices[{invoice.Index}].", StringComparison.Ordinal));
                var cell = invoice.Header.Concat(invoice.Items.SelectMany(item => item.Cells)).SingleOrDefault(field => field.Path == finding.FieldPath);
                if (cell is null)
                {
                    problems.Add($"{finding.Code}: no value at {finding.FieldPath}");
                }
                else if (cell.Finding is null || cell.Symbol.Length == 0 || !cell.ToolTip.Contains(finding.Code, StringComparison.Ordinal))
                {
                    problems.Add($"{finding.Code}: value {finding.FieldPath} does not carry the finding");
                }
            }
            else if (!WithoutValue.Contains(finding.Code))
            {
                problems.Add($"{finding.Code}: no value ({finding.Target}) and not on the list of findings without a value");
            }
        }

        problems.ShouldBeEmpty();
    }

    [Fact]
    public async Task TheItemsAreSummedUnderTheirHeadingAsPrintedInTheItems()
    {
        var report = await Report("non-eu-origin");
        var (invoices, _) = InvoiceDetailsBuilder.Build(report, services.GetRequiredService<MessageCatalog>());

        invoices.Single().ItemsSummary.ShouldBe("Summe Wert 838,80 EUR · Eigenmasse 34,6 kg · Rohmasse 42,4 kg");
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public async Task TheFindingsAreTheOnesOfTheCommandLine(string sample)
    {
        var report = await Report(sample);
        var (invoices, documentFindings) = InvoiceDetailsBuilder.Build(report, services.GetRequiredService<MessageCatalog>());

        using var expected = JsonDocument.Parse(await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "ExpectedCheck", sample + ".json"), TestContext.Current.CancellationToken));
        var codes = expected.RootElement.GetProperty("issues").EnumerateArray().Select(issue => issue.GetProperty("code").GetString()!).Order().ToList();
        invoices.SelectMany(invoice => invoice.Findings).Concat(documentFindings).Select(finding => finding.Code).Order().ShouldBe(codes);
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public async Task EveryInvoiceShowsItsHeaderAndItems(string sample)
    {
        var report = await Report(sample);
        var (invoices, _) = InvoiceDetailsBuilder.Build(report, services.GetRequiredService<MessageCatalog>());

        invoices.Count.ShouldBe(report.Read.Document.Invoices.Count);
        foreach (var invoice in invoices)
        {
            invoice.Header.Count.ShouldBe(FieldResolver.HeaderNames.Count);
            invoice.Header.ShouldAllBe(field => field.Label.Length > 0 && !field.Label.Contains('[', StringComparison.Ordinal) && char.IsUpper(field.Label[0]));
            invoice.Items.Count.ShouldBe(report.Read.Document.Invoices[invoice.Index].Invoice.Items.Count);
            invoice.Items.ShouldAllBe(item => item.Cells.Count == FieldResolver.ItemColumnNames.Count);
            invoice.Header[0].Value.ShouldBe(invoice.Number);
        }
    }

    [Fact]
    public async Task TheValuesOfTheStandardInvoiceAreFormattedLikeTheGermanOnes()
    {
        var report = await Report("standard-single-invoice");
        var (invoices, _) = InvoiceDetailsBuilder.Build(report, services.GetRequiredService<MessageCatalog>());

        var invoice = invoices.Single();
        var value = invoice.Header.Single(field => field.Path.EndsWith(".totalValue", StringComparison.Ordinal));
        value.Value.ShouldEndWith(" EUR");
        value.Value.ShouldContain(",");
        invoice.Items[0].Cells.Single(cell => cell.Path.EndsWith(".hsCode", StringComparison.Ordinal)).Value.Length.ShouldBe(8);
    }

    private async Task<InvoiceCheckReport> Report(string sample)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "samples", "invoices", sample + ".pdf");
        var result = await services.GetRequiredService<InvoiceCheckService>().CheckAsync(
            TenantId.TryCreate("MUSTER").Value, path, TestContext.Current.CancellationToken);
        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }
}
